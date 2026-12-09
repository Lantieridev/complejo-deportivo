# API Endpoints — Complejo Deportivo

Referencia detallada de todos los endpoints de la API, agrupados por funcionalidad (controller), con permisos y datos esperados por cada uno.

---

## 🔐 Módulo de Autenticación y Cuentas
Controladores: `AuthController` y `AccountController`

Estos endpoints gestionan el inicio de sesión y el registro de nuevos clientes.

### `POST /api/auth/login`
* **Permisos:** 🟢 **Público**.
* **Descripción:** Es el endpoint principal para iniciar sesión. El usuario envía su email y contraseña. Si las credenciales son correctas, la API devuelve un **Token JWT (JSON Web Token)**, su email y su rol ("Cliente" o el cargo del empleado, ej: "Admin"). Este token deberá ser enviado en las cabeceras (Header `Authorization`) del resto de peticiones que requieran permisos.
* **Cuerpo (Body):** `LoginRequestDTO` (Email, Password).

### `POST /api/account/register`
* **Permisos:** 🟢 **Público**.
* **Descripción:** Permite a un **Cliente** nuevo registrarse. Este endpoint crea *dos* entidades: primero crea el `Cliente` (con nombre, apellido, etc.) y luego crea el `Usuario` asociado (con el email y la contraseña encriptada). Antes de crear, valida que el email, el documento y el teléfono no existan previamente.
* **Cuerpo (Body):** `RegisterClienteDTO` (Email, Password, Nombre, Apellido, Telefono, Documento).

### `POST /api/account/register-empleado`
* **Permisos:** 🔴 **Admin**.
* **Descripción:** Permite a un Admin dar de alta un nuevo **Empleado** con acceso al sistema. Crea la entidad `Empleado` (con `Cargo` fijo en `"Admin Temporal"`) y el `Usuario` asociado con la contraseña encriptada. Valida que el email no esté ya registrado; si falla devuelve `400` con `{ message }`.
* **Cuerpo (Body):** `RegisterClienteDTO` (Email, Password, Nombre, Apellido, Telefono, Documento).

---

## 🏀 Módulo de Reservas (Principal)
Controlador: `ReservaController`

Endpoints centrales para la lógica de negocio: ver disponibilidad, crear y gestionar reservas.

### `GET /api/reserva/complejos`
* **Permisos:** 🟢 **Público**.
* **Descripción:** Devuelve una lista de todos los complejos deportivos disponibles (ID y Nombre). Es el primer paso para que el usuario filtre canchas.
* **Parámetros:** Ninguno.

### `GET /api/reserva/canchas/{complejoId}`
* **Permisos:** 🟢 **Público**.
* **Descripción:** Devuelve una lista de todas las canchas (ID y Nombre) que pertenecen a un complejo específico.
* **Parámetros (URL):** `complejoId` (int).

### `GET /api/reserva/disponibilidad`
* **Permisos:** 🟢 **Público**.
* **Descripción:** Devuelve los horarios *libres* para una cancha en una fecha específica. Comprueba tanto las reservas existentes como los bloqueos administrativos.
* **Parámetros (Query):** `?canchaId= (int)` y `&fecha= (DateOnly, ej: "2025-11-05")`.

### `GET /api/reserva/disponibilidad/grilla`
* **Permisos:** 🟢 **Público**.
* **Descripción:** Devuelve la grilla de disponibilidad de **todas las canchas de un complejo** para un día, en bloques de 1 hora dentro del horario de apertura/cierre. Un bloque figura `Disponible = false` si tiene una reserva o un bloqueo administrativo.
* **Parámetros (Query):** `?complejoId= (int)` y `&fecha= (DateOnly, ej: "2026-12-15")`.
* **Respuesta `200`:** `GrillaDisponibilidadDTO` → `{ complejoId, fecha, canchas: [ { canchaId, nombre, bloques: [ { horaInicio, horaFin, disponible } ] } ] }`.

