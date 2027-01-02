using ComplejoDeportivo.Application.DTOs;
using ComplejoDeportivo.Domain;
using ComplejoDeportivo.Application.Repositories;
using System.Threading.Tasks; 
using System.Linq; 
using System.Collections.Generic; 
using System; 

namespace ComplejoDeportivo.Application.Services
{
    public class ReservaService : IReservaService
    {
        private readonly IReservaRepository _repo;
        private readonly TimeOnly _apertura = new TimeOnly(8, 0, 0);
        private readonly TimeOnly _cierre = new TimeOnly(23, 0, 0);

        public ReservaService(IReservaRepository repo) 
        {
            _repo = repo;
        }

        public async Task<List<DisponibilidadCanchaDTO>> ObtenerTurnosDisponibles(int canchaId, DateOnly fecha)
        {
            return await _repo.ObtenerTurnosDisponiblesAsync(canchaId, fecha, _apertura, _cierre);
        }

        public async Task<ReservaDTO> CrearReserva(CrearReservaDTO dto)
        {
            var cliente = await _repo.ObtenerClientePorIdAsync(dto.ClienteId);
            if (cliente != null && cliente.BloqueadoHasta.HasValue && cliente.BloqueadoHasta.Value > DateTime.UtcNow)
                throw new InvalidOperationException("El cliente se encuentra bloqueado temporalmente por ausencias reiteradas.");

            if (dto.CanchaIds == null || !dto.CanchaIds.Any())
                throw new Exception("Debe seleccionar al menos una cancha.");

            if (dto.HoraFin < dto.HoraInicio)
                throw new Exception("La hora de fin debe ser posterior a la hora de inicio.");

            var horas = dto.HoraFin - dto.HoraInicio;
            if (horas.TotalHours < 1 || horas.TotalHours % 1 != 0)
                throw new Exception("Las reservas deben ser en bloques de 1 hora.");

            var ahoraArgentina = DateTime.UtcNow.AddHours(-3);
            if (dto.Fecha.ToDateTime(dto.HoraInicio) < ahoraArgentina)
                throw new InvalidOperationException("No se puede reservar en una fecha u horario pasado.");

            var canchaIdsUnicas = dto.CanchaIds.Distinct().ToList();

            var horariosOcupados = await _repo.ObtenerHorariosOcupadosAsync(canchaIdsUnicas, dto.Fecha);
            var tarifas = await _repo.ObtenerTarifasPorFechaAsync(canchaIdsUnicas, dto.Fecha);

            decimal total = 0;
            var detallesParaCrear = new List<(int CanchaId, Tarifa Tarifa, int CantidadHoras, decimal Subtotal)>();

            foreach (var canchaId in canchaIdsUnicas)
            {
                decimal subtotalCancha = 0;
                var h = dto.HoraInicio;

                var ocupadosCancha = horariosOcupados.Where(o => o.CanchaId == canchaId).ToList();
                var tarifasCancha = tarifas.Where(t => t.CanchaId == canchaId).ToList();

                while (h < dto.HoraFin)
                {
                    var fin = h.AddHours(1);
                    if (ocupadosCancha.Any(o => o.HoraInicio < fin && o.HoraFin > h))
                        throw new Exception($"Horario ocupado en cancha ID {canchaId}: {h} - {fin}");

                    var tarifa = _repo.ObtenerTarifaVigenteEnMemoria(tarifasCancha, canchaId, dto.Fecha, h);
                    subtotalCancha += tarifa.Precio;
                    h = fin;
                }

                var tarifaReferencia = _repo.ObtenerTarifaVigenteEnMemoria(tarifasCancha, canchaId, dto.Fecha, dto.HoraInicio);
                detallesParaCrear.Add((canchaId, tarifaReferencia, (int)horas.TotalHours, subtotalCancha));
                total += subtotalCancha;
            }

            var reserva = new Reserva
            {
                ClienteId = dto.ClienteId,
                Fecha = dto.Fecha,
                HoraInicio = dto.HoraInicio,
                HoraFin = dto.HoraFin,
                EstadoReservaId = 1, // 1 = Confirmada
                Ambito = dto.Ambito,
                FechaCreacion = DateTime.Now,
                Total = total
            };

            var detalles = detallesParaCrear.Select(detalleInfo => new DetalleReserva
            {
                CanchaId = detalleInfo.CanchaId,
                TarifaHoraId = detalleInfo.Tarifa.TarifaId,
                CantidadHoras = detalleInfo.CantidadHoras,
                Descuento = 0,
                Recargo = 0,
                Subtotal = detalleInfo.Subtotal
            }).ToList();

            await _repo.CrearReservaConDetallesAsync(reserva, detalles);

            var detallesDto = new List<DetalleReservaDTO>();
            foreach (var d in detallesParaCrear)
            {
                detallesDto.Add(new DetalleReservaDTO
                {
                    CanchaId = d.CanchaId,
                    NombreCancha = await _repo.ObtenerNombreCanchaAsync(d.CanchaId),
                    Subtotal = d.Subtotal,
                    CantidadHoras = d.CantidadHoras
                });
            }

            return new ReservaDTO
            {
                ReservaId = reserva.ReservaId,
                ClienteId = reserva.ClienteId,
                Fecha = reserva.Fecha,
                HoraInicio = reserva.HoraInicio,
                HoraFin = reserva.HoraFin,
                Total = reserva.Total,
                Estado = "Confirmada", 
                FechaCreacion = reserva.FechaCreacion,
                Detalles = detallesDto
            };
        }

