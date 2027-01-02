using FluentAssertions;
using Malabak.Modules.Teams.Domain;
using Xunit;

namespace Malabak.UnitTests;

public sealed class CaptaincyOfferTests
{
    private static readonly DateTime _now = new(2026, 12, 13, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Create_StartsPendingAndExpiresAfterFortyEightHours()
    {
        var offer = CaptaincyOffer.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), _now);

        offer.Status.Should().Be(CaptaincyOfferStatus.Pending);
        offer.ExpiresAtUtc.Should().Be(_now.AddHours(48));
        offer.IsPending(_now.AddHours(47)).Should().BeTrue();
        offer.IsPending(_now.AddHours(48)).Should().BeFalse();
    }

    [Fact]
    public void Accept_IsOneWayAndRecordsTheResponseTime()
    {
        var offer = CaptaincyOffer.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), _now);
        var respondedAt = _now.AddHours(2);

        offer.Accept(respondedAt).IsSuccess.Should().BeTrue();

        offer.Status.Should().Be(CaptaincyOfferStatus.Accepted);
        offer.RespondedAtUtc.Should().Be(respondedAt);
        offer.Accept(respondedAt.AddMinutes(1)).IsSuccess.Should().BeFalse();
    }

    [Fact]
    public void ExpiredOffer_CannotBeAcceptedAndIsMarkedExpired()
    {
        var offer = CaptaincyOffer.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), _now);

        offer.ExpireIfNeeded(_now.AddHours(48)).Should().BeTrue();
        offer.Status.Should().Be(CaptaincyOfferStatus.Expired);
        offer.Accept(_now.AddHours(49)).IsSuccess.Should().BeFalse();
    }

    [Theory]
    [InlineData(false, CaptaincyOfferStatus.Declined)]
    [InlineData(true, CaptaincyOfferStatus.Cancelled)]
    public void DeclineOrCancel_ClosesPendingOffer(bool cancel, CaptaincyOfferStatus expected)
    {
        var offer = CaptaincyOffer.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), _now);
        var result = cancel ? offer.Cancel(_now.AddMinutes(1)) : offer.Decline(_now.AddMinutes(1));

        result.IsSuccess.Should().BeTrue();
        offer.Status.Should().Be(expected);
        offer.IsPending(_now.AddMinutes(2)).Should().BeFalse();
    }
}
