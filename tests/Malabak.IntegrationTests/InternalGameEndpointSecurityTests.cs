using System.Net;
using FluentAssertions;
using Malabak.IntegrationTests.Infrastructure;
using Xunit;

namespace Malabak.IntegrationTests;

public sealed class InternalGameEndpointSecurityTests : IClassFixture<OpenApiContractIntegrationTests.OpenApiFactory>
{
    private readonly OpenApiContractIntegrationTests.OpenApiFactory _factory;
    public InternalGameEndpointSecurityTests(OpenApiContractIntegrationTests.OpenApiFactory factory) => _factory = factory;

    [Theory]
    [InlineData("GET", "/api/v1/teams/00000000-0000-0000-0000-000000000001/internal-games")]
    [InlineData("POST", "/api/v1/teams/00000000-0000-0000-0000-000000000001/internal-games")]
    [InlineData("GET", "/api/v1/internal-games/00000000-0000-0000-0000-000000000001")]
    [InlineData("PATCH", "/api/v1/internal-games/00000000-0000-0000-0000-000000000001")]
    [InlineData("PUT", "/api/v1/internal-games/00000000-0000-0000-0000-000000000001/attendance/me")]
    [InlineData("PUT", "/api/v1/internal-games/00000000-0000-0000-0000-000000000001/squads")]
    [InlineData("POST", "/api/v1/internal-games/00000000-0000-0000-0000-000000000001/finalize")]
    [InlineData("POST", "/api/v1/internal-games/00000000-0000-0000-0000-000000000001/cancel")]
    [InlineData("GET", "/api/v1/admin/moderation/teams/00000000-0000-0000-0000-000000000001/internal-games")]
    [InlineData("GET", "/api/v1/admin/moderation/internal-games/00000000-0000-0000-0000-000000000001")]
    [InlineData("POST", "/api/v1/admin/moderation/internal-games/00000000-0000-0000-0000-000000000001/cancel")]
    public async Task Endpoint_Anonymous_IsUnauthorizedAsync(string method, string path)
    {
        using var client = _factory.CreateClient();
        using var request = new HttpRequestMessage(new HttpMethod(method), path);
        using var response = await client.SendAsync(request);
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }
}