        public async Task<List<ReservaDTO>> ListarReservasCliente(int clienteId)
        {
            var reservas = await _repo.ObtenerReservasPorCliente(clienteId); 
            
            return reservas.Select(r => new ReservaDTO
            {
                ReservaId = r.ReservaId,
                ClienteId = r.ClienteId,
                Fecha = r.Fecha,
                HoraInicio = r.HoraInicio,
                HoraFin = r.HoraFin,
                Total = r.Total,
                Estado = r.EstadoReserva?.Nombre ?? "Desconocido", 
                FechaCreacion = r.FechaCreacion,
                Detalles = r.DetalleReservas.Select(d => new DetalleReservaDTO 
                {
                    DetalleReservaId = d.DetalleReservaId,
                    CanchaId = d.CanchaId,
                    NombreCancha = d.Cancha?.Nombre ?? "N/A",
                    Subtotal = d.Subtotal,
                    CantidadHoras = d.CantidadHoras
                }).ToList()
            }).ToList();
        }

        public async Task<bool> CancelarReserva(CancelarReservaDTO dto)
        {
            var reserva = await _repo.ObtenerReservaPorIdAsync(dto.ReservaId);
            if (reserva == null || reserva.ClienteId != dto.ClienteId) return false;

            if (reserva.EstadoReservaId != 1) 
            {
                throw new Exception("La reserva no se puede cancelar porque no está 'Confirmada'.");
            }

            var tiempoRestante = reserva.Fecha.ToDateTime(reserva.HoraInicio) - DateTime.Now;
            if (tiempoRestante.TotalHours < 24)
                throw new Exception("La reserva solo se puede cancelar con 24 horas de anticipación.");

            reserva.EstadoReservaId = 2; // 2 = Cancelada

            if (reserva.DetalleReservas != null && reserva.DetalleReservas.Any())
            {
                var canchaIds = reserva.DetalleReservas.Select(d => d.CanchaId).Distinct();
                var pendientes = await _repo.ObtenerListaEsperaCoincidenteAsync(canchaIds, reserva.Fecha, reserva.HoraInicio, reserva.HoraFin);
                foreach (var item in pendientes)
                {
                    item.Notificado = true;
                }
            }

            await _repo.GuardarAsync(); 
            return true;
        }

