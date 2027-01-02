using FluentAssertions;
using Malabak.Modules.Teams.Application.SquadPromo;
using Xunit;

namespace Malabak.UnitTests;

public sealed class SquadPromoInviteCodeTests
{
    [Fact]
    public void Generate_ReturnsHighEntropyUrlSafeCode()
    {
        var first = SquadPromoInviteCode.Generate();
        var second = SquadPromoInviteCode.Generate();

        first.Should().MatchRegex("^[A-F0-9]{32}$");
        second.Should().NotBe(first);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("short")]
    [InlineData("not a code with spaces")]
    [InlineData("../sensitive")]
    public void Normalize_RejectsMalformedCodes(string? code)
    {
        var act = () => SquadPromoInviteCode.Normalize(code);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Normalize_CanonicalizesValidCodes()
    {
        var code = SquadPromoInviteCode.Generate();

        SquadPromoInviteCode.Normalize(code.ToLowerInvariant()).Should().Be(code);
    }
}
