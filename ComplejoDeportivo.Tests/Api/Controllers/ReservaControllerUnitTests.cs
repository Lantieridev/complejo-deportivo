using System;
using System.Security.Claims;
using System.Threading.Tasks;
using ComplejoDeportivo.Api.Controllers;
using ComplejoDeportivo.Application.DTOs;
using ComplejoDeportivo.Application.Repositories;
using ComplejoDeportivo.Application.Services;
using ComplejoDeportivo.Domain;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Xunit;

namespace ComplejoDeportivo.Tests.Api.Controllers
{
    // Same rationale as ClienteControllerUnitTests: the ownership-check edge branches (missing
    // email claim, usuario-not-found) can't be produced by a real JWT from the actual login flow,
    // so they're exercised here with a hand-built ClaimsPrincipal instead of an HTTP round trip.
    public class ReservaControllerUnitTests
    {
        private static ReservaController BuildController(Mock<IUsuarioRepository> repoMock, ClaimsPrincipal user, Mock<IReservaService>? serviceMock = null)
        {
            var controller = new ReservaController((serviceMock ?? new Mock<IReservaService>()).Object, repoMock.Object);
            controller.ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = user }
            };
            return controller;
        }

        private static ClaimsPrincipal ClienteUserWithoutEmailClaim()
        {
            var identity = new ClaimsIdentity(new[] { new Claim(ClaimTypes.Role, "Cliente") }, "TestAuth");
            return new ClaimsPrincipal(identity);
        }

        private static ClaimsPrincipal ClienteUserWithEmail(string email)
        {
            var identity = new ClaimsIdentity(new[]
            {
                new Claim(ClaimTypes.Role, "Cliente"),
                new Claim(ClaimTypes.Email, email)
            }, "TestAuth");
            return new ClaimsPrincipal(identity);
        }

        [Fact]
        public async Task GetGrillaDisponibilidad_ReturnsOkWithGrilla()
        {
            var serviceMock = new Mock<IReservaService>();
            var fecha = new DateOnly(2026, 12, 10);
            var expected = new GrillaDisponibilidadDTO
            {
                ComplejoId = 1,
                Fecha = fecha,
                Canchas = new()
            };
            serviceMock.Setup(s => s.ObtenerGrillaDisponibilidad(1, fecha)).ReturnsAsync(expected);

            var controller = BuildController(new Mock<IUsuarioRepository>(), new ClaimsPrincipal(), serviceMock);
            var result = await controller.GetGrillaDisponibilidad(1, fecha);

            var ok = result.Result.Should().BeOfType<OkObjectResult>().Subject;
            ok.Value.Should().BeEquivalentTo(expected);
        }

        [Fact]
        public async Task MarcarAusente_ReturnsOk()
        {
            var serviceMock = new Mock<IReservaService>();
            serviceMock.Setup(s => s.MarcarAusente(10)).Returns(Task.CompletedTask);

            var controller = BuildController(new Mock<IUsuarioRepository>(), new ClaimsPrincipal(), serviceMock);
            var result = await controller.MarcarAusente(10);

            result.Should().BeOfType<OkObjectResult>();
            serviceMock.Verify(s => s.MarcarAusente(10), Times.Once);
        }

        [Fact]
        public async Task SuscribirListaEspera_ReturnsOk()
        {
            var serviceMock = new Mock<IReservaService>();
            var dto = new SuscribirListaEsperaDTO { ClienteId = 1, CanchaId = 2, Fecha = new DateOnly(2026, 12, 15), HoraInicio = new TimeOnly(18, 0), HoraFin = new TimeOnly(19, 0) };
            var created = new ListaEspera { ListaEsperaId = 1, ClienteId = 1, CanchaId = 2 };
            serviceMock.Setup(s => s.SuscribirListaEspera(dto)).ReturnsAsync(created);

            var controller = BuildController(new Mock<IUsuarioRepository>(), new ClaimsPrincipal(), serviceMock);
            var result = await controller.SuscribirListaEspera(dto);

            var ok = result.Result.Should().BeOfType<OkObjectResult>().Subject;
            ok.Value.Should().BeSameAs(created);
        }

        [Fact]
        public async Task SuscribirListaEspera_InvalidModelState_ReturnsBadRequest()
        {
            var controller = BuildController(new Mock<IUsuarioRepository>(), new ClaimsPrincipal());
            controller.ModelState.AddModelError("ClienteId", "Required");

            var result = await controller.SuscribirListaEspera(new SuscribirListaEsperaDTO());

            result.Result.Should().BeOfType<BadRequestObjectResult>();
        }

        [Fact]
        public async Task GetListaEsperaPorCliente_ReturnsOk()
        {
            var serviceMock = new Mock<IReservaService>();
            var items = new System.Collections.Generic.List<ListaEspera> { new() { ListaEsperaId = 1, ClienteId = 1 } };
            serviceMock.Setup(s => s.ObtenerListaEsperaPorCliente(1)).ReturnsAsync(items);

            var controller = BuildController(new Mock<IUsuarioRepository>(), new ClaimsPrincipal(), serviceMock);
            var result = await controller.GetListaEsperaPorCliente(1);

            var ok = result.Result.Should().BeOfType<OkObjectResult>().Subject;
            ok.Value.Should().BeSameAs(items);
        }

        [Fact]
        public async Task GetReservasCliente_ClienteRoleWithoutEmailClaim_ReturnsUnauthorized()
        {
            var repo = new Mock<IUsuarioRepository>();
            var controller = BuildController(repo, ClienteUserWithoutEmailClaim());

            var result = await controller.GetReservasCliente(1);

            result.Result.Should().BeOfType<UnauthorizedObjectResult>();
        }

        [Fact]
        public async Task GetReservasCliente_ClienteRoleWithNoMatchingUsuario_ReturnsForbidden()
        {
            var repo = new Mock<IUsuarioRepository>();
            repo.Setup(r => r.GetByEmailAsync("nadie@test.com")).ReturnsAsync((Usuario?)null);
            var controller = BuildController(repo, ClienteUserWithEmail("nadie@test.com"));

            var result = await controller.GetReservasCliente(1);

            result.Result.Should().BeOfType<ForbidResult>();
        }

        [Fact]
        public async Task CrearReserva_ClienteRoleWithoutEmailClaim_ReturnsUnauthorized()
        {
            var repo = new Mock<IUsuarioRepository>();
            var controller = BuildController(repo, ClienteUserWithoutEmailClaim());

            var result = await controller.CrearReserva(new CrearReservaDTO { ClienteId = 1 });

            result.Result.Should().BeOfType<UnauthorizedObjectResult>();
        }

        [Fact]
        public async Task CrearReserva_ClienteRoleWithNoMatchingUsuario_ReturnsForbidden()
        {
            var repo = new Mock<IUsuarioRepository>();
            repo.Setup(r => r.GetByEmailAsync("nadie@test.com")).ReturnsAsync((Usuario?)null);
            var controller = BuildController(repo, ClienteUserWithEmail("nadie@test.com"));

            var result = await controller.CrearReserva(new CrearReservaDTO { ClienteId = 1 });

            result.Result.Should().BeOfType<ForbidResult>();
        }

        [Fact]
        public async Task CancelarReserva_ClienteRoleWithoutEmailClaim_ReturnsUnauthorized()
        {
            var repo = new Mock<IUsuarioRepository>();
            var controller = BuildController(repo, ClienteUserWithoutEmailClaim());

            var result = await controller.CancelarReserva(new CancelarReservaDTO { ReservaId = 1, ClienteId = 1 });

            result.Should().BeOfType<UnauthorizedObjectResult>();
        }

        [Fact]
        public async Task CancelarReserva_ClienteRoleWithNoMatchingUsuario_ReturnsForbidden()
        {
            var repo = new Mock<IUsuarioRepository>();
            repo.Setup(r => r.GetByEmailAsync("nadie@test.com")).ReturnsAsync((Usuario?)null);
            var controller = BuildController(repo, ClienteUserWithEmail("nadie@test.com"));

            var result = await controller.CancelarReserva(new CancelarReservaDTO { ReservaId = 1, ClienteId = 1 });

            result.Should().BeOfType<ForbidResult>();
        }

        // A real JWT always stamps a Role claim (AuthService.GenerateJwtToken), so
        // `User.FindFirst(ClaimTypes.Role)?.Value` returning null can only be reached this way.
        private static ClaimsPrincipal UserWithNoRoleClaimAtAll() => new(new ClaimsIdentity("TestAuth"));

        [Fact]
        public async Task GetReservasCliente_UserWithNoRoleClaimAtAll_IsTreatedAsValid()
        {
            var repo = new Mock<IUsuarioRepository>();
            var controller = BuildController(repo, UserWithNoRoleClaimAtAll());

            var result = await controller.GetReservasCliente(1);

            result.Result.Should().NotBeOfType<ForbidResult>();
            repo.Verify(r => r.GetByEmailAsync(It.IsAny<string>()), Times.Never);
        }

        [Fact]
        public async Task CrearReserva_UserWithNoRoleClaimAtAll_IsTreatedAsValid()
        {
            var repo = new Mock<IUsuarioRepository>();
            var service = new Mock<IReservaService>();
            service.Setup(s => s.CrearReserva(It.IsAny<CrearReservaDTO>())).ReturnsAsync(new ReservaDTO { ReservaId = 1, ClienteId = 1, Estado = "Confirmada" });
            var controller = BuildController(repo, UserWithNoRoleClaimAtAll(), service);

            var result = await controller.CrearReserva(new CrearReservaDTO { ClienteId = 1 });

            result.Result.Should().NotBeOfType<ForbidResult>();
            repo.Verify(r => r.GetByEmailAsync(It.IsAny<string>()), Times.Never);
        }

        [Fact]
        public async Task CancelarReserva_UserWithNoRoleClaimAtAll_IsTreatedAsValid()
        {
            var repo = new Mock<IUsuarioRepository>();
            var service = new Mock<IReservaService>();
            service.Setup(s => s.CancelarReserva(It.IsAny<CancelarReservaDTO>())).ReturnsAsync(true);
            var controller = BuildController(repo, UserWithNoRoleClaimAtAll(), service);

            var result = await controller.CancelarReserva(new CancelarReservaDTO { ReservaId = 1, ClienteId = 1 });

            result.Should().NotBeOfType<ForbidResult>();
            repo.Verify(r => r.GetByEmailAsync(It.IsAny<string>()), Times.Never);
        }

        [Fact]
        public async Task CrearReserva_ServiceThrows_ReturnsBadRequest()
        {
            var repo = new Mock<IUsuarioRepository>();
            var service = new Mock<IReservaService>();
            service.Setup(s => s.CrearReserva(It.IsAny<CrearReservaDTO>())).ThrowsAsync(new Exception("Horario ocupado"));
            var controller = BuildController(repo, UserWithNoRoleClaimAtAll(), service);

            var result = await controller.CrearReserva(new CrearReservaDTO { ClienteId = 1 });

            result.Result.Should().BeOfType<BadRequestObjectResult>();
        }

        [Fact]
        public async Task ConfirmarPago_ReturnsOk()
        {
            var serviceMock = new Mock<IReservaService>();
            var dto = new ConfirmarPagoDTO { Monto = 500, Metodo = "MercadoPago" };
            serviceMock.Setup(s => s.ConfirmarPagoReserva(10, dto)).Returns(Task.CompletedTask);

            var controller = BuildController(new Mock<IUsuarioRepository>(), new ClaimsPrincipal(), serviceMock);
            var result = await controller.ConfirmarPago(10, dto);

            result.Should().BeOfType<OkObjectResult>();
            serviceMock.Verify(s => s.ConfirmarPagoReserva(10, dto), Times.Once);
        }

        [Fact]
        public async Task ConfirmarPago_InvalidModelState_ReturnsBadRequest()
        {
            var controller = BuildController(new Mock<IUsuarioRepository>(), new ClaimsPrincipal());
            controller.ModelState.AddModelError("Metodo", "Required");

            var result = await controller.ConfirmarPago(10, new ConfirmarPagoDTO());

            result.Should().BeOfType<BadRequestObjectResult>();
        }

        [Fact]
        public async Task CrearReservaRecurrente_ReturnsOk()
        {
            var serviceMock = new Mock<IReservaService>();
            var dto = new CrearReservaRecurrenteDTO { ClienteId = 1, CanchaId = 2, DiaSemana = 1, HoraInicio = new TimeOnly(19, 0), HoraFin = new TimeOnly(20, 0), FechaInicio = new DateOnly(2026, 12, 14), FechaFin = new DateOnly(2026, 12, 21) };
            var serie = new ReservaRecurrente { ReservaRecurrenteId = 1, Activa = true };
            serviceMock.Setup(s => s.CrearReservaRecurrente(dto)).ReturnsAsync(serie);

            var controller = BuildController(new Mock<IUsuarioRepository>(), new ClaimsPrincipal(), serviceMock);
            var result = await controller.CrearReservaRecurrente(dto);

            var ok = result.Result.Should().BeOfType<OkObjectResult>().Subject;
            ok.Value.Should().BeSameAs(serie);
        }

        [Fact]
        public async Task CrearReservaRecurrente_InvalidModelState_ReturnsBadRequest()
        {
            var controller = BuildController(new Mock<IUsuarioRepository>(), new ClaimsPrincipal());
            controller.ModelState.AddModelError("ClienteId", "Required");

            var result = await controller.CrearReservaRecurrente(new CrearReservaRecurrenteDTO());

            result.Result.Should().BeOfType<BadRequestObjectResult>();
        }

        [Fact]
        public async Task CancelarReservaRecurrente_ReturnsOk()
        {
            var serviceMock = new Mock<IReservaService>();
            serviceMock.Setup(s => s.CancelarReservaRecurrente(1)).Returns(Task.CompletedTask);

            var controller = BuildController(new Mock<IUsuarioRepository>(), new ClaimsPrincipal(), serviceMock);
            var result = await controller.CancelarReservaRecurrente(1);

            result.Should().BeOfType<OkObjectResult>();
            serviceMock.Verify(s => s.CancelarReservaRecurrente(1), Times.Once);
        }

        [Fact]
        public async Task AgregarParticipante_ReturnsOk()
        {
            var serviceMock = new Mock<IReservaService>();
            var dto = new AgregarParticipanteDTO { ClienteId = 2, MontoAsignado = 250 };
            var created = new ParticipanteReserva { ParticipanteReservaId = 1, ReservaId = 10, ClienteId = 2 };
            serviceMock.Setup(s => s.AgregarParticipante(10, dto)).ReturnsAsync(created);

            var controller = BuildController(new Mock<IUsuarioRepository>(), new ClaimsPrincipal(), serviceMock);
            var result = await controller.AgregarParticipante(10, dto);

            var ok = result.Result.Should().BeOfType<OkObjectResult>().Subject;
            ok.Value.Should().BeSameAs(created);
        }

        [Fact]
        public async Task AgregarParticipante_InvalidModelState_ReturnsBadRequest()
        {
            var controller = BuildController(new Mock<IUsuarioRepository>(), new ClaimsPrincipal());
            controller.ModelState.AddModelError("MontoAsignado", "Invalid");

            var result = await controller.AgregarParticipante(10, new AgregarParticipanteDTO());

            result.Result.Should().BeOfType<BadRequestObjectResult>();
        }

        [Fact]
        public async Task GetSaldoPendiente_ReturnsOk()
        {
            var serviceMock = new Mock<IReservaService>();
            serviceMock.Setup(s => s.ObtenerSaldoPendiente(10)).ReturnsAsync(750m);

            var controller = BuildController(new Mock<IUsuarioRepository>(), new ClaimsPrincipal(), serviceMock);
            var result = await controller.GetSaldoPendiente(10);

            result.Result.Should().BeOfType<OkObjectResult>();
        }

        [Fact]
        public async Task GetReservasPublicas_ReturnsOk()
        {
            var serviceMock = new Mock<IReservaService>();
            var list = new System.Collections.Generic.List<Reserva> { new() { ReservaId = 1, EsPublica = true } };
            serviceMock.Setup(s => s.ObtenerReservasPublicas()).ReturnsAsync(list);

            var controller = BuildController(new Mock<IUsuarioRepository>(), new ClaimsPrincipal(), serviceMock);
            var result = await controller.GetReservasPublicas();

            var ok = result.Result.Should().BeOfType<OkObjectResult>().Subject;
            ok.Value.Should().BeSameAs(list);
        }

        [Fact]
        public async Task UnirseAReservaPublica_ReturnsOk()
        {
            var serviceMock = new Mock<IReservaService>();
            var created = new ParticipanteReserva { ParticipanteReservaId = 1, ReservaId = 20, ClienteId = 5 };
            serviceMock.Setup(s => s.UnirseAReservaPublica(20, 5)).ReturnsAsync(created);

            var controller = BuildController(new Mock<IUsuarioRepository>(), new ClaimsPrincipal(), serviceMock);
            var result = await controller.UnirseAReservaPublica(20, 5);

            var ok = result.Result.Should().BeOfType<OkObjectResult>().Subject;
            ok.Value.Should().BeSameAs(created);
        }

        [Fact]
        public async Task CancelarReservaRecurrente_ClienteAjeno_ReturnsForbid()
        {
            var repoMock = new Mock<IUsuarioRepository>();
            repoMock.Setup(r => r.GetByEmailAsync("otro@test.com"))
                .ReturnsAsync(new Usuario { UsuarioId = 2, Email = "otro@test.com", ClienteId = 99 });

            var serviceMock = new Mock<IReservaService>();
            serviceMock.Setup(s => s.ObtenerReservaRecurrentePorId(42))
                .ReturnsAsync(new ReservaRecurrente { ReservaRecurrenteId = 42, ClienteId = 10 });
            serviceMock.Setup(s => s.CancelarReservaRecurrente(42)).Returns(Task.CompletedTask);

            var controller = BuildController(repoMock, ClienteUserWithEmail("otro@test.com"), serviceMock);
            var result = await controller.CancelarReservaRecurrente(42);

            result.Should().BeOfType<ForbidResult>();
            serviceMock.Verify(s => s.CancelarReservaRecurrente(It.IsAny<int>()), Times.Never);
        }

        [Fact]
        public async Task CancelarReservaRecurrente_ClienteSinEmail_ReturnsUnauthorized()
        {
            var serviceMock = new Mock<IReservaService>();
            serviceMock.Setup(s => s.ObtenerReservaRecurrentePorId(42))
                .ReturnsAsync(new ReservaRecurrente { ReservaRecurrenteId = 42, ClienteId = 10 });

            var controller = BuildController(new Mock<IUsuarioRepository>(), ClienteUserWithoutEmailClaim(), serviceMock);
            var result = await controller.CancelarReservaRecurrente(42);
            result.Should().BeOfType<UnauthorizedObjectResult>();
        }

        [Fact]
        public async Task CancelarReservaRecurrente_SerieNoEncontrada_ReturnsNotFound()
        {
            var repoMock = new Mock<IUsuarioRepository>();
            repoMock.Setup(r => r.GetByEmailAsync("propio@test.com"))
                .ReturnsAsync(new Usuario { UsuarioId = 1, Email = "propio@test.com", ClienteId = 10 });

            var serviceMock = new Mock<IReservaService>();
            serviceMock.Setup(s => s.ObtenerReservaRecurrentePorId(42)).ReturnsAsync((ReservaRecurrente?)null);

            var controller = BuildController(repoMock, ClienteUserWithEmail("propio@test.com"), serviceMock);
            var result = await controller.CancelarReservaRecurrente(42);

            result.Should().BeOfType<NotFoundObjectResult>();
        }

        [Fact]
        public async Task CancelarReservaRecurrente_ClientePropio_ReturnsOk()
        {
            var repoMock = new Mock<IUsuarioRepository>();
            repoMock.Setup(r => r.GetByEmailAsync("propio@test.com"))
                .ReturnsAsync(new Usuario { UsuarioId = 1, Email = "propio@test.com", ClienteId = 10 });

            var serviceMock = new Mock<IReservaService>();
            serviceMock.Setup(s => s.ObtenerReservaRecurrentePorId(42))
                .ReturnsAsync(new ReservaRecurrente { ReservaRecurrenteId = 42, ClienteId = 10 });
            serviceMock.Setup(s => s.CancelarReservaRecurrente(42)).Returns(Task.CompletedTask);

            var controller = BuildController(repoMock, ClienteUserWithEmail("propio@test.com"), serviceMock);
            var result = await controller.CancelarReservaRecurrente(42);

            result.Should().BeOfType<OkObjectResult>();
            serviceMock.Verify(s => s.CancelarReservaRecurrente(42), Times.Once);
        }

        [Fact]
        public async Task AgregarParticipante_ClienteAjeno_ReturnsForbid()
        {
            var repoMock = new Mock<IUsuarioRepository>();
            repoMock.Setup(r => r.GetByEmailAsync("otro@test.com"))
                .ReturnsAsync(new Usuario { UsuarioId = 2, Email = "otro@test.com", ClienteId = 99 });

            var serviceMock = new Mock<IReservaService>();
            serviceMock.Setup(s => s.ObtenerReservaPorId(42)).ReturnsAsync(new Reserva { ReservaId = 42, ClienteId = 10 });

            var controller = BuildController(repoMock, ClienteUserWithEmail("otro@test.com"), serviceMock);
            var dto = new AgregarParticipanteDTO();
            var result = await controller.AgregarParticipante(42, dto);

            result.Result.Should().BeOfType<ForbidResult>();
        }

        [Fact]
        public async Task GetSaldoPendiente_ClienteAjeno_ReturnsForbid()
        {
            var repoMock = new Mock<IUsuarioRepository>();
            repoMock.Setup(r => r.GetByEmailAsync("otro@test.com"))
                .ReturnsAsync(new Usuario { UsuarioId = 2, Email = "otro@test.com", ClienteId = 99 });

            var serviceMock = new Mock<IReservaService>();
            serviceMock.Setup(s => s.ObtenerReservaPorId(42)).ReturnsAsync(new Reserva { ReservaId = 42, ClienteId = 10 });

            var controller = BuildController(repoMock, ClienteUserWithEmail("otro@test.com"), serviceMock);
            var result = await controller.GetSaldoPendiente(42);

            result.Result.Should().BeOfType<ForbidResult>();
        }

        [Fact]
        public async Task ConfirmarPago_ClienteAjeno_ReturnsForbid()
        {
            var repoMock = new Mock<IUsuarioRepository>();
            repoMock.Setup(r => r.GetByEmailAsync("otro@test.com"))
                .ReturnsAsync(new Usuario { UsuarioId = 2, Email = "otro@test.com", ClienteId = 99 });

            var serviceMock = new Mock<IReservaService>();
            serviceMock.Setup(s => s.ObtenerReservaPorId(42)).ReturnsAsync(new Reserva { ReservaId = 42, ClienteId = 10 });

            var controller = BuildController(repoMock, ClienteUserWithEmail("otro@test.com"), serviceMock);
            var dto = new ConfirmarPagoDTO();
            var result = await controller.ConfirmarPago(42, dto);

            result.Should().BeOfType<ForbidResult>();
        }

        [Fact]
        public async Task CrearReservaRecurrente_ClienteAjeno_ReturnsForbid()
        {
            var repoMock = new Mock<IUsuarioRepository>();
            repoMock.Setup(r => r.GetByEmailAsync("otro@test.com"))
                .ReturnsAsync(new Usuario { UsuarioId = 2, Email = "otro@test.com", ClienteId = 99 });

            var controller = BuildController(repoMock, ClienteUserWithEmail("otro@test.com"));
            var dto = new CrearReservaRecurrenteDTO { ClienteId = 10, CanchaId = 1 };
            var result = await controller.CrearReservaRecurrente(dto);

            result.Result.Should().BeOfType<ForbidResult>();
        }

        [Fact]
        public async Task SuscribirListaEspera_ClienteAjeno_ReturnsForbid()
        {
            var repoMock = new Mock<IUsuarioRepository>();
            repoMock.Setup(r => r.GetByEmailAsync("otro@test.com"))
                .ReturnsAsync(new Usuario { UsuarioId = 2, Email = "otro@test.com", ClienteId = 99 });

            var controller = BuildController(repoMock, ClienteUserWithEmail("otro@test.com"));
            var dto = new SuscribirListaEsperaDTO { ClienteId = 10, CanchaId = 1 };
            var result = await controller.SuscribirListaEspera(dto);

            result.Result.Should().BeOfType<ForbidResult>();
        }

        [Fact]
        public async Task GetListaEsperaPorCliente_ClienteAjeno_ReturnsForbid()
        {
            var repoMock = new Mock<IUsuarioRepository>();
            repoMock.Setup(r => r.GetByEmailAsync("otro@test.com"))
                .ReturnsAsync(new Usuario { UsuarioId = 2, Email = "otro@test.com", ClienteId = 99 });

            var controller = BuildController(repoMock, ClienteUserWithEmail("otro@test.com"));
            var result = await controller.GetListaEsperaPorCliente(10);

            result.Result.Should().BeOfType<ForbidResult>();
        }

        [Fact]
        public async Task UnirseAReservaPublica_ClienteAjeno_ReturnsForbid()
        {
            var repoMock = new Mock<IUsuarioRepository>();
            repoMock.Setup(r => r.GetByEmailAsync("otro@test.com"))
                .ReturnsAsync(new Usuario { UsuarioId = 2, Email = "otro@test.com", ClienteId = 99 });

            var controller = BuildController(repoMock, ClienteUserWithEmail("otro@test.com"));
            var result = await controller.UnirseAReservaPublica(42, 10);

            result.Result.Should().BeOfType<ForbidResult>();
        }

        [Fact]
        public async Task GetSaldoPendiente_ReservaNoEncontrada_ReturnsNotFound()
        {
            var serviceMock = new Mock<IReservaService>();
            serviceMock.Setup(s => s.ObtenerReservaPorId(42)).ReturnsAsync((Reserva?)null);

            var controller = BuildController(new Mock<IUsuarioRepository>(), ClienteUserWithEmail("otro@test.com"), serviceMock);
            var result = await controller.GetSaldoPendiente(42);

            result.Result.Should().BeOfType<NotFoundObjectResult>();
        }

        [Fact]
        public async Task GetSaldoPendiente_UsuarioNoEncontrado_ReturnsForbid()
        {
            var repoMock = new Mock<IUsuarioRepository>();
            repoMock.Setup(r => r.GetByEmailAsync("otro@test.com")).ReturnsAsync((Usuario?)null);

            var serviceMock = new Mock<IReservaService>();
            serviceMock.Setup(s => s.ObtenerReservaPorId(42)).ReturnsAsync(new Reserva { ReservaId = 42, ClienteId = 10 });

            var controller = BuildController(repoMock, ClienteUserWithEmail("otro@test.com"), serviceMock);
            var result = await controller.GetSaldoPendiente(42);

            result.Result.Should().BeOfType<ForbidResult>();
        }

        [Fact]
        public async Task GetSaldoPendiente_ClienteSinEmail_ReturnsUnauthorized()
        {
            var serviceMock = new Mock<IReservaService>();
            serviceMock.Setup(s => s.ObtenerReservaPorId(42)).ReturnsAsync(new Reserva { ReservaId = 42, ClienteId = 10 });

            var controller = BuildController(new Mock<IUsuarioRepository>(), ClienteUserWithoutEmailClaim(), serviceMock);
            var result = await controller.GetSaldoPendiente(42);

            result.Result.Should().BeOfType<UnauthorizedObjectResult>();
        }

        [Fact]
        public async Task GetSaldoPendiente_ClientePropio_ReturnsOk()
        {
            var repoMock = new Mock<IUsuarioRepository>();
            repoMock.Setup(r => r.GetByEmailAsync("propio@test.com"))
                .ReturnsAsync(new Usuario { UsuarioId = 1, Email = "propio@test.com", ClienteId = 10 });

            var serviceMock = new Mock<IReservaService>();
            serviceMock.Setup(s => s.ObtenerReservaPorId(42)).ReturnsAsync(new Reserva { ReservaId = 42, ClienteId = 10 });
            serviceMock.Setup(s => s.ObtenerSaldoPendiente(42)).ReturnsAsync(1500m);

            var controller = BuildController(repoMock, ClienteUserWithEmail("propio@test.com"), serviceMock);
            var result = await controller.GetSaldoPendiente(42);

            result.Result.Should().BeOfType<OkObjectResult>();
        }
    }
}