### `POST /api/reserva`
* **Permisos:** 🔵 **Cliente** / 🟡 **Empleado** / 🔴 **Admin**.
* **Descripción:** **(Endpoint modificado)** Crea una nueva reserva (queda en estado `Confirmada`). Ahora permite reservar **múltiples canchas** en la misma transacción. El servicio valida la disponibilidad hora por hora para *cada* cancha. También calcula el precio total hora por hora, aplicando tarifas diferenciadas (ej. con luz después de las 19:00). Si un Cliente lo usa, solo puede reservar a su propio nombre.
    * El precio de cada hora usa la tarifa más específica: una tarifa con `DiaSemana` igual al día de la reserva tiene prioridad sobre la tarifa genérica (`DiaSemana` nulo); luego se toma la de vigencia más reciente.
    * Si el cliente está **bloqueado** (`BloqueadoHasta` en el futuro, ver `PUT /api/reserva/{id}/ausente`) la reserva se rechaza.
* **Cuerpo (Body):** `CrearReservaDTO` (ClienteId, `List<int> CanchaIds`, Fecha, HoraInicio, HoraFin, Ambito = `"Web"` por defecto). Los bloques deben ser de horas enteras.
* **Respuestas:** `201` con `ReservaDTO`; `400 { message }` si el horario está ocupado, el bloque no es de horas enteras o el cliente está bloqueado; `403` si un Cliente reserva a nombre de otro.

### `GET /api/reserva/cliente/{clienteId}`
* **Permisos:** 🔵 **Cliente** / 🟡 **Empleado** / 🔴 **Admin**.
* **Descripción:** **(Endpoint modificado)** Devuelve el historial de reservas de un cliente, incluyendo los detalles de qué canchas se reservaron. Por seguridad, si el rol es "Cliente", solo podrá ver sus propias reservas (validado contra su token).
* **Parámetros (URL):** `clienteId` (int).

### `PUT /api/reserva/cancelar`
* **Permisos:** 🔵 **Cliente** / 🟡 **Empleado** / 🔴 **Admin**.
* **Descripción:** Cancela una reserva existente (cambia su estado a "Cancelada"). La lógica de negocio impide cancelar si faltan menos de 24 horas para la reserva. Si un Cliente lo usa, solo puede cancelar sus propias reservas.
* **Cuerpo (Body):** `CancelarReservaDTO` (ReservaId, ClienteId, Motivo).
* **Respuestas:** `204` si se canceló; `404 { message }` si la reserva no existe o no es del cliente; `400 { message }` si no está `Confirmada` o faltan menos de 24 h.
* **Lista de espera:** al cancelar, las suscripciones de la lista de espera que coincidan con alguna cancha, fecha y horario de la reserva se marcan como `Notificado = true`.

### `PUT /api/reserva/{id}/ausente`
* **Permisos:** 🟡 **Empleado** / 🔴 **Admin**.
* **Descripción:** Registra una **ausencia (no-show)**: cambia la reserva al estado `Ausente` e incrementa `Cliente.CantidadAusencias`. Al llegar a **3 ausencias** el cliente queda bloqueado 7 días (`BloqueadoHasta = ahora + 7 días`) y `POST /api/reserva` lo rechaza mientras dure el bloqueo.
* **Parámetros (URL):** `id` (ReservaId).
* **Respuesta `200`:** `{ "mensaje": "Reserva marcada como ausente." }`. `404` si la reserva no existe; `500` si el estado `Ausente` no está cargado en la base (migración 001).

### `POST /api/reserva/{id}/confirmar-pago`
* **Permisos:** 🔵 **Cliente** / 🟡 **Empleado** / 🔴 **Admin**.
* **Descripción:** Confirma el pago de la seña/prepago de una reserva: pasa a `Confirmada` y limpia `ExpiraEn`. Si la reserva tiene `ExpiraEn` vencido (estado `PendientePago` expirado) falla. *Nota:* el endpoint no registra el pago en una tabla ni valida el estado previo; hoy ningún endpoint crea reservas en `PendientePago` (el estado y la columna `ExpiraEn` los aporta la migración 004).
* **Cuerpo (Body):** `ConfirmarPagoDTO` (`Monto` > 0, `Metodo` requerido, `ReferenciaExterna` opcional).
* **Respuesta `200`:** `{ "mensaje": "Pago confirmado y reserva confirmada." }`. `400` si el body es inválido; `404` si no existe la reserva; `500` si la reserva expiró.

