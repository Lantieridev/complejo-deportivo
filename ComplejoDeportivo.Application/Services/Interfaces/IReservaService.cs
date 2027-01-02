using ComplejoDeportivo.Application.DTOs;
using ComplejoDeportivo.Domain;
using System.Threading.Tasks; 
using System.Collections.Generic; // Agregado

namespace ComplejoDeportivo.Application.Services
{
    public interface IReservaService
    {
        Task<List<DisponibilidadCanchaDTO>> ObtenerTurnosDisponibles(int canchaId, DateOnly fecha);
        Task<ReservaDTO> CrearReserva(CrearReservaDTO dto);
        Task<List<ReservaDTO>> ListarReservasCliente(int clienteId);
        Task<bool> CancelarReserva(CancelarReservaDTO dto);
        Task<List<ComplejoDTO>> ListarComplejos();
        Task<List<CanchaDTO>> ListarCanchasPorComplejo(int complejoId);
        Task<List<HorarioLibreDTO>> ObtenerHorariosDisponiblesCancha(int canchaId, DateOnly fecha);
        Task<GrillaDisponibilidadDTO> ObtenerGrillaDisponibilidad(int complejoId, DateOnly fecha);
        Task<ParticipanteReserva> AgregarParticipante(int reservaId, AgregarParticipanteDTO dto);
        Task<decimal> ObtenerSaldoPendiente(int reservaId);
        Task<List<Reserva>> ObtenerReservasPublicas();
        Task<ParticipanteReserva> UnirseAReservaPublica(int reservaId, int clienteId);
        Task<ReservaRecurrente> CrearReservaRecurrente(CrearReservaRecurrenteDTO dto);
        Task<Reserva?> ObtenerReservaPorId(int reservaId);
        Task<ReservaRecurrente?> ObtenerReservaRecurrentePorId(int reservaRecurrenteId);
        Task CancelarReservaRecurrente(int reservaRecurrenteId);
        Task ConfirmarPagoReserva(int reservaId, ConfirmarPagoDTO dto);
        Task MarcarAusente(int reservaId);

        Task<ListaEspera> SuscribirListaEspera(SuscribirListaEsperaDTO dto);
        Task<List<ListaEspera>> ObtenerListaEsperaPorCliente(int clienteId);
    }
}