using ComplejoDeportivo.Application.Repositories;
using ComplejoDeportivo.Infrastructure.Persistence;
using ComplejoDeportivo.Application.DTOs;
using ComplejoDeportivo.Domain;
using Microsoft.EntityFrameworkCore; 
using System.Threading.Tasks; 
using System.Collections.Generic; // Agregado
using System.Linq; // Agregado
using System; // Agregado

namespace ComplejoDeportivo.Infrastructure.Repositories
{
    public class ReservaRepository : IReservaRepository
    {
        private readonly ComplejoDeportivoContext _contexto;
        private static readonly TimeOnly _horaLuz = new TimeOnly(19, 0, 0); // Hora a la que entra la tarifa nocturna

        public ReservaRepository(ComplejoDeportivoContext contexto)
        {
            _contexto = contexto;
        }

        public async Task<List<DisponibilidadCanchaDTO>> ObtenerTurnosDisponiblesAsync(int canchaId, DateOnly fecha, TimeOnly apertura, TimeOnly cierre)
        {
            // Two queries in total (reservations + blocks), then the free slots are computed in memory.
            var reservas = await (from r in _contexto.Reservas
                                  join d in _contexto.DetalleReservas on r.ReservaId equals d.ReservaId
                                  where d.CanchaId == canchaId && r.Fecha == fecha
                                  select new { r.HoraInicio, r.HoraFin }).ToListAsync();

            var bloqueos = await _contexto.BloqueoCanchas
                .Where(b => b.CanchaId == canchaId && b.Fecha == fecha)
                .Select(b => new { b.HoraInicio, b.HoraFin })
                .ToListAsync();

            var turnos = new List<DisponibilidadCanchaDTO>();
            var hora = apertura;

            while (hora.AddHours(1) > hora && hora.AddHours(1) <= cierre) // the > check stops TimeOnly wrapping past midnight
            {
                var horaFin = hora.AddHours(1);
                var inicio = hora;

                if (!reservas.Any(r => r.HoraInicio < horaFin && r.HoraFin > inicio)
                    && !bloqueos.Any(b => b.HoraInicio < horaFin && b.HoraFin > inicio))
                {
                    turnos.Add(new DisponibilidadCanchaDTO
                    {
                        CanchaId = canchaId,
                        Fecha = fecha,
                        HoraInicio = hora,
                        HoraFin = horaFin
                    });
                }

                hora = hora.AddHours(1);
            }

            return turnos;
        }

        public async Task<bool> ExisteReservaSuperpuestaAsync(int canchaId, DateOnly fecha, TimeOnly inicio, TimeOnly fin)
        {
            return await (from r in _contexto.Reservas
                    join d in _contexto.DetalleReservas on r.ReservaId equals d.ReservaId
                    where d.CanchaId == canchaId
                    && r.Fecha == fecha
                    && r.HoraInicio < fin
                    && r.HoraFin > inicio
                    select r).AnyAsync();
        }

        public async Task<List<DateOnly>> ObtenerFechasConReservaSuperpuestaAsync(int canchaId, DateOnly desde, DateOnly hasta, TimeOnly inicio, TimeOnly fin)
        {
            return await (from r in _contexto.Reservas
                          join d in _contexto.DetalleReservas on r.ReservaId equals d.ReservaId
                          where d.CanchaId == canchaId
                                && r.Fecha >= desde && r.Fecha <= hasta
                                && r.HoraInicio < fin && r.HoraFin > inicio
                          select r.Fecha).Distinct().ToListAsync();
        }

        public async Task<bool> ExisteBloqueoAsync(int canchaId, DateOnly fecha, TimeOnly inicio, TimeOnly fin)
        {
            return await _contexto.BloqueoCanchas
                .AnyAsync(b => b.CanchaId == canchaId
                    && b.Fecha == fecha
                    && b.HoraInicio < fin
                    && b.HoraFin > inicio);
        }

        public async Task<List<HorarioOcupadoDTO>> ObtenerHorariosOcupadosAsync(List<int> canchaIds, DateOnly fecha)
        {
            var reservas = from r in _contexto.Reservas
                           from d in r.DetalleReservas
                           where r.Fecha == fecha && canchaIds.Contains(d.CanchaId)
                           select new HorarioOcupadoDTO
                           {
                               CanchaId = d.CanchaId,
                               HoraInicio = r.HoraInicio,
                               HoraFin = r.HoraFin
                           };

            var bloqueos = from b in _contexto.BloqueoCanchas
                           where b.Fecha == fecha && canchaIds.Contains(b.CanchaId)
                           select new HorarioOcupadoDTO
                           {
                               CanchaId = b.CanchaId,
                               HoraInicio = b.HoraInicio,
                               HoraFin = b.HoraFin
                           };

            return await reservas.Concat(bloqueos).ToListAsync();
        }