        public async Task<List<ComplejoDTO>> ListarComplejos()
        {
            return await _repo.ObtenerComplejosAsync();
        }

        public async Task<List<CanchaDTO>> ListarCanchasPorComplejo(int complejoId)
        {
            return await _repo.ObtenerCanchasPorComplejoAsync(complejoId);
        }

        public async Task<List<HorarioLibreDTO>> ObtenerHorariosDisponiblesCancha(int canchaId, DateOnly fecha)
        {
            return await _repo.ObtenerHorariosDisponiblesCanchaAsync(canchaId, fecha, _apertura, _cierre);
        }

        public async Task<GrillaDisponibilidadDTO> ObtenerGrillaDisponibilidad(int complejoId, DateOnly fecha)
        {
            return await _repo.ObtenerGrillaDisponibilidadAsync(complejoId, fecha, _apertura, _cierre);
        }

        public async Task<ParticipanteReserva> AgregarParticipante(int reservaId, AgregarParticipanteDTO dto)
        {
            _ = await _repo.ObtenerReservaPorIdAsync(reservaId)
                ?? throw new RecursoNoEncontradoException($"No se encontró la reserva {reservaId}.");

            return await _repo.AgregarParticipanteAsync(new ParticipanteReserva
            {
                ReservaId = reservaId,
                ClienteId = dto.ClienteId,
                NombreInvitado = dto.NombreInvitado,
                EmailInvitado = dto.EmailInvitado,
                MontoAsignado = dto.MontoAsignado,
                Pagado = false
            });
        }

        public async Task<decimal> ObtenerSaldoPendiente(int reservaId)
        {
            var reserva = await _repo.ObtenerReservaPorIdAsync(reservaId)
                ?? throw new RecursoNoEncontradoException($"No se encontró la reserva {reservaId}.");

            var participantes = await _repo.ObtenerParticipantesPorReservaAsync(reservaId);
            var pagado = participantes.Where(p => p.Pagado).Sum(p => p.MontoAsignado);
            return Math.Max(0, reserva.Total - pagado);
        }

        public async Task<List<Reserva>> ObtenerReservasPublicas()
        {
            return await _repo.ObtenerReservasPublicasAsync();
        }

        public async Task<ParticipanteReserva> UnirseAReservaPublica(int reservaId, int clienteId)
        {
            var reserva = await _repo.ObtenerReservaPorIdAsync(reservaId)
                ?? throw new RecursoNoEncontradoException($"No se encontró la reserva {reservaId}.");

            if (!reserva.EsPublica || reserva.CuposDisponibles <= 0)
                throw new InvalidOperationException("La reserva no es pública o no tiene cupos disponibles.");

            var participantes = await _repo.ObtenerParticipantesPorReservaAsync(reservaId);
            if (participantes != null && participantes.Any(p => p.ClienteId == clienteId))
                throw new InvalidOperationException("El cliente ya forma parte de esta reserva.");

            reserva.CuposDisponibles -= 1;
            var participante = await _repo.AgregarParticipanteAsync(new ParticipanteReserva
            {
                ReservaId = reservaId,
                ClienteId = clienteId,
                MontoAsignado = 0,
                Pagado = false
            });
            await _repo.GuardarAsync();
            return participante;
        }

