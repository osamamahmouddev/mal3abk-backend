using FluentAssertions;
using Malabak.Modules.Teams.Domain;
using Xunit;

namespace Malabak.UnitTests;

public sealed class CaptaincyOfferTests
{
    private static readonly DateTime Now = new(2026, 12, 13, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Create_StartsPendingAndExpiresAfterFortyEightHours()
    {
        var offer = CaptaincyOffer.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Now);

        offer.Status.Should().Be(CaptaincyOfferStatus.Pending);
        offer.ExpiresAtUtc.Should().Be(Now.AddHours(48));
        offer.IsPending(Now.AddHours(47)).Should().BeTrue();
        offer.IsPending(Now.AddHours(48)).Should().BeFalse();
    }

    [Fact]
    public void Accept_IsOneWayAndRecordsTheResponseTime()
    {
        var offer = CaptaincyOffer.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Now);
        var respondedAt = Now.AddHours(2);

        offer.Accept(respondedAt).IsSuccess.Should().BeTrue();

        offer.Status.Should().Be(CaptaincyOfferStatus.Accepted);
        offer.RespondedAtUtc.Should().Be(respondedAt);
        offer.Accept(respondedAt.AddMinutes(1)).IsSuccess.Should().BeFalse();
    }

    [Fact]
    public void ExpiredOffer_CannotBeAcceptedAndIsMarkedExpired()
    {
        var offer = CaptaincyOffer.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Now);

        offer.ExpireIfNeeded(Now.AddHours(48)).Should().BeTrue();
        offer.Status.Should().Be(CaptaincyOfferStatus.Expired);
        offer.Accept(Now.AddHours(49)).IsSuccess.Should().BeFalse();
    }

    [Theory]
    [InlineData(false, CaptaincyOfferStatus.Declined)]
    [InlineData(true, CaptaincyOfferStatus.Cancelled)]
    public void DeclineOrCancel_ClosesPendingOffer(bool cancel, CaptaincyOfferStatus expected)
    {
        var offer = CaptaincyOffer.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Now);
        var result = cancel ? offer.Cancel(Now.AddMinutes(1)) : offer.Decline(Now.AddMinutes(1));

        result.IsSuccess.Should().BeTrue();
        offer.Status.Should().Be(expected);
        offer.IsPending(Now.AddMinutes(2)).Should().BeFalse();
    }
}