        public async Task<List<Tarifa>> ObtenerTarifasPorFechaAsync(List<int> canchaIds, DateOnly fecha)
        {
            return await _contexto.Tarifas
                .Where(t => canchaIds.Contains(t.CanchaId) && t.FechaVigencia <= fecha)
                .ToListAsync();
        }

        public Tarifa ObtenerTarifaVigenteEnMemoria(IEnumerable<Tarifa> tarifas, int canchaId, DateOnly fecha, TimeOnly hora)
        {
            bool requiereLuz = hora >= _horaLuz;
            int diaSemana = (int)fecha.DayOfWeek;

            var tarifa = tarifas
                .Where(t => t.CanchaId == canchaId 
                            && t.EsActual 
                            && t.ContratoLuz == requiereLuz 
                            && t.FechaVigencia <= fecha
                            && (t.DiaSemana == diaSemana || t.DiaSemana == null))
                .OrderByDescending(t => t.DiaSemana.HasValue)
                .ThenByDescending(t => t.FechaVigencia)
                .FirstOrDefault();

            if (tarifa == null && requiereLuz)
            {
                tarifa = tarifas
                    .Where(t => t.CanchaId == canchaId 
                                && t.EsActual 
                                && t.ContratoLuz == false 
                                && t.FechaVigencia <= fecha)
                    .OrderByDescending(t => t.FechaVigencia)
                    .FirstOrDefault();
            }

            if (tarifa == null)
            {
                var fallback = tarifas
                    .Where(t => t.CanchaId == canchaId && t.FechaVigencia <= fecha)
                    .OrderByDescending(t => t.FechaVigencia)
                    .FirstOrDefault();
                if (fallback != null) return fallback;
            }

            if (tarifa != null) return tarifa;

            throw new InvalidOperationException($"No se encontró tarifa vigente para la cancha {canchaId} en la fecha {fecha} a las {hora}.");
        }

        public async Task<Tarifa> ObtenerTarifaVigenteAsync(int canchaId, DateOnly fecha, TimeOnly hora)
        {
            bool requiereLuz = hora >= _horaLuz;

            var tarifa = await _contexto.Tarifas
                .Where(t => t.CanchaId == canchaId
                            && t.EsActual
                            && t.ContratoLuz == requiereLuz
                            && t.FechaVigencia <= fecha)
                .OrderByDescending(t => t.FechaVigencia)
                .FirstOrDefaultAsync();

            if (tarifa == null && requiereLuz)
            {
                tarifa = await _contexto.Tarifas
                    .Where(t => t.CanchaId == canchaId
                                && t.EsActual
                                && t.ContratoLuz == false
                                && t.FechaVigencia <= fecha)
                    .OrderByDescending(t => t.FechaVigencia)
                    .FirstOrDefaultAsync();
            }

            if (tarifa == null)
            {
			    var fallback = await _contexto.Tarifas
				    .Where(t => t.CanchaId == canchaId && t.FechaVigencia <= fecha)
				    .OrderByDescending(t => t.FechaVigencia)
				    .FirstOrDefaultAsync();
                if (fallback != null) return fallback;
            }

			if (tarifa != null) return tarifa;

			throw new InvalidOperationException($"No se encontró tarifa vigente para la cancha {canchaId} en la fecha {fecha} a las {hora}.");
        }

        public async Task<Reserva?> ObtenerReservaPorIdAsync(int reservaId)
        {
            return await _contexto.Reservas.FirstOrDefaultAsync(r => r.ReservaId == reservaId);
        }

        public async Task<List<Reserva>> ObtenerReservasPorCliente(int clienteId)
        {
            return await _contexto.Reservas
                .Where(r => r.ClienteId == clienteId)
                .Include(r => r.EstadoReserva) 
                .Include(r => r.DetalleReservas) 
                    .ThenInclude(d => d.Cancha) 
                .OrderByDescending(r => r.Fecha)
                .ToListAsync(); 
        }

        public void AgregarReserva(Reserva reserva)
        {
            _contexto.Reservas.Add(reserva);
        }

        public void AgregarDetalle(DetalleReserva detalle)
        {
            _contexto.DetalleReservas.Add(detalle);
        }

