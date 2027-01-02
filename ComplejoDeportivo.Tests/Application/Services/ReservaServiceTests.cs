using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using ComplejoDeportivo.Application.DTOs;
using ComplejoDeportivo.Application.Repositories;
using ComplejoDeportivo.Application.Services;
using ComplejoDeportivo.Domain;
using FluentAssertions;
using Moq;
using Xunit;

namespace ComplejoDeportivo.Tests.Application.Services
{
    public class ReservaServiceTests
    {
        private readonly Mock<IReservaRepository> _repoMock;
        private readonly ReservaService _service;

        public ReservaServiceTests()
        {
            _repoMock = new Mock<IReservaRepository>();
            _service = new ReservaService(_repoMock.Object);
        }

        [Fact]
        public async Task ObtenerTurnosDisponibles_ShouldReturnList()
        {
            var fecha = new DateOnly(2023, 10, 10);
            var expected = new List<DisponibilidadCanchaDTO>();
            _repoMock.Setup(r => r.ObtenerTurnosDisponiblesAsync(1, fecha, new TimeOnly(8,0), new TimeOnly(23,0)))
                .ReturnsAsync(expected);

            var result = await _service.ObtenerTurnosDisponibles(1, fecha);

            result.Should().BeEquivalentTo(expected);
        }

        [Fact]
        public async Task CrearReserva_NullCanchas_ThrowsException()
        {
            var dto = new CrearReservaDTO { CanchaIds = null };

            var act = async () => await _service.CrearReserva(dto);

            await act.Should().ThrowAsync<Exception>().WithMessage("Debe seleccionar al menos una cancha.");
        }

        [Fact]
        public async Task CrearReserva_EmptyCanchas_ThrowsException()
        {
            var dto = new CrearReservaDTO { CanchaIds = new List<int>() };

            var act = async () => await _service.CrearReserva(dto);

            await act.Should().ThrowAsync<Exception>().WithMessage("Debe seleccionar al menos una cancha.");
        }

        [Theory]
        [InlineData("10:00:00", "10:30:00")]
        [InlineData("10:00:00", "11:30:00")]
        [InlineData("10:00:00", "10:00:00")]
        public async Task CrearReserva_InvalidHours_ThrowsException(string start, string end)
        {
            var dto = new CrearReservaDTO 
            { 
                CanchaIds = new List<int> { 1 },
                HoraInicio = TimeOnly.Parse(start),
                HoraFin = TimeOnly.Parse(end)
            };

            var act = async () => await _service.CrearReserva(dto);

            await act.Should().ThrowAsync<Exception>().WithMessage("Las reservas deben ser en bloques de 1 hora.");
        }

        [Fact]
        public async Task CrearReserva_PastDateTime_ThrowsException()
        {
            var dto = new CrearReservaDTO
            {
                CanchaIds = new List<int> { 1 },
                Fecha = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-1)),
                HoraInicio = new TimeOnly(10, 0),
                HoraFin = new TimeOnly(11, 0)
            };

            var act = async () => await _service.CrearReserva(dto);