### `POST /api/reserva/lista-espera`
* **Permisos:** 🔵 **Cliente** / 🟡 **Empleado** / 🔴 **Admin**.
* **Descripción:** Suscribe a un cliente a la lista de espera de una cancha, fecha y horario. Se marca como notificado cuando se cancela una reserva que coincide (ver `PUT /api/reserva/cancelar`).
* **Cuerpo (Body):** `SuscribirListaEsperaDTO` (ClienteId, CanchaId, Fecha, HoraInicio, HoraFin; todos requeridos).
* **Respuesta `200`:** la entidad `ListaEspera` creada (`listaEsperaId`, `clienteId`, `canchaId`, `fecha`, `horaInicio`, `horaFin`, `notificado = false`, `fechaCreacion`).

### `GET /api/reserva/lista-espera/cliente/{clienteId}`
* **Permisos:** 🔵 **Cliente** / 🟡 **Empleado** / 🔴 **Admin**.
* **Descripción:** Lista las suscripciones a la lista de espera de un cliente. No valida que un Cliente consulte solo las suyas.
* **Respuesta `200`:** arreglo de `ListaEspera`.

### `POST /api/reserva/recurrente`
* **Permisos:** 🔵 **Cliente** / 🟡 **Empleado** / 🔴 **Admin**.
* **Descripción:** Crea un **turno fijo**: una serie semanal en una cancha. Genera una reserva `Confirmada` (ámbito `"Recurrente"`) por cada fecha entre `FechaInicio` y `FechaFin` cuyo día de la semana coincida con `DiaSemana`. Si alguna fecha se superpone con una reserva existente, no se crea nada y responde `409`. No valida que el Cliente actúe solo a su nombre. Las reservas de la serie se crean con total 0 (sin tarifa).
* **Cuerpo (Body):** `CrearReservaRecurrenteDTO` (ClienteId, CanchaId, `DiaSemana` 0 = domingo … 6 = sábado, HoraInicio, HoraFin, FechaInicio, FechaFin).
* **Respuestas:** `200` con la entidad `ReservaRecurrente` (incluye `reservaRecurrenteId`, `activa = true`); `400` si el body es inválido; `409` si hay conflicto de horario; `500` si `FechaFin < FechaInicio`.

### `DELETE /api/reserva/recurrente/{id}`
* **Permisos:** 🔵 **Cliente** / 🟡 **Empleado** / 🔴 **Admin**.
* **Descripción:** Cancela la serie: la marca `Activa = false` y pasa a `Cancelada` sus reservas futuras que sigan `Confirmada` (las pasadas no se tocan).
* **Respuesta `200`:** `{ "mensaje": "Serie recurrente cancelada." }`; `404` si no existe.

### `POST /api/reserva/{id}/participantes`
* **Permisos:** 🔵 **Cliente** / 🟡 **Empleado** / 🔴 **Admin**.
* **Descripción:** Agrega un participante (cliente registrado o invitado) a una reserva con el monto que le corresponde pagar (**pago dividido**). Queda `Pagado = false`.
* **Cuerpo (Body):** `AgregarParticipanteDTO` (`ClienteId` opcional, `NombreInvitado` opcional, `EmailInvitado` opcional, `MontoAsignado` ≥ 0).
* **Respuesta `200`:** la entidad `ParticipanteReserva`; `404` si la reserva no existe.

### `GET /api/reserva/{id}/saldo-pendiente`
* **Permisos:** 🔵 **Cliente** / 🟡 **Empleado** / 🔴 **Admin**.
* **Descripción:** Saldo de la reserva = `Total` menos la suma de `MontoAsignado` de los participantes con `Pagado = true` (mínimo 0).
* **Respuesta `200`:** `{ "reservaId": 10, "saldoPendiente": 700.0 }`; `404` si no existe. Ningún endpoint marca hoy a un participante como `Pagado`.