        public async Task<ReservaRecurrente> CrearReservaRecurrente(CrearReservaRecurrenteDTO dto)
        {
            var cliente = await _repo.ObtenerClientePorIdAsync(dto.ClienteId);
            if (cliente != null && cliente.BloqueadoHasta.HasValue && cliente.BloqueadoHasta.Value > DateTime.UtcNow)
                throw new InvalidOperationException("El cliente se encuentra bloqueado temporalmente por ausencias reiteradas.");

            if (dto.FechaFin < dto.FechaInicio)
                throw new InvalidOperationException("FechaFin debe ser mayor o igual a FechaInicio.");

            if ((dto.FechaFin.DayNumber - dto.FechaInicio.DayNumber) > 365)
                throw new InvalidOperationException("El rango de fechas para reservas recurrentes no puede superar los 365 días.");

            if (dto.HoraFin < dto.HoraInicio)
                throw new InvalidOperationException("La hora de fin debe ser posterior a la hora de inicio.");

            var horas = dto.HoraFin - dto.HoraInicio;
            if (horas.TotalHours < 1 || horas.TotalHours % 1 != 0)
                throw new InvalidOperationException("Las reservas deben ser en bloques de 1 hora.");

            // One query for the whole range instead of one per occurrence.
            var ocupadas = await _repo.ObtenerFechasConReservaSuperpuestaAsync(
                dto.CanchaId, dto.FechaInicio, dto.FechaFin, dto.HoraInicio, dto.HoraFin);

            var canchaList = new List<int> { dto.CanchaId };
            var ocurrencias = new List<(DateOnly Fecha, Tarifa? TarifaReferencia, decimal Subtotal)>();

            for (var d = dto.FechaInicio; d <= dto.FechaFin; d = d.AddDays(1))
            {
                if ((int)d.DayOfWeek == dto.DiaSemana)
                {
                    if (ocupadas.Contains(d))
                        throw new ReservaSuperpuestaException($"Conflicto de horario el {d:yyyy-MM-dd}.");

                    var ocupados = await _repo.ObtenerHorariosOcupadosAsync(canchaList, d);
                    if (ocupados != null && ocupados.Any(o => o.CanchaId == dto.CanchaId && o.HoraInicio < dto.HoraFin && o.HoraFin > dto.HoraInicio))
                        throw new ReservaSuperpuestaException($"Conflicto de horario o bloqueo de cancha el {d:yyyy-MM-dd}.");

                    var canchaList2 = new List<Tarifa>();
                    var tarifas = await _repo.ObtenerTarifasPorFechaAsync(canchaList, d) ?? canchaList2;
                    decimal subtotal = 0;
                    var h = dto.HoraInicio;
                    Tarifa? tarifaReferencia = null;
                    while (h < dto.HoraFin)
                    {
                        var fin = h.AddHours(1);
                        var tarifa = _repo.ObtenerTarifaVigenteEnMemoria(tarifas, dto.CanchaId, d, h)
                            ?? throw new InvalidOperationException($"No hay tarifa vigente para la cancha {dto.CanchaId} el {d:yyyy-MM-dd} a las {h}.");
                        tarifaReferencia ??= tarifa;
                        subtotal += tarifa.Precio;
                        h = fin;
                    }
                    ocurrencias.Add((d, tarifaReferencia!, subtotal));
                }
            }

            var serie = new ReservaRecurrente
            {
                ClienteId = dto.ClienteId,
                CanchaId = dto.CanchaId,
                DiaSemana = dto.DiaSemana,
                HoraInicio = dto.HoraInicio,
                HoraFin = dto.HoraFin,
                FechaInicio = dto.FechaInicio,
                FechaFin = dto.FechaFin,
                Activa = true,
                FechaCreacion = DateTime.UtcNow
            };
            await _repo.AgregarReservaRecurrenteAsync(serie);

            foreach (var (fecha, tarifaReferencia, subtotal) in ocurrencias)
            {
                _repo.AgregarReserva(new Reserva
                {
                    ClienteId = dto.ClienteId,
                    Fecha = fecha,
                    HoraInicio = dto.HoraInicio,
                    HoraFin = dto.HoraFin,
                    EstadoReservaId = 1,
                    Ambito = "Recurrente",
                    FechaCreacion = DateTime.UtcNow,
                    ReservaRecurrenteId = serie.ReservaRecurrenteId,
                    Total = subtotal,
                    DetalleReservas = new List<DetalleReserva>
                    {
                        new DetalleReserva
                        {
                            CanchaId = dto.CanchaId,
                            TarifaHoraId = tarifaReferencia!.TarifaId,
                            CantidadHoras = (int)horas.TotalHours,
                            Descuento = 0,
                            Recargo = 0,
                            Subtotal = subtotal
                        }
                    }
                });
            }
            await _repo.GuardarAsync();
            return serie;
        }

        public Task<Reserva?> ObtenerReservaPorId(int reservaId)
            => _repo.ObtenerReservaPorIdAsync(reservaId);

        public Task<ReservaRecurrente?> ObtenerReservaRecurrentePorId(int reservaRecurrenteId)
            => _repo.ObtenerReservaRecurrentePorIdAsync(reservaRecurrenteId);

        public async Task CancelarReservaRecurrente(int reservaRecurrenteId)
        {
            var serie = await _repo.ObtenerReservaRecurrentePorIdAsync(reservaRecurrenteId)
                ?? throw new RecursoNoEncontradoException($"No se encontró la serie {reservaRecurrenteId}.");

            serie.Activa = false;
            var hoy = DateOnly.FromDateTime(DateTime.UtcNow);
            var reservas = await _repo.ObtenerReservasPorSerieAsync(reservaRecurrenteId);
            foreach (var r in reservas.Where(r => r.Fecha >= hoy && r.EstadoReservaId == 1))
            {
                r.EstadoReservaId = 2;
            }
            await _repo.GuardarAsync();
        }

        public async Task ConfirmarPagoReserva(int reservaId, ConfirmarPagoDTO dto)
        {
            var reserva = await _repo.ObtenerReservaPorIdAsync(reservaId)
                ?? throw new RecursoNoEncontradoException($"No se encontró la reserva con ID {reservaId}.");

            if (reserva.EstadoReservaId != 4)
                throw new InvalidOperationException("Solo se pueden confirmar reservas en estado PendientePago.");

            if (reserva.ExpiraEn.HasValue && reserva.ExpiraEn.Value < DateTime.UtcNow)
                throw new InvalidOperationException("La reserva pendiente de pago ha expirado.");

            reserva.EstadoReservaId = 1; // Confirmada
            reserva.ExpiraEn = null;
            await _repo.GuardarAsync();
        }

        public async Task MarcarAusente(int reservaId)
        {
            var reserva = await _repo.ObtenerReservaPorIdAsync(reservaId)
                ?? throw new RecursoNoEncontradoException($"No se encontró la reserva con ID {reservaId}.");

            var estadoAusenteId = await _repo.ObtenerEstadoReservaIdPorNombreAsync("Ausente")
                ?? throw new InvalidOperationException("El estado 'Ausente' no está configurado en el sistema.");

            if (reserva.EstadoReservaId == estadoAusenteId)
                throw new InvalidOperationException("La reserva ya fue marcada como ausente.");

            reserva.EstadoReservaId = estadoAusenteId;

            var cliente = await _repo.ObtenerClientePorIdAsync(reserva.ClienteId);
            if (cliente != null)
            {
                cliente.CantidadAusencias += 1;
                if (cliente.CantidadAusencias >= 3)
                {
                    cliente.BloqueadoHasta = DateTime.UtcNow.AddDays(7);
                }
            }

            await _repo.GuardarAsync();
        }

        public async Task<ListaEspera> SuscribirListaEspera(SuscribirListaEsperaDTO dto)
        {
            var item = new ListaEspera
            {
                ClienteId = dto.ClienteId,
                CanchaId = dto.CanchaId,
                Fecha = dto.Fecha,
                HoraInicio = dto.HoraInicio,
                HoraFin = dto.HoraFin,
                Notificado = false,
                FechaCreacion = DateTime.UtcNow
            };
            return await _repo.AgregarListaEsperaAsync(item);
        }

        public async Task<List<ListaEspera>> ObtenerListaEsperaPorCliente(int clienteId)
        {
            return await _repo.ObtenerListaEsperaPorClienteAsync(clienteId);
        }
    }
}