using System.Text.Json;
using FluentAssertions;
using Malabak.Api.Endpoints;
using Xunit;

namespace Malabak.UnitTests;

public sealed class SquadPromoApiContractTests
{
    [Fact]
    public void AuthRequests_ExposeOptionalCampaignCodeInWebJsonShape()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);

        var firebaseJson = JsonSerializer.Serialize(
            new AuthEndpoints.FirebaseAuthRequest("firebase-id", SquadPromoCode: "0123456789ABCDEF0123456789ABCDEF"), options);
        var otpJson = JsonSerializer.Serialize(
            new AuthEndpoints.VerifyOtpRequest("01012345678", "123456", SquadPromoCode: "0123456789ABCDEF0123456789ABCDEF"), options);

        firebaseJson.Should().Contain("\"squadPromoCode\"");
        otpJson.Should().Contain("\"squadPromoCode\"");
    }
}