### `GET /api/reserva/publicas`
* **Permisos:** 🟢 **Público**.
* **Descripción:** Lista las reservas marcadas como públicas (partidos abiertos a los que otros clientes pueden unirse).
* **Respuesta `200`:** arreglo de `Reserva` (incluye `esPublica`, `cuposDisponibles`).

### `POST /api/reserva/{id}/unirse`
* **Permisos:** 🔵 **Cliente** / 🟡 **Empleado** / 🔴 **Admin**.
* **Descripción:** Suma al cliente indicado a una reserva pública: descuenta un cupo (`CuposDisponibles - 1`) y crea un `ParticipanteReserva` con monto 0. No valida que un Cliente use su propio `clienteId`.
* **Parámetros:** `id` (URL) y `?clienteId= (int)` (query).
* **Respuesta `200`:** la entidad `ParticipanteReserva`; `404` si no existe; `500` si la reserva no es pública o no tiene cupos. *Nota:* hoy ningún endpoint marca una reserva como pública (`EsPublica`/`CuposDisponibles` los aporta la migración 006).

### Códigos de error
Las excepciones no capturadas pasan por `GlobalExceptionHandler` y responden `ProblemDetails`: `409` (reserva superpuesta), `404` (recurso no encontrado) o `500` (cualquier otra).

---

## 📊 Módulo de Dashboard (Empleados)
Controlador: `DashboardController`

Endpoints para la visualización de datos y KPIs por parte de los empleados.

### `GET /api/dashboard`
* **Permisos:** 🟡 **Empleado** / 🔴 **Admin**.
* **Descripción:** Es el endpoint principal del dashboard. Devuelve un objeto (`DashboardCompletoDto`) que contiene múltiples métricas, incluyendo:
    * Resumen de KPIs (Ingresos hoy, reservas hoy).
    * Gráfico de Ingresos por período.
    * Gráfico de torta de Estados de Reservas.
    * **Top 10 Canchas Populares** (Ranking por N° de reservas).
    * **Top 10 Clientes Frecuentes** (Ranking por N° de reservas y gasto).
    * Alertas de Stock (si se implementa) y Ocupación por horario.
* **Parámetros (Query):** `FiltrosDashboardDto` (ej: `?ComplejoId=1&PeriodoPredefinido=ultimos_30_dias`). Si no se envía ComplejoId, usa `1` por defecto.

---

## 🛠️ Módulos de Administración (Admin/Empleado)
Controladores: `ClienteController`, `EmpleadoController`, `CanchaController`, `TiposCanchaController`, `ComplejoController`, `AdminUsuarioController`

Estos endpoints se usan para el ABMC (CRUD) de las entidades principales.

### Gestión de Clientes (`/api/admin/clientes`)
* **Permisos:** por endpoint (no todos son Empleado/Admin-only, ver detalle).
* `GET /`: Obtiene la lista completa de clientes. 🟡 **Empleado** / 🔴 **Admin**.
* `GET /{id}`: Obtiene un cliente por ID. 🟢 **Cualquier usuario autenticado**: si el rol es **Cliente**, solo puede consultar su propio registro (se valida el `ClienteId` contra el email del token); si pide el de otro, devuelve `403 Forbidden`.
* `POST /`: Crea un nuevo cliente (sin crear usuario). 🟡 **Empleado** / 🔴 **Admin**.
* `PUT /{id}`: Actualiza los datos de un cliente. 🟢 **Cualquier usuario autenticado**, con la misma validación de propiedad que `GET /{id}`.
* `DELETE /{id}`: Elimina un cliente (si no tiene reservas asociadas). 🟡 **Empleado** / 🔴 **Admin**.

