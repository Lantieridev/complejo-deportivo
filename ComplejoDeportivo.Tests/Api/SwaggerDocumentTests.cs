using System.Text.Json;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace ComplejoDeportivo.Tests.Api
{
    public class SwaggerDocumentTests
    {
        [Fact]
        public async Task SwaggerDocument_RequiresTheBearerScheme_OnEveryEndpoint()
        {
            using var factory = new WebApplicationFactory<Program>()
                .WithWebHostBuilder(builder => builder.UseEnvironment("Development"));

            var json = await factory.CreateClient().GetStringAsync("/swagger/v1/swagger.json");

            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            root.GetProperty("components").GetProperty("securitySchemes").GetProperty("Bearer")
                .GetProperty("bearerFormat").GetString().Should().Be("JWT");
            root.GetProperty("security")[0].TryGetProperty("Bearer", out _).Should().BeTrue();
        }
    }
}
