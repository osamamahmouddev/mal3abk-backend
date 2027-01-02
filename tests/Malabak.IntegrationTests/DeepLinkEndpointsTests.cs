using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace Malabak.IntegrationTests;

public sealed class DeepLinkEndpointsTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public DeepLinkEndpointsTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task AndroidAssetLinks_IsPubliclyReachableAndNamesTheAppAsync()
    {
        var client = _factory.CreateClient();

        var response = await client.GetAsync("/.well-known/assetlinks.json");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("com.malabak.app");
    }

    [Fact]
    public async Task AppleSiteAssociation_IsPubliclyReachableAndNamesTheAppAsync()
    {
        var client = _factory.CreateClient();

        var response = await client.GetAsync("/.well-known/apple-app-site-association");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("com.malabak.app");
        body.Should().Contain("/join/*");
        body.Should().Contain("/squad-promo/*");
    }

    [Fact]
    public async Task StagingHost_DoesNotAssociateProductionAppLinksAsync()
    {
        var client = _factory.CreateClient();
        using var assetLinksRequest = new HttpRequestMessage(HttpMethod.Get, "/.well-known/assetlinks.json");
        assetLinksRequest.Headers.Host = "mal3abk-staging.runasp.net";
        using var appleAssociationRequest = new HttpRequestMessage(
            HttpMethod.Get,
            "/.well-known/apple-app-site-association");
        appleAssociationRequest.Headers.Host = "mal3abk-staging.runasp.net";

        using var assetLinksResponse = await client.SendAsync(assetLinksRequest);
        using var appleAssociationResponse = await client.SendAsync(appleAssociationRequest);

        assetLinksResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        (await assetLinksResponse.Content.ReadFromJsonAsync<string[]>()).Should().BeEmpty();
        appleAssociationResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        using var appleAssociation = await appleAssociationResponse.Content.ReadFromJsonAsync<JsonDocument>();
        appleAssociation!.RootElement.GetProperty("applinks").GetProperty("details").GetArrayLength().Should().Be(0);
    }

    [Fact]
    public async Task JoinPage_IsPubliclyReachableAndRedirectsToTheAppAsync()
    {
        var client = _factory.CreateClient();

        // Invite codes use the unambiguous alphabet (no 0/O, 1/I).
        var response = await client.GetAsync("/join/ABTL23");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("malabak://app/join/ABTL23");
        body.Should().NotContain("<script", "the page runs no script");
        response.Headers.GetValues("Content-Security-Policy").Single().Should().StartWith("default-src 'none'");
    }

    [Fact]
    public async Task JoinPage_ForSomethingThatIsNotAnInviteCode_IsNotFoundAsync()
    {
        var client = _factory.CreateClient();

        var response = await client.GetAsync("/join/%3Cscript%3E");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task SquadPromoInviteCreation_RequiresPlayerAuthenticationAsync()
    {
        var client = _factory.CreateClient();

        var response = await client.PostAsJsonAsync(
            $"/api/v1/teams/{Guid.NewGuid()}/squad-promo/invite",
            new { });

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task SquadPromoStatus_RequiresPlayerAuthenticationAsync()
    {
        var client = _factory.CreateClient();

        var response = await client.GetAsync($"/api/v1/teams/{Guid.NewGuid()}/squad-promo/status");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }
}