### Gestión de Canchas (`/api/cancha`)
* **Permisos:** La mayoría 🟡 **Empleado** / 🔴 **Admin**.
* `GET /`: Obtiene la lista de todas las canchas (Público).
* `GET /{id}`: Obtiene una cancha por ID (Público).
* `POST /`: Crea una nueva cancha (Admin/Empleado).
* `PUT /{id}`: Actualiza los datos de una cancha (Admin/Empleado).
* `DELETE /{id}`: Elimina una cancha (Admin/Empleado).
* `PUT /{id}/activar`: Marca una cancha como "Activa" (Admin/Empleado).
* `PUT /{id}/desactivar`: Marca una cancha como "Inactiva" (Admin/Empleado).
* `GET /complejo/{complejoId}`: Obtiene todas las canchas de un complejo específico (Admin/Empleado).

### Gestión de Tipos de Cancha (`/api/tiposcancha`)
* **Permisos:** 🟡 **Empleado** / 🔴 **Admin**.
* `GET /`: Obtiene la lista de tipos de cancha (Ej: "Fútbol 5", "Fútbol 7").
* `GET /{id}`: Obtiene un tipo de cancha por ID.
* `POST /`: Crea un nuevo tipo de cancha.
* No existen endpoints para actualizar ni eliminar tipos de cancha.

### Gestión de Complejos (`/api/admin/complejos`)
* **Permisos:** La mayoría 🔴 **Admin**.
* `GET /`: Obtiene la lista de todos los complejos (Público).
* `GET /{id}`: Obtiene un complejo por ID (Público).
* `POST /`: Crea un nuevo complejo (Admin).
* `PUT /{id}`: Actualiza los datos de un complejo (Admin).
* `DELETE /{id}`: Elimina un complejo (Admin).

### Gestión de Empleados (`/api/admin/empleados`)
* **Permisos:** 🔴 **Admin**.
* `GET /`: Obtiene la lista completa de empleados.
* `GET /{id}`: Obtiene un empleado por ID.
* `POST /`: Crea un nuevo empleado.
* `PUT /{id}`: Actualiza los datos de un empleado.
* `DELETE /{id}`: Elimina un empleado.

### Gestión de Usuarios (`/api/admin/usuarios`)
* **Permisos:** 🔴 **Admin**.
* **Descripción:** Permite al Admin gestionar las cuentas de usuario (logins). Se usa principalmente para crear usuarios de tipo "Empleado" o "Admin" y asociarlos a un EmpleadoID, o para gestionar usuarios de Clientes existentes.
* `GET /`: Obtiene la lista de todos los usuarios (logins).
* `GET /{id}`: Obtiene un usuario por ID.
* `POST /`: Crea un nuevo usuario (ej. un login para un empleado).
* `PUT /{id}`: Actualiza un usuario (ej. cambiar email o reasignar roles).
* `DELETE /{id}`: Elimina un usuario.
* `DELETE /{id}`: Elimina un usuario (impide que inicie sesión).

---

## 🗄️ Migraciones de base de datos

Los cambios que requieren esquema nuevo están en `database/migrations/` (scripts SQL idempotentes, se aplican en orden de nombre). **No se aplican automáticamente a ninguna base real**: requieren aprobación del owner. Los tests las aplican solos en su contenedor descartable.

| Script | Habilita |
|---|---|
| `001_add_no_show_ausente_and_cliente_penalizacion.sql` | Estado `Ausente`, `Cliente.CantidadAusencias`, `Cliente.BloqueadoHasta` (`PUT /api/reserva/{id}/ausente`) |
| `002_add_tarifa_dia_semana.sql` | `Tarifa.DiaSemana` (tarifa por día de la semana) |
| `003_add_lista_espera.sql` | Tabla `ListaEspera` (`/api/reserva/lista-espera`) |
| `004_add_pendiente_pago_and_expiracion.sql` | Estado `PendientePago`, `Reserva.ExpiraEn` (`confirmar-pago`) |
| `005_add_reserva_recurrente.sql` | Tabla `ReservaRecurrente`, `Reserva.ReservaRecurrenteId` (`/api/reserva/recurrente`) |
| `006_add_participante_reserva_and_publica.sql` | Tabla `ParticipanteReserva`, `Reserva.EsPublica` / `CuposDisponibles` (participantes y partidos públicos) |