            await act.Should().ThrowAsync<InvalidOperationException>()
                .WithMessage("No se puede reservar en una fecha u horario pasado.");
        }

        [Fact]
        public async Task CrearReserva_ScheduleOccupied_ThrowsException()
        {
            var dto = new CrearReservaDTO 
            { 
                CanchaIds = new List<int> { 1 },
                Fecha = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1)),
                HoraInicio = new TimeOnly(10, 0),
                HoraFin = new TimeOnly(12, 0)
            };

            var ocupados = new List<HorarioOcupadoDTO> 
            {
                new HorarioOcupadoDTO { CanchaId = 1, HoraInicio = new TimeOnly(10, 30), HoraFin = new TimeOnly(11, 30) }
            };

            _repoMock.Setup(r => r.ObtenerHorariosOcupadosAsync(It.IsAny<List<int>>(), dto.Fecha)).ReturnsAsync(ocupados);
            _repoMock.Setup(r => r.ObtenerTarifasPorFechaAsync(It.IsAny<List<int>>(), dto.Fecha)).ReturnsAsync(new List<Tarifa>());

            var act = async () => await _service.CrearReserva(dto);

            await act.Should().ThrowAsync<Exception>().WithMessage("Horario ocupado en cancha ID 1: 10:00 - 11:00");
        }

        [Fact]
        public async Task CrearReserva_NonOverlappingOccupiedSlot_Succeeds()
        {
            // Non-empty "ocupados" list whose slots do NOT overlap the requested time, so the
            // `o.HoraInicio < fin && o.HoraFin > h` predicate actually runs. One slot is entirely
            // before the window (first condition false, short-circuits) and one entirely after
            // (first condition true, second false) — as opposed to an empty list, where .Any()
            // never invokes the predicate at all.
            var dto = new CrearReservaDTO
            {
                CanchaIds = new List<int> { 1 },
                Fecha = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1)),
                HoraInicio = new TimeOnly(10, 0),
                HoraFin = new TimeOnly(11, 0),
                ClienteId = 5,
                Ambito = "App"
            };

            var ocupados = new List<HorarioOcupadoDTO>
            {
                new HorarioOcupadoDTO { CanchaId = 1, HoraInicio = new TimeOnly(6, 0), HoraFin = new TimeOnly(7, 0) },
                new HorarioOcupadoDTO { CanchaId = 1, HoraInicio = new TimeOnly(15, 0), HoraFin = new TimeOnly(16, 0) }
            };
            var tarifas = new List<Tarifa> { new Tarifa { TarifaId = 10, CanchaId = 1, Precio = 100 } };

            _repoMock.Setup(r => r.ObtenerHorariosOcupadosAsync(It.IsAny<List<int>>(), dto.Fecha)).ReturnsAsync(ocupados);
            _repoMock.Setup(r => r.ObtenerTarifasPorFechaAsync(It.IsAny<List<int>>(), dto.Fecha)).ReturnsAsync(tarifas);
            _repoMock.Setup(r => r.ObtenerTarifaVigenteEnMemoria(It.IsAny<IEnumerable<Tarifa>>(), 1, dto.Fecha, It.IsAny<TimeOnly>()))
                .Returns(new Tarifa { TarifaId = 10, Precio = 100 });
            _repoMock.Setup(r => r.CrearReservaConDetallesAsync(It.IsAny<Reserva>(), It.IsAny<List<DetalleReserva>>()))
                .ReturnsAsync((Reserva r, List<DetalleReserva> d) => { r.ReservaId = 100; return r; });
            _repoMock.Setup(r => r.ObtenerNombreCanchaAsync(1)).ReturnsAsync("Cancha Uno");

            var result = await _service.CrearReserva(dto);

            result.ReservaId.Should().Be(100);
        }

        [Fact]
        public async Task CrearReserva_Success_ReturnsReservaDTO()
        {
            var dto = new CrearReservaDTO 
            { 
                CanchaIds = new List<int> { 1, 1 }, // Duplicate to test Distinct
                Fecha = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1)),
                HoraInicio = new TimeOnly(10, 0),
                HoraFin = new TimeOnly(12, 0),
                ClienteId = 5,
                Ambito = "App"
            };

            var tarifas = new List<Tarifa> { new Tarifa { TarifaId = 10, CanchaId = 1, Precio = 100 } };

            _repoMock.Setup(r => r.ObtenerHorariosOcupadosAsync(It.IsAny<List<int>>(), dto.Fecha)).ReturnsAsync(new List<HorarioOcupadoDTO>());
            _repoMock.Setup(r => r.ObtenerTarifasPorFechaAsync(It.IsAny<List<int>>(), dto.Fecha)).ReturnsAsync(tarifas);
            
            _repoMock.Setup(r => r.ObtenerTarifaVigenteEnMemoria(It.IsAny<IEnumerable<Tarifa>>(), 1, dto.Fecha, It.IsAny<TimeOnly>()))
                .Returns(new Tarifa { TarifaId = 10, Precio = 100 });

            _repoMock.Setup(r => r.CrearReservaConDetallesAsync(It.IsAny<Reserva>(), It.IsAny<List<DetalleReserva>>()))
                .ReturnsAsync((Reserva r, List<DetalleReserva> d) => {
                    r.ReservaId = 99;
                    return r;
                });

            _repoMock.Setup(r => r.ObtenerNombreCanchaAsync(1)).ReturnsAsync("Cancha Uno");

            var result = await _service.CrearReserva(dto);

            result.Should().NotBeNull();
            result.ReservaId.Should().Be(99);
            result.ClienteId.Should().Be(5);
            result.Total.Should().Be(200); // 2 horas * 100
            result.Detalles.Should().HaveCount(1);
            result.Detalles.First().NombreCancha.Should().Be("Cancha Uno");
            result.Detalles.First().Subtotal.Should().Be(200);
            result.Detalles.First().CantidadHoras.Should().Be(2);
        }

        [Fact]
        public async Task ListarReservasCliente_ShouldReturnList()
        {
            var reservas = new List<Reserva>
            {
                new Reserva 
                { 
                    ReservaId = 1, 
                    ClienteId = 5, 
                    EstadoReserva = new EstadoReserva { Nombre = "Confirmada" },
                    DetalleReservas = new List<DetalleReserva> 
                    {
                        new DetalleReserva { DetalleReservaId = 1, Cancha = new Cancha { Nombre = "Cancha 1" } },
                        new DetalleReserva { DetalleReservaId = 2, Cancha = null }
                    }
                },
                new Reserva
                {
                    ReservaId = 2,
                    ClienteId = 5,
                    EstadoReserva = null,
                    DetalleReservas = new List<DetalleReserva>()
                }
            };

            _repoMock.Setup(r => r.ObtenerReservasPorCliente(5)).ReturnsAsync(reservas);

            var result = await _service.ListarReservasCliente(5);

            result.Should().HaveCount(2);
            result[0].Estado.Should().Be("Confirmada");
            result[0].Detalles.Should().HaveCount(2);
            result[0].Detalles[0].NombreCancha.Should().Be("Cancha 1");
            result[0].Detalles[1].NombreCancha.Should().Be("N/A");
            
            result[1].Estado.Should().Be("Desconocido");
        }

        [Fact]
        public async Task CancelarReserva_ReservaNull_ReturnsFalse()
        {
            var dto = new CancelarReservaDTO { ReservaId = 1, ClienteId = 5 };
            _repoMock.Setup(r => r.ObtenerReservaPorIdAsync(1)).ReturnsAsync((Reserva?)null);

            var result = await _service.CancelarReserva(dto);

            result.Should().BeFalse();
        }

        [Fact]
        public async Task CancelarReserva_DifferentClient_ReturnsFalse()
        {
            var dto = new CancelarReservaDTO { ReservaId = 1, ClienteId = 5 };
            _repoMock.Setup(r => r.ObtenerReservaPorIdAsync(1)).ReturnsAsync(new Reserva { ClienteId = 10 });

            var result = await _service.CancelarReserva(dto);

            result.Should().BeFalse();
        }

        [Fact]
        public async Task CancelarReserva_NotConfirmed_ThrowsException()
        {
            var dto = new CancelarReservaDTO { ReservaId = 1, ClienteId = 5 };
            _repoMock.Setup(r => r.ObtenerReservaPorIdAsync(1)).ReturnsAsync(new Reserva { ClienteId = 5, EstadoReservaId = 2 });

            var act = async () => await _service.CancelarReserva(dto);

            await act.Should().ThrowAsync<Exception>().WithMessage("La reserva no se puede cancelar porque no está 'Confirmada'.");
        }

        [Fact]
        public async Task CancelarReserva_LessThan24Hours_ThrowsException()
        {
            var dto = new CancelarReservaDTO { ReservaId = 1, ClienteId = 5 };
            var reserva = new Reserva 
            { 
                ClienteId = 5, 
                EstadoReservaId = 1,
                Fecha = DateOnly.FromDateTime(DateTime.Now),
                HoraInicio = TimeOnly.FromDateTime(DateTime.Now.AddHours(12)) // less than 24 hours
            };
            _repoMock.Setup(r => r.ObtenerReservaPorIdAsync(1)).ReturnsAsync(reserva);

            var act = async () => await _service.CancelarReserva(dto);

            await act.Should().ThrowAsync<Exception>().WithMessage("La reserva solo se puede cancelar con 24 horas de anticipación.");
        }

        [Fact]
        public async Task CancelarReserva_Valid_UpdatesStateAndReturnsTrue()
        {
            var dto = new CancelarReservaDTO { ReservaId = 1, ClienteId = 5 };
            var reserva = new Reserva 
            { 
                ClienteId = 5, 
                EstadoReservaId = 1,
                Fecha = DateOnly.FromDateTime(DateTime.Now.AddDays(2)), // more than 24 hours
                HoraInicio = TimeOnly.FromDateTime(DateTime.Now)
            };
            _repoMock.Setup(r => r.ObtenerReservaPorIdAsync(1)).ReturnsAsync(reserva);
            _repoMock.Setup(r => r.GuardarAsync()).Returns(Task.CompletedTask);

            var result = await _service.CancelarReserva(dto);

            result.Should().BeTrue();
            reserva.EstadoReservaId.Should().Be(2);
            _repoMock.Verify(r => r.GuardarAsync(), Times.Once);
        }

        [Fact]
        public async Task ListarComplejos_ShouldReturnList()
        {
            var list = new List<ComplejoDTO>();
            _repoMock.Setup(r => r.ObtenerComplejosAsync()).ReturnsAsync(list);

            var result = await _service.ListarComplejos();

            result.Should().BeSameAs(list);
        }

        [Fact]
        public async Task ListarCanchasPorComplejo_ShouldReturnList()
        {
            var list = new List<CanchaDTO>();
            _repoMock.Setup(r => r.ObtenerCanchasPorComplejoAsync(1)).ReturnsAsync(list);

            var result = await _service.ListarCanchasPorComplejo(1);

            result.Should().BeSameAs(list);
        }

        [Fact]
        public async Task ObtenerHorariosDisponiblesCancha_ShouldReturnList()
        {
            var list = new List<HorarioLibreDTO>();
            var fecha = new DateOnly(2023, 10, 10);
            _repoMock.Setup(r => r.ObtenerHorariosDisponiblesCanchaAsync(1, fecha, new TimeOnly(8,0), new TimeOnly(23,0))).ReturnsAsync(list);

            var result = await _service.ObtenerHorariosDisponiblesCancha(1, fecha);

            result.Should().BeSameAs(list);
        }

        [Fact]
        public async Task ObtenerGrillaDisponibilidad_ShouldReturnGrilla()
        {
            var grilla = new GrillaDisponibilidadDTO { ComplejoId = 1, Fecha = new DateOnly(2026, 12, 10) };
            _repoMock.Setup(r => r.ObtenerGrillaDisponibilidadAsync(1, grilla.Fecha, new TimeOnly(8, 0), new TimeOnly(23, 0))).ReturnsAsync(grilla);

            var result = await _service.ObtenerGrillaDisponibilidad(1, grilla.Fecha);

            result.Should().BeSameAs(grilla);
        }

        [Fact]
        public async Task MarcarAusente_ShouldIncrementAusenciasAndBlockAfterThreshold()
        {
            var cliente = new Cliente { ClienteId = 1, CantidadAusencias = 2 };
            var reserva = new Reserva { ReservaId = 10, ClienteId = 1, EstadoReservaId = 1 };
            _repoMock.Setup(r => r.ObtenerReservaPorIdAsync(10)).ReturnsAsync(reserva);
            _repoMock.Setup(r => r.ObtenerEstadoReservaIdPorNombreAsync("Ausente")).ReturnsAsync(3);
            _repoMock.Setup(r => r.ObtenerClientePorIdAsync(1)).ReturnsAsync(cliente);

            await _service.MarcarAusente(10);

            reserva.EstadoReservaId.Should().Be(3);
            cliente.CantidadAusencias.Should().Be(3);
            cliente.BloqueadoHasta.Should().NotBeNull();
            _repoMock.Verify(r => r.GuardarAsync(), Times.Once);
        }

        [Fact]
        public async Task CrearReserva_ShouldThrow_WhenClienteIsBlocked()
        {
            var cliente = new Cliente { ClienteId = 1, BloqueadoHasta = DateTime.UtcNow.AddDays(3) };
            _repoMock.Setup(r => r.ObtenerClientePorIdAsync(1)).ReturnsAsync(cliente);

            var dto = new CrearReservaDTO
            {
                ClienteId = 1,
                CanchaIds = new List<int> { 1 },
                Fecha = new DateOnly(2026, 12, 15),
                HoraInicio = new TimeOnly(18, 0),
                HoraFin = new TimeOnly(19, 0)
            };

            await Assert.ThrowsAsync<InvalidOperationException>(() => _service.CrearReserva(dto));
        }

        [Fact]
        public async Task MarcarAusente_ShouldThrow_WhenReservaNotFound()
        {
            _repoMock.Setup(r => r.ObtenerReservaPorIdAsync(999)).ReturnsAsync((Reserva?)null);

            await Assert.ThrowsAsync<RecursoNoEncontradoException>(() => _service.MarcarAusente(999));
        }

        [Fact]
        public async Task MarcarAusente_ShouldThrow_WhenEstadoNotFound()
        {
            _repoMock.Setup(r => r.ObtenerReservaPorIdAsync(10)).ReturnsAsync(new Reserva { ReservaId = 10 });
            _repoMock.Setup(r => r.ObtenerEstadoReservaIdPorNombreAsync("Ausente")).ReturnsAsync((int?)null);

            await Assert.ThrowsAsync<InvalidOperationException>(() => _service.MarcarAusente(10));
        }

        [Fact]
        public async Task SuscribirListaEspera_ShouldPersistEntry()
        {
            var dto = new SuscribirListaEsperaDTO
            {
                ClienteId = 1,
                CanchaId = 2,
                Fecha = new DateOnly(2026, 12, 15),
                HoraInicio = new TimeOnly(18, 0),
                HoraFin = new TimeOnly(19, 0)
            };
            _repoMock.Setup(r => r.AgregarListaEsperaAsync(It.IsAny<ListaEspera>()))
                .ReturnsAsync((ListaEspera l) => l);

            var result = await _service.SuscribirListaEspera(dto);

            result.ClienteId.Should().Be(1);
            result.CanchaId.Should().Be(2);
            result.Notificado.Should().BeFalse();
        }

        [Fact]
        public async Task CancelarReserva_ShouldNotifyMatchingListaEspera()
        {
            var fecha = DateOnly.FromDateTime(DateTime.Now.AddDays(3));
            var reserva = new Reserva
            {
                ReservaId = 5,
                ClienteId = 1,
                EstadoReservaId = 1,
                Fecha = fecha,
                HoraInicio = new TimeOnly(18, 0),
                HoraFin = new TimeOnly(19, 0),
                DetalleReservas = new List<DetalleReserva> { new() { CanchaId = 2 } }
            };
            var espera = new ListaEspera { ListaEsperaId = 1, ClienteId = 9, CanchaId = 2, Fecha = fecha, Notificado = false };

            _repoMock.Setup(r => r.ObtenerReservaPorIdAsync(5)).ReturnsAsync(reserva);
            _repoMock.Setup(r => r.ObtenerListaEsperaCoincidenteAsync(It.IsAny<IEnumerable<int>>(), fecha, reserva.HoraInicio, reserva.HoraFin))
                .ReturnsAsync(new List<ListaEspera> { espera });

            var ok = await _service.CancelarReserva(new CancelarReservaDTO { ReservaId = 5, ClienteId = 1 });

            ok.Should().BeTrue();
            espera.Notificado.Should().BeTrue();
            _repoMock.Verify(r => r.GuardarAsync(), Times.Once);
        }

        [Fact]
        public async Task ObtenerListaEsperaPorCliente_ShouldReturnList()
        {
            var list = new List<ListaEspera> { new() { ListaEsperaId = 1, ClienteId = 5 } };
            _repoMock.Setup(r => r.ObtenerListaEsperaPorClienteAsync(5)).ReturnsAsync(list);

            var result = await _service.ObtenerListaEsperaPorCliente(5);

            result.Should().BeSameAs(list);
        }


        [Fact]
        public async Task ConfirmarPagoReserva_ShouldConfirmAndClearExpiration()
        {
            var reserva = new Reserva { ReservaId = 10, EstadoReservaId = 4, ExpiraEn = DateTime.UtcNow.AddMinutes(10) };
            _repoMock.Setup(r => r.ObtenerReservaPorIdAsync(10)).ReturnsAsync(reserva);

            await _service.ConfirmarPagoReserva(10, new ConfirmarPagoDTO { Monto = 500, Metodo = "MercadoPago" });

            reserva.EstadoReservaId.Should().Be(1);
            reserva.ExpiraEn.Should().BeNull();
            _repoMock.Verify(r => r.GuardarAsync(), Times.Once);
        }

        [Fact]
        public async Task ConfirmarPagoReserva_ShouldThrow_WhenExpired()
        {
            var reserva = new Reserva { ReservaId = 11, EstadoReservaId = 4, ExpiraEn = DateTime.UtcNow.AddMinutes(-5) };
            _repoMock.Setup(r => r.ObtenerReservaPorIdAsync(11)).ReturnsAsync(reserva);

            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                _service.ConfirmarPagoReserva(11, new ConfirmarPagoDTO { Monto = 500, Metodo = "Efectivo" }));
        }

        [Fact]
        public async Task ConfirmarPagoReserva_ShouldThrow_WhenReservaNotFound()
        {
            _repoMock.Setup(r => r.ObtenerReservaPorIdAsync(999)).ReturnsAsync((Reserva?)null);

            await Assert.ThrowsAsync<RecursoNoEncontradoException>(() =>
                _service.ConfirmarPagoReserva(999, new ConfirmarPagoDTO { Monto = 500, Metodo = "Efectivo" }));
        }

        [Fact]
        public async Task ConfirmarPagoReserva_ShouldThrow_WhenNotPendientePago()
        {
            var reserva = new Reserva { ReservaId = 12, EstadoReservaId = 1 };
            _repoMock.Setup(r => r.ObtenerReservaPorIdAsync(12)).ReturnsAsync(reserva);

            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                _service.ConfirmarPagoReserva(12, new ConfirmarPagoDTO { Monto = 500, Metodo = "Efectivo" }));
        }


        [Fact]
        public async Task CrearReservaRecurrente_ShouldCreateSeriesAndInstances()
        {
            var dto = new CrearReservaRecurrenteDTO
            {
                ClienteId = 1,
                CanchaId = 2,
                DiaSemana = (int)DayOfWeek.Monday,
                HoraInicio = new TimeOnly(19, 0),
                HoraFin = new TimeOnly(20, 0),
                FechaInicio = new DateOnly(2026, 12, 14), // Monday
                FechaFin = new DateOnly(2026, 12, 21)     // Next Monday
            };
            _repoMock.Setup(r => r.ObtenerFechasConReservaSuperpuestaAsync(2, dto.FechaInicio, dto.FechaFin, dto.HoraInicio, dto.HoraFin)).ReturnsAsync(new List<DateOnly>());
            _repoMock.Setup(r => r.ObtenerTarifaVigenteEnMemoria(It.IsAny<List<Tarifa>>(), 2, It.IsAny<DateOnly>(), dto.HoraInicio)).Returns(new Tarifa { TarifaId = 1, CanchaId = 2, Precio = 1000m });
            _repoMock.Setup(r => r.AgregarReservaRecurrenteAsync(It.IsAny<ReservaRecurrente>())).ReturnsAsync((ReservaRecurrente s) => s);

            var serie = await _service.CrearReservaRecurrente(dto);

            serie.Activa.Should().BeTrue();
            _repoMock.Verify(r => r.AgregarReserva(It.IsAny<Reserva>()), Times.Exactly(2));
            _repoMock.Verify(r => r.GuardarAsync(), Times.Once);
        }

        [Fact]
        public async Task CrearReservaRecurrente_ShouldThrow_WhenFechaFinBeforeFechaInicio()
        {
            var dto = new CrearReservaRecurrenteDTO { FechaInicio = new DateOnly(2026, 12, 21), FechaFin = new DateOnly(2026, 12, 14) };
            await Assert.ThrowsAsync<InvalidOperationException>(() => _service.CrearReservaRecurrente(dto));
        }

        [Fact]
        public async Task CrearReservaRecurrente_ShouldThrow_WhenOverlap()
        {
            var dto = new CrearReservaRecurrenteDTO
            {
                CanchaId = 2,
                DiaSemana = (int)DayOfWeek.Monday,
                HoraInicio = new TimeOnly(19, 0),
                HoraFin = new TimeOnly(20, 0),
                FechaInicio = new DateOnly(2026, 12, 14),
                FechaFin = new DateOnly(2026, 12, 14)
            };
            _repoMock.Setup(r => r.ObtenerFechasConReservaSuperpuestaAsync(2, dto.FechaInicio, dto.FechaFin, dto.HoraInicio, dto.HoraFin)).ReturnsAsync(new List<DateOnly> { dto.FechaInicio });

            await Assert.ThrowsAsync<ReservaSuperpuestaException>(() => _service.CrearReservaRecurrente(dto));
        }

        [Fact]
        public async Task CrearReservaRecurrente_ShouldCreateDetalleReservaWithCourtAndPrice()
        {
            var dto = new CrearReservaRecurrenteDTO
            {
                ClienteId = 1,
                CanchaId = 2,
                DiaSemana = (int)DayOfWeek.Monday,
                HoraInicio = new TimeOnly(19, 0),
                HoraFin = new TimeOnly(20, 0),
                FechaInicio = new DateOnly(2026, 12, 14),
                FechaFin = new DateOnly(2026, 12, 14)
            };
            var tarifa = new Tarifa { TarifaId = 5, CanchaId = 2, Precio = 1500m };
            _repoMock.Setup(r => r.ObtenerFechasConReservaSuperpuestaAsync(2, dto.FechaInicio, dto.FechaFin, dto.HoraInicio, dto.HoraFin)).ReturnsAsync(new List<DateOnly>());
            _repoMock.Setup(r => r.ObtenerHorariosOcupadosAsync(It.IsAny<List<int>>(), dto.FechaInicio)).ReturnsAsync(new List<HorarioOcupadoDTO>());
            _repoMock.Setup(r => r.ObtenerTarifasPorFechaAsync(It.IsAny<List<int>>(), dto.FechaInicio)).ReturnsAsync(new List<Tarifa> { tarifa });
            _repoMock.Setup(r => r.ObtenerTarifaVigenteEnMemoria(It.IsAny<List<Tarifa>>(), 2, dto.FechaInicio, dto.HoraInicio)).Returns(tarifa);
            _repoMock.Setup(r => r.AgregarReservaRecurrenteAsync(It.IsAny<ReservaRecurrente>())).ReturnsAsync((ReservaRecurrente s) => s);

            Reserva? captured = null;
            _repoMock.Setup(r => r.AgregarReserva(It.IsAny<Reserva>())).Callback<Reserva>(r => captured = r);

            await _service.CrearReservaRecurrente(dto);

            captured.Should().NotBeNull();
            captured!.DetalleReservas.Should().ContainSingle();
            var detalle = captured.DetalleReservas.First();
            detalle.CanchaId.Should().Be(2);
            detalle.TarifaHoraId.Should().Be(5);
            detalle.CantidadHoras.Should().Be(1);
            detalle.Subtotal.Should().Be(1500m);
            captured.Total.Should().Be(1500m);
        }

        [Fact]
        public async Task CrearReservaRecurrente_ShouldThrow_WhenClienteBloqueado()
        {
            var dto = new CrearReservaRecurrenteDTO
            {
                ClienteId = 1,
                CanchaId = 2,
                DiaSemana = (int)DayOfWeek.Monday,
                HoraInicio = new TimeOnly(19, 0),
                HoraFin = new TimeOnly(20, 0),
                FechaInicio = new DateOnly(2026, 12, 14),
                FechaFin = new DateOnly(2026, 12, 14)
            };
            _repoMock.Setup(r => r.ObtenerClientePorIdAsync(1)).ReturnsAsync(new Cliente { ClienteId = 1, BloqueadoHasta = DateTime.UtcNow.AddDays(3) });

            await Assert.ThrowsAsync<InvalidOperationException>(() => _service.CrearReservaRecurrente(dto));
        }

        [Fact]
        public async Task CrearReservaRecurrente_ShouldThrow_WhenCanchaBloqueada()
        {
            var dto = new CrearReservaRecurrenteDTO
            {
                ClienteId = 1,
                CanchaId = 2,
                DiaSemana = (int)DayOfWeek.Monday,
                HoraInicio = new TimeOnly(19, 0),
                HoraFin = new TimeOnly(20, 0),
                FechaInicio = new DateOnly(2026, 12, 14),
                FechaFin = new DateOnly(2026, 12, 14)
            };
            _repoMock.Setup(r => r.ObtenerFechasConReservaSuperpuestaAsync(2, dto.FechaInicio, dto.FechaFin, dto.HoraInicio, dto.HoraFin)).ReturnsAsync(new List<DateOnly>());
            _repoMock.Setup(r => r.ObtenerHorariosOcupadosAsync(It.IsAny<List<int>>(), dto.FechaInicio))
                .ReturnsAsync(new List<HorarioOcupadoDTO> { new HorarioOcupadoDTO { CanchaId = 2, HoraInicio = new TimeOnly(18, 0), HoraFin = new TimeOnly(21, 0) } });

            await Assert.ThrowsAsync<ReservaSuperpuestaException>(() => _service.CrearReservaRecurrente(dto));
        }

        [Fact]
        public async Task CrearReservaRecurrente_ShouldThrow_WhenDateRangeExceedsCap()
        {
            var dto = new CrearReservaRecurrenteDTO
            {
                ClienteId = 1,
                CanchaId = 2,
                DiaSemana = (int)DayOfWeek.Monday,
                HoraInicio = new TimeOnly(19, 0),
                HoraFin = new TimeOnly(20, 0),
                FechaInicio = new DateOnly(2026, 1, 1),
                FechaFin = new DateOnly(2027, 6, 1)
            };

            await Assert.ThrowsAsync<InvalidOperationException>(() => _service.CrearReservaRecurrente(dto));
        }

        [Fact]
        public async Task CrearReservaRecurrente_ShouldThrow_WhenHoraFinBeforeHoraInicio()
        {
            var dto = new CrearReservaRecurrenteDTO
            {
                ClienteId = 1,
                CanchaId = 2,
                DiaSemana = (int)DayOfWeek.Monday,
                HoraInicio = new TimeOnly(20, 0),
                HoraFin = new TimeOnly(19, 0),
                FechaInicio = new DateOnly(2026, 12, 14),
                FechaFin = new DateOnly(2026, 12, 14)
            };

            await Assert.ThrowsAsync<InvalidOperationException>(() => _service.CrearReservaRecurrente(dto));
        }

        [Fact]
        public async Task CrearReservaRecurrente_ShouldThrow_WhenDurationNotWholeHours()
        {
            var dto = new CrearReservaRecurrenteDTO
            {
                ClienteId = 1,
                CanchaId = 2,
                DiaSemana = (int)DayOfWeek.Monday,
                HoraInicio = new TimeOnly(19, 0),
                HoraFin = new TimeOnly(19, 30),
                FechaInicio = new DateOnly(2026, 12, 14),
                FechaFin = new DateOnly(2026, 12, 14)
            };

            await Assert.ThrowsAsync<InvalidOperationException>(() => _service.CrearReservaRecurrente(dto));
        }

        [Fact]
        public async Task CrearReservaRecurrente_ShouldSucceed_WhenClienteBloqueadoExpired()
        {
            var dto = new CrearReservaRecurrenteDTO
            {
                ClienteId = 1,
                CanchaId = 2,
                DiaSemana = (int)DayOfWeek.Monday,
                HoraInicio = new TimeOnly(19, 0),
                HoraFin = new TimeOnly(20, 0),
                FechaInicio = new DateOnly(2026, 12, 14),
                FechaFin = new DateOnly(2026, 12, 14)
            };
            _repoMock.Setup(r => r.ObtenerClientePorIdAsync(1)).ReturnsAsync(new Cliente { ClienteId = 1, BloqueadoHasta = DateTime.UtcNow.AddDays(-1) });
            _repoMock.Setup(r => r.ObtenerFechasConReservaSuperpuestaAsync(2, dto.FechaInicio, dto.FechaFin, dto.HoraInicio, dto.HoraFin)).ReturnsAsync(new List<DateOnly>());
            _repoMock.Setup(r => r.ObtenerTarifaVigenteEnMemoria(It.IsAny<List<Tarifa>>(), 2, dto.FechaInicio, dto.HoraInicio)).Returns(new Tarifa { TarifaId = 1, CanchaId = 2, Precio = 1000m });
            _repoMock.Setup(r => r.AgregarReservaRecurrenteAsync(It.IsAny<ReservaRecurrente>())).ReturnsAsync((ReservaRecurrente s) => s);

            var serie = await _service.CrearReservaRecurrente(dto);

            serie.Activa.Should().BeTrue();
        }

        [Fact]
        public async Task CrearReservaRecurrente_ShouldThrow_WhenDurationOverOneHourNotWhole()
        {
            var dto = new CrearReservaRecurrenteDTO
            {
                ClienteId = 1,
                CanchaId = 2,
                DiaSemana = (int)DayOfWeek.Monday,
                HoraInicio = new TimeOnly(19, 0),
                HoraFin = new TimeOnly(20, 30),
                FechaInicio = new DateOnly(2026, 12, 14),
                FechaFin = new DateOnly(2026, 12, 14)
            };

            await Assert.ThrowsAsync<InvalidOperationException>(() => _service.CrearReservaRecurrente(dto));
        }

        [Fact]
        public async Task CrearReservaRecurrente_ShouldSucceed_WhenOcupadosDoNotOverlap()
        {
            var dto = new CrearReservaRecurrenteDTO
            {
                ClienteId = 1,
                CanchaId = 2,
                DiaSemana = (int)DayOfWeek.Monday,
                HoraInicio = new TimeOnly(19, 0),
                HoraFin = new TimeOnly(20, 0),
                FechaInicio = new DateOnly(2026, 12, 14),
                FechaFin = new DateOnly(2026, 12, 14)
            };
            _repoMock.Setup(r => r.ObtenerFechasConReservaSuperpuestaAsync(2, dto.FechaInicio, dto.FechaFin, dto.HoraInicio, dto.HoraFin)).ReturnsAsync(new List<DateOnly>());
            _repoMock.Setup(r => r.ObtenerHorariosOcupadosAsync(It.IsAny<List<int>>(), dto.FechaInicio))
                .ReturnsAsync(new List<HorarioOcupadoDTO>
                {
                    new HorarioOcupadoDTO { CanchaId = 99, HoraInicio = new TimeOnly(19, 0), HoraFin = new TimeOnly(20, 0) },
                    new HorarioOcupadoDTO { CanchaId = 2, HoraInicio = new TimeOnly(17, 0), HoraFin = new TimeOnly(18, 0) },
                    new HorarioOcupadoDTO { CanchaId = 2, HoraInicio = new TimeOnly(20, 0), HoraFin = new TimeOnly(21, 0) }
                });
            _repoMock.Setup(r => r.ObtenerTarifaVigenteEnMemoria(It.IsAny<List<Tarifa>>(), 2, dto.FechaInicio, dto.HoraInicio)).Returns(new Tarifa { TarifaId = 1, CanchaId = 2, Precio = 1000m });
            _repoMock.Setup(r => r.AgregarReservaRecurrenteAsync(It.IsAny<ReservaRecurrente>())).ReturnsAsync((ReservaRecurrente s) => s);

            var serie = await _service.CrearReservaRecurrente(dto);

            serie.Activa.Should().BeTrue();
        }

        [Fact]
        public async Task CrearReservaRecurrente_ShouldThrow_WhenNoTarifaVigente()
        {
            var dto = new CrearReservaRecurrenteDTO
            {
                ClienteId = 1,
                CanchaId = 2,
                DiaSemana = (int)DayOfWeek.Monday,
                HoraInicio = new TimeOnly(19, 0),
                HoraFin = new TimeOnly(20, 0),
                FechaInicio = new DateOnly(2026, 12, 14),
                FechaFin = new DateOnly(2026, 12, 14)
            };
            _repoMock.Setup(r => r.ObtenerFechasConReservaSuperpuestaAsync(2, dto.FechaInicio, dto.FechaFin, dto.HoraInicio, dto.HoraFin)).ReturnsAsync(new List<DateOnly>());
            _repoMock.Setup(r => r.ObtenerTarifasPorFechaAsync(It.IsAny<List<int>>(), dto.FechaInicio)).ReturnsAsync(new List<Tarifa>());
            _repoMock.Setup(r => r.ObtenerTarifaVigenteEnMemoria(It.IsAny<List<Tarifa>>(), 2, dto.FechaInicio, dto.HoraInicio)).Returns((Tarifa)null!);

            await Assert.ThrowsAsync<InvalidOperationException>(() => _service.CrearReservaRecurrente(dto));
            _repoMock.Verify(r => r.AgregarReservaRecurrenteAsync(It.IsAny<ReservaRecurrente>()), Times.Never);
        }

        [Fact]
        public async Task CancelarReservaRecurrente_ShouldDeactivateAndCancelFuture()
        {
            var serie = new ReservaRecurrente { ReservaRecurrenteId = 1, Activa = true };
            var futura = new Reserva { ReservaId = 10, Fecha = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(5)), EstadoReservaId = 1 };
            _repoMock.Setup(r => r.ObtenerReservaRecurrentePorIdAsync(1)).ReturnsAsync(serie);
            _repoMock.Setup(r => r.ObtenerReservasPorSerieAsync(1)).ReturnsAsync(new List<Reserva> { futura });

            await _service.CancelarReservaRecurrente(1);

            serie.Activa.Should().BeFalse();
            futura.EstadoReservaId.Should().Be(2);
            _repoMock.Verify(r => r.GuardarAsync(), Times.Once);
        }

        [Fact]
        public async Task CancelarReservaRecurrente_ShouldLeavePastAndNonConfirmedReservationsUntouched()
        {
            var serie = new ReservaRecurrente { ReservaRecurrenteId = 2, Activa = true };
            var pasada = new Reserva { ReservaId = 11, Fecha = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-5)), EstadoReservaId = 1 };
            var futuraYaCancelada = new Reserva { ReservaId = 12, Fecha = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(5)), EstadoReservaId = 2 };
            _repoMock.Setup(r => r.ObtenerReservaRecurrentePorIdAsync(2)).ReturnsAsync(serie);
            _repoMock.Setup(r => r.ObtenerReservasPorSerieAsync(2)).ReturnsAsync(new List<Reserva> { pasada, futuraYaCancelada });

            await _service.CancelarReservaRecurrente(2);

            serie.Activa.Should().BeFalse();
            pasada.EstadoReservaId.Should().Be(1);
            futuraYaCancelada.EstadoReservaId.Should().Be(2);
        }

        [Fact]
        public async Task CancelarReservaRecurrente_ShouldThrow_WhenSerieNotFound()
        {
            _repoMock.Setup(r => r.ObtenerReservaRecurrentePorIdAsync(99)).ReturnsAsync((ReservaRecurrente?)null);

            await Assert.ThrowsAsync<RecursoNoEncontradoException>(() => _service.CancelarReservaRecurrente(99));
        }


        [Fact]
        public async Task ObtenerSaldoPendiente_ShouldSubtractPaidParticipants()
        {
            _repoMock.Setup(r => r.ObtenerReservaPorIdAsync(10)).ReturnsAsync(new Reserva { ReservaId = 10, Total = 1000 });
            _repoMock.Setup(r => r.ObtenerParticipantesPorReservaAsync(10)).ReturnsAsync(new List<ParticipanteReserva>
            {
                new() { MontoAsignado = 250, Pagado = true },
                new() { MontoAsignado = 250, Pagado = false }
            });

            var saldo = await _service.ObtenerSaldoPendiente(10);

            saldo.Should().Be(750);
        }

        [Fact]
        public async Task UnirseAReservaPublica_ShouldDecrementCuposAndAddParticipante()
        {
            var reserva = new Reserva { ReservaId = 20, EsPublica = true, CuposDisponibles = 2 };
            _repoMock.Setup(r => r.ObtenerReservaPorIdAsync(20)).ReturnsAsync(reserva);
            _repoMock.Setup(r => r.AgregarParticipanteAsync(It.IsAny<ParticipanteReserva>()))
                .ReturnsAsync((ParticipanteReserva p) => p);

            var participante = await _service.UnirseAReservaPublica(20, 5);

            reserva.CuposDisponibles.Should().Be(1);
            participante.ClienteId.Should().Be(5);
            _repoMock.Verify(r => r.GuardarAsync(), Times.Once);
        }

        [Fact]
        public async Task AgregarParticipante_ShouldPersist()
        {
            _repoMock.Setup(r => r.ObtenerReservaPorIdAsync(10)).ReturnsAsync(new Reserva { ReservaId = 10 });
            _repoMock.Setup(r => r.AgregarParticipanteAsync(It.IsAny<ParticipanteReserva>()))
                .ReturnsAsync((ParticipanteReserva p) => p);

            var result = await _service.AgregarParticipante(10, new AgregarParticipanteDTO { NombreInvitado = "Juan", MontoAsignado = 300 });

            result.NombreInvitado.Should().Be("Juan");
            result.MontoAsignado.Should().Be(300);
        }

        [Fact]
        public async Task ObtenerReservasPublicas_ShouldReturnList()
        {
            var list = new List<Reserva> { new() { ReservaId = 1, EsPublica = true } };
            _repoMock.Setup(r => r.ObtenerReservasPublicasAsync()).ReturnsAsync(list);

            var result = await _service.ObtenerReservasPublicas();

            result.Should().BeSameAs(list);
        }

        [Fact]
        public async Task UnirseAReservaPublica_ShouldThrow_WhenNotPublicOrNoCupos()
        {
            _repoMock.Setup(r => r.ObtenerReservaPorIdAsync(20)).ReturnsAsync(new Reserva { ReservaId = 20, EsPublica = false, CuposDisponibles = 0 });

            await Assert.ThrowsAsync<InvalidOperationException>(() => _service.UnirseAReservaPublica(20, 5));
        }

        [Fact]
        public async Task AgregarParticipante_ShouldThrow_WhenReservaNotFound()
        {
            _repoMock.Setup(r => r.ObtenerReservaPorIdAsync(404)).ReturnsAsync((Reserva?)null);

            await Assert.ThrowsAsync<RecursoNoEncontradoException>(
                () => _service.AgregarParticipante(404, new AgregarParticipanteDTO { NombreInvitado = "Juan", MontoAsignado = 100 }));
        }

        [Fact]
        public async Task ObtenerSaldoPendiente_ShouldThrow_WhenReservaNotFound()
        {
            _repoMock.Setup(r => r.ObtenerReservaPorIdAsync(404)).ReturnsAsync((Reserva?)null);

            await Assert.ThrowsAsync<RecursoNoEncontradoException>(() => _service.ObtenerSaldoPendiente(404));
        }

        [Fact]
        public async Task UnirseAReservaPublica_ShouldThrow_WhenReservaNotFound()
        {
            _repoMock.Setup(r => r.ObtenerReservaPorIdAsync(404)).ReturnsAsync((Reserva?)null);

            await Assert.ThrowsAsync<RecursoNoEncontradoException>(() => _service.UnirseAReservaPublica(404, 5));
        }

        [Fact]
        public async Task CrearReserva_ShouldThrow_WhenHoraFinIsBeforeHoraInicio()
        {
            var dto = new CrearReservaDTO
            {
                ClienteId = 1,
                CanchaIds = new List<int> { 1 },
                Fecha = new DateOnly(2027, 2, 1),
                HoraInicio = new TimeOnly(18, 0),
                HoraFin = new TimeOnly(16, 0),
                Ambito = "Online"
            };

            await Assert.ThrowsAsync<Exception>(() => _service.CrearReserva(dto));
        }

        [Fact]
        public async Task UnirseAReservaPublica_ShouldThrow_WhenClienteAlreadyJoined()
        {
            var reserva = new Reserva { ReservaId = 21, EsPublica = true, CuposDisponibles = 3 };
            _repoMock.Setup(r => r.ObtenerReservaPorIdAsync(21)).ReturnsAsync(reserva);
            _repoMock.Setup(r => r.ObtenerParticipantesPorReservaAsync(21))
                .ReturnsAsync(new List<ParticipanteReserva> { new() { ReservaId = 21, ClienteId = 5 } });

            await Assert.ThrowsAsync<InvalidOperationException>(() => _service.UnirseAReservaPublica(21, 5));
        }

        [Fact]
        public async Task MarcarAusente_ShouldThrow_WhenAlreadyMarkedAusente()
        {
            var reserva = new Reserva { ReservaId = 30, ClienteId = 7, EstadoReservaId = 4 };
            _repoMock.Setup(r => r.ObtenerReservaPorIdAsync(30)).ReturnsAsync(reserva);
            _repoMock.Setup(r => r.ObtenerEstadoReservaIdPorNombreAsync("Ausente")).ReturnsAsync(4);

            await Assert.ThrowsAsync<InvalidOperationException>(() => _service.MarcarAusente(30));
        }
    }
}