        public async Task<Reserva> CrearReservaConDetallesAsync(Reserva reserva, List<DetalleReserva> detalles)
        {
            using var transaction = await _contexto.Database.BeginTransactionAsync();
            try
            {
                _contexto.Reservas.Add(reserva);
                await _contexto.SaveChangesAsync();

                foreach (var detalle in detalles)
                {
                    detalle.ReservaId = reserva.ReservaId;
                    _contexto.DetalleReservas.Add(detalle);
                }

                await _contexto.SaveChangesAsync();
                await transaction.CommitAsync();
                return reserva;
            }
            catch (Exception)
            {
                await transaction.RollbackAsync();
                throw;
            }
        }

        public async Task<string> ObtenerNombreCanchaAsync(int canchaId)
        {
            var cancha = await _contexto.Canchas.FindAsync(canchaId);
            return cancha?.Nombre ?? "N/A";
        }
        public async Task<List<ComplejoDTO>> ObtenerComplejosAsync()
        {
            return await _contexto.Complejos
                .Select(c => new ComplejoDTO
                {
                    ComplejoId = c.ComplejoId,
                    Nombre = c.Nombre
                }).ToListAsync();
        }

        public async Task<List<CanchaDTO>> ObtenerCanchasPorComplejoAsync(int complejoId)
        {
            return await _contexto.Canchas
                .Where(c => c.ComplejoId == complejoId)
                .Select(c => new CanchaDTO(c)
                {
                    CanchaId = c.CanchaId,
                    Nombre = c.Nombre
                }).ToListAsync();
        }
        public async Task<List<HorarioLibreDTO>> ObtenerHorariosDisponiblesCanchaAsync(int canchaId, DateOnly fecha, TimeOnly apertura, TimeOnly cierre)
        {
            // One query for the whole day, then the free slots are computed in memory.
            var ocupadas = await _contexto.Reservas
                .Where(r => r.DetalleReservas.Any(d => d.CanchaId == canchaId) && r.Fecha == fecha)
                .Select(r => new { r.HoraInicio, r.HoraFin })
                .ToListAsync();

            List<HorarioLibreDTO> resultado = new List<HorarioLibreDTO>();

            for (TimeOnly hora = apertura; hora < cierre; hora = hora.AddHours(1))
            {
                TimeOnly inicio = hora;
                TimeOnly siguiente = hora.Add(TimeSpan.FromHours(1));

                if (!ocupadas.Any(r => inicio < r.HoraFin && siguiente > r.HoraInicio))
                {
                    resultado.Add(new HorarioLibreDTO
                    {
                        HoraInicio = hora,
                        HoraFin = siguiente
                    });
                }
            }

            return resultado;
        }

        public async Task<GrillaDisponibilidadDTO> ObtenerGrillaDisponibilidadAsync(int complejoId, DateOnly fecha, TimeOnly apertura, TimeOnly cierre)
        {
            var canchas = await _contexto.Canchas
                .Where(c => c.ComplejoId == complejoId)
                .OrderBy(c => c.CanchaId)
                .Select(c => new { c.CanchaId, c.Nombre })
                .ToListAsync();

            var canchaIds = canchas.Select(c => c.CanchaId).ToList();

            var reservasOcupadas = canchaIds.Count == 0
                ? new List<(int CanchaId, TimeOnly HoraInicio, TimeOnly HoraFin)>()
                : (await (from r in _contexto.Reservas
                          join d in _contexto.DetalleReservas on r.ReservaId equals d.ReservaId
                          where canchaIds.Contains(d.CanchaId)
                                && r.Fecha == fecha
                                && r.EstadoReservaId != 2
                          select new { d.CanchaId, r.HoraInicio, r.HoraFin })
                          .ToListAsync())
                          .Select(x => (x.CanchaId, x.HoraInicio, x.HoraFin))
                          .ToList();

            var bloqueos = canchaIds.Count == 0
                ? new List<(int CanchaId, TimeOnly HoraInicio, TimeOnly HoraFin)>()
                : (await _contexto.BloqueoCanchas
                          .Where(b => canchaIds.Contains(b.CanchaId) && b.Fecha == fecha)
                          .Select(b => new { b.CanchaId, b.HoraInicio, b.HoraFin })
                          .ToListAsync())
                          .Select(x => (x.CanchaId, x.HoraInicio, x.HoraFin))
                          .ToList();

            var canchasGrilla = canchas.Select(c =>
            {
                var ocupadosCancha = reservasOcupadas
                    .Where(r => r.CanchaId == c.CanchaId)
                    .Concat(bloqueos.Where(b => b.CanchaId == c.CanchaId))
                    .ToList();
                var bloques = new List<BloqueHorarioGrillaDTO>();

                for (TimeOnly hora = apertura; hora.AddHours(1) > hora && hora.AddHours(1) <= cierre; hora = hora.AddHours(1))
                {
                    TimeOnly siguiente = hora.AddHours(1);
                    bool ocupado = ocupadosCancha.Any(o => hora < o.HoraFin && siguiente > o.HoraInicio);

                    bloques.Add(new BloqueHorarioGrillaDTO
                    {
                        HoraInicio = hora,
                        HoraFin = siguiente,
                        Disponible = !ocupado
                    });
                }

                return new CanchaGrillaDTO
                {
                    CanchaId = c.CanchaId,
                    Nombre = c.Nombre,
                    Bloques = bloques
                };
            }).ToList();

            return new GrillaDisponibilidadDTO
            {
                ComplejoId = complejoId,
                Fecha = fecha,
                Canchas = canchasGrilla
            };
        }
        public async Task<ReservaRecurrente> AgregarReservaRecurrenteAsync(ReservaRecurrente serie)
        {
            await _contexto.ReservaRecurrentes.AddAsync(serie);
            await _contexto.SaveChangesAsync();
            return serie;
        }

        public async Task<ReservaRecurrente?> ObtenerReservaRecurrentePorIdAsync(int id)
        {
            return await _contexto.ReservaRecurrentes.FirstOrDefaultAsync(r => r.ReservaRecurrenteId == id);
        }

        public async Task<List<Reserva>> ObtenerReservasPorSerieAsync(int reservaRecurrenteId)
        {
            return await _contexto.Reservas
                .Where(r => r.ReservaRecurrenteId == reservaRecurrenteId)
                .ToListAsync();
        }


        public async Task<int?> ObtenerEstadoReservaIdPorNombreAsync(string nombre)
        {
            return await _contexto.EstadoReservas
                .Where(e => e.Nombre == nombre)
                .Select(e => (int?)e.EstadoReservaId)
                .FirstOrDefaultAsync();
        }

        public async Task<Cliente?> ObtenerClientePorIdAsync(int clienteId)
        {
            return await _contexto.Clientes.FirstOrDefaultAsync(c => c.ClienteId == clienteId);
        }

        public async Task<ListaEspera> AgregarListaEsperaAsync(ListaEspera item)
        {
            await _contexto.ListaEsperas.AddAsync(item);
            await _contexto.SaveChangesAsync();
            return item;
        }

        public async Task<List<ListaEspera>> ObtenerListaEsperaPorClienteAsync(int clienteId)
        {
            return await _contexto.ListaEsperas
                .Where(l => l.ClienteId == clienteId)
                .OrderByDescending(l => l.FechaCreacion)
                .ToListAsync();
        }

        public async Task<List<ListaEspera>> ObtenerListaEsperaCoincidenteAsync(IEnumerable<int> canchaIds, DateOnly fecha, TimeOnly horaInicio, TimeOnly horaFin)
        {
            var ids = canchaIds.ToList();
            return await _contexto.ListaEsperas
                .Where(l => !l.Notificado
                            && ids.Contains(l.CanchaId)
                            && l.Fecha == fecha
                            && l.HoraInicio < horaFin
                            && l.HoraFin > horaInicio)
                .ToListAsync();
        }

        public async Task<ParticipanteReserva> AgregarParticipanteAsync(ParticipanteReserva participante)
        {
            await _contexto.ParticipanteReservas.AddAsync(participante);
            await _contexto.SaveChangesAsync();
            return participante;
        }

        public async Task<List<ParticipanteReserva>> ObtenerParticipantesPorReservaAsync(int reservaId)
        {
            return await _contexto.ParticipanteReservas
                .Where(p => p.ReservaId == reservaId)
                .ToListAsync();
        }

        public async Task<List<Reserva>> ObtenerReservasPublicasAsync()
        {
            return await _contexto.Reservas
                .Where(r => r.EsPublica && r.CuposDisponibles > 0 && r.EstadoReservaId == 1)
                .OrderBy(r => r.Fecha)
                .ThenBy(r => r.HoraInicio)
                .ToListAsync();
        }

        public async Task GuardarAsync()
        {
            await _contexto.SaveChangesAsync();
        }
    }
}