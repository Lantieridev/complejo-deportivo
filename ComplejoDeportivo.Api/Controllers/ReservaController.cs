using Microsoft.AspNetCore.Mvc;
using ComplejoDeportivo.Domain;
using ComplejoDeportivo.Infrastructure.Persistence;
using ComplejoDeportivo.Application.Services;
using ComplejoDeportivo.Application.DTOs;
using Microsoft.AspNetCore.Authorization;
using System.Threading.Tasks; // Agregado
using System.Security.Claims; // Agregado
using ComplejoDeportivo.Application.Repositories; // Agregado
using System.Collections.Generic; // Agregado

namespace ComplejoDeportivo.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class ReservaController : ControllerBase
    {
        private readonly IReservaService _reservaService;
        private readonly IUsuarioRepository _usuarioRepository; // Agregado para seguridad

        public ReservaController(IReservaService reservaService, IUsuarioRepository usuarioRepository) // Modificado
        {
            _reservaService = reservaService;
            _usuarioRepository = usuarioRepository; // Agregado
        }

        [HttpGet("complejos")]
        [AllowAnonymous]
        public async Task<ActionResult<IEnumerable<ComplejoDTO>>> GetComplejos()
        {
            var complejos = await _reservaService.ListarComplejos();
            return Ok(complejos);
        }

        [HttpGet("canchas/{complejoId}")]
        [AllowAnonymous]
        public async Task<ActionResult<IEnumerable<CanchaDTO>>> GetCanchasPorComplejo(int complejoId)
        {
            var canchas = await _reservaService.ListarCanchasPorComplejo(complejoId);
            return Ok(canchas);
        }

        [HttpGet("disponibilidad")]
        [AllowAnonymous]
        public async Task<ActionResult<IEnumerable<HorarioLibreDTO>>> GetHorariosDisponibles(
            [FromQuery] int canchaId,
            [FromQuery] DateOnly fecha)
        {
            var horarios = await _reservaService.ObtenerHorariosDisponiblesCancha(canchaId, fecha);
            return Ok(horarios);
        }

        [HttpGet("disponibilidad/grilla")]
        [AllowAnonymous]
        public async Task<ActionResult<GrillaDisponibilidadDTO>> GetGrillaDisponibilidad(
            [FromQuery] int complejoId,
            [FromQuery] DateOnly fecha)
        {
            var grilla = await _reservaService.ObtenerGrillaDisponibilidad(complejoId, fecha);
            return Ok(grilla);
        }

        private async Task<ActionResult?> EnsureClienteOwnsAsync(int ownerClienteId)
        {
            if (User.FindFirst(ClaimTypes.Role)?.Value != "Cliente") return null;

            var claimEmail = User.FindFirst(ClaimTypes.Email)?.Value;
            if (string.IsNullOrEmpty(claimEmail)) return Unauthorized("Token inválido.");

            var usuario = await _usuarioRepository.GetByEmailAsync(claimEmail);
            if (usuario == null || usuario.ClienteId != ownerClienteId) return Forbid();

            return null;
        }

        private async Task<ActionResult?> EnsureClienteOwnsReservaAsync(int reservaId)
        {
            if (User.FindFirst(ClaimTypes.Role)?.Value != "Cliente") return null;

            var reserva = await _reservaService.ObtenerReservaPorId(reservaId);
            if (reserva == null) return NotFound(new { message = "Reserva no encontrada." });

            return await EnsureClienteOwnsAsync(reserva.ClienteId);
        }

        [HttpPost("{id}/participantes")]
        [Authorize(Roles = "Cliente,Admin,Empleado")]
        public async Task<ActionResult<ParticipanteReserva>> AgregarParticipante(int id, [FromBody] AgregarParticipanteDTO dto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            if (await EnsureClienteOwnsReservaAsync(id) is { } denied) return denied;

            var participante = await _reservaService.AgregarParticipante(id, dto);
            return Ok(participante);
        }

        [HttpGet("{id}/saldo-pendiente")]
        [Authorize(Roles = "Cliente,Admin,Empleado")]
        public async Task<ActionResult<object>> GetSaldoPendiente(int id)
        {
            if (await EnsureClienteOwnsReservaAsync(id) is { } denied) return denied;

            var saldo = await _reservaService.ObtenerSaldoPendiente(id);
            return Ok(new { reservaId = id, saldoPendiente = saldo });
        }

        [HttpGet("publicas")]
        [AllowAnonymous]
        public async Task<ActionResult<IEnumerable<Reserva>>> GetReservasPublicas()
        {
            var reservas = await _reservaService.ObtenerReservasPublicas();
            return Ok(reservas);
        }

        [HttpPost("{id}/unirse")]
        [Authorize(Roles = "Cliente,Admin,Empleado")]
        public async Task<ActionResult<ParticipanteReserva>> UnirseAReservaPublica(int id, [FromQuery] int clienteId)
        {
            if (await EnsureClienteOwnsAsync(clienteId) is { } denied) return denied;

            var participante = await _reservaService.UnirseAReservaPublica(id, clienteId);
            return Ok(participante);
        }

        [HttpPost("recurrente")]
        [Authorize(Roles = "Cliente,Admin,Empleado")]
        public async Task<ActionResult<ReservaRecurrente>> CrearReservaRecurrente([FromBody] CrearReservaRecurrenteDTO dto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            if (await EnsureClienteOwnsAsync(dto.ClienteId) is { } denied) return denied;

            var serie = await _reservaService.CrearReservaRecurrente(dto);
            return Ok(serie);
        }

        [HttpDelete("recurrente/{id}")]
        [Authorize(Roles = "Cliente,Admin,Empleado")]
        public async Task<IActionResult> CancelarReservaRecurrente(int id)
        {
            var userRole = User.FindFirst(ClaimTypes.Role)?.Value;
            if (userRole == "Cliente")
            {
                var claimEmail = User.FindFirst(ClaimTypes.Email)?.Value;
                if (string.IsNullOrEmpty(claimEmail)) return Unauthorized("Token inválido.");

                var usuario = await _usuarioRepository.GetByEmailAsync(claimEmail);
                var serie = await _reservaService.ObtenerReservaRecurrentePorId(id);
                if (serie == null) return NotFound(new { message = "Serie recurrente no encontrada." });
                if (usuario == null || usuario.ClienteId != serie.ClienteId)
                {
                    return Forbid();
                }
            }

            await _reservaService.CancelarReservaRecurrente(id);
            return Ok(new { mensaje = "Serie recurrente cancelada." });
        }

        [HttpPost("{id}/confirmar-pago")]
        [Authorize(Roles = "Cliente,Admin,Empleado")]
        public async Task<IActionResult> ConfirmarPago(int id, [FromBody] ConfirmarPagoDTO dto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            if (await EnsureClienteOwnsReservaAsync(id) is { } denied) return denied;

            await _reservaService.ConfirmarPagoReserva(id, dto);
            return Ok(new { mensaje = "Pago confirmado y reserva confirmada." });
        }

        [HttpPut("{id}/ausente")]
        [Authorize(Roles = "Admin,Empleado")]
        public async Task<IActionResult> MarcarAusente(int id)
        {
            await _reservaService.MarcarAusente(id);
            return Ok(new { mensaje = "Reserva marcada como ausente." });
        }

        [HttpPost("lista-espera")]
        [Authorize(Roles = "Cliente,Admin,Empleado")]
        public async Task<ActionResult<ListaEspera>> SuscribirListaEspera([FromBody] SuscribirListaEsperaDTO dto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            if (await EnsureClienteOwnsAsync(dto.ClienteId) is { } denied) return denied;

            var created = await _reservaService.SuscribirListaEspera(dto);
            return Ok(created);
        }

        [HttpGet("lista-espera/cliente/{clienteId}")]
        [Authorize(Roles = "Cliente,Admin,Empleado")]
        public async Task<ActionResult<IEnumerable<ListaEspera>>> GetListaEsperaPorCliente(int clienteId)
        {
            if (await EnsureClienteOwnsAsync(clienteId) is { } denied) return denied;

            var items = await _reservaService.ObtenerListaEsperaPorCliente(clienteId);
            return Ok(items);
        }

        [HttpPost]
        [Authorize(Roles = "Cliente,Admin,Empleado")]
        public async Task<ActionResult<ReservaDTO>> CrearReserva([FromBody] CrearReservaDTO dto) // <--- [FromBody]
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            try
            {
                // --- Mejora de Seguridad: Validar que el cliente solo reserve para sí mismo ---
                var userRole = User.FindFirst(ClaimTypes.Role)?.Value;
                if (userRole == "Cliente")
                {
                    var claimEmail = User.FindFirst(ClaimTypes.Email)?.Value;
                    if (string.IsNullOrEmpty(claimEmail)) return Unauthorized("Token inválido.");
                    
                    var usuario = await _usuarioRepository.GetByEmailAsync(claimEmail);
                    if (usuario == null || usuario.ClienteId != dto.ClienteId)
                    {
                        return Forbid(); // 403 Prohibido. No puede reservar por otro cliente.
                    }
                }
                // --- Fin de validación ---

                var nuevaReserva = await _reservaService.CrearReserva(dto); 
                
                // Corregido: Usar string "GetReservasCliente"
                return CreatedAtAction("GetReservasCliente", new { clienteId = nuevaReserva.ClienteId }, nuevaReserva);
            }
            catch (Exception ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        [HttpGet("cliente/{clienteId}")]
        [Authorize(Roles = "Cliente,Admin,Empleado")]
        public async Task<ActionResult<IEnumerable<ReservaDTO>>> GetReservasCliente(int clienteId) 
        {
            // --- Cambio de Seguridad: Validar que el cliente solo vea sus reservas ---
            var userRole = User.FindFirst(ClaimTypes.Role)?.Value;
            if (userRole == "Cliente")
            {
                var claimEmail = User.FindFirst(ClaimTypes.Email)?.Value;
                if (string.IsNullOrEmpty(claimEmail)) return Unauthorized("Token inválido.");

                var usuario = await _usuarioRepository.GetByEmailAsync(claimEmail);
                
                if (usuario == null || usuario.ClienteId != clienteId)
                {
                    return Forbid(); // 403 Prohibido. No puede ver reservas ajenas.
                }
            }
            // --- Fin de validación ---

            var reservas = await _reservaService.ListarReservasCliente(clienteId); 
            return Ok(reservas);
        }

        [HttpPut("cancelar")]
        [Authorize(Roles = "Cliente,Admin,Empleado")]
        public async Task<IActionResult> CancelarReserva([FromBody] CancelarReservaDTO dto) // <--- [FromBody]
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            try
            {
                // --- Mejora de Seguridad: Validar que el cliente solo cancele para sí mismo ---
                var userRole = User.FindFirst(ClaimTypes.Role)?.Value;
                if (userRole == "Cliente")
                {
                    var claimEmail = User.FindFirst(ClaimTypes.Email)?.Value;
                    if (string.IsNullOrEmpty(claimEmail)) return Unauthorized("Token inválido.");
                    
                    var usuario = await _usuarioRepository.GetByEmailAsync(claimEmail);
                    if (usuario == null || usuario.ClienteId != dto.ClienteId)
                    {
                        return Forbid(); // 403 Prohibido. No puede cancelar por otro cliente.
                    }
                }
                // --- Fin de validación ---

                var cancelada = await _reservaService.CancelarReserva(dto); 
                if (cancelada)
                {
                    return NoContent(); 
                }
                else
                {
                    return NotFound(new { message = "Reserva no encontrada o no pertenece al cliente." });
                }
            }
            catch (Exception ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }
    }
}