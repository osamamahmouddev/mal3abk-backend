using FluentAssertions;
using Malabak.IntegrationTests.Infrastructure;
using Malabak.Modules.Booking.Application;
using Malabak.Modules.Booking.Application.Bookings.CreateBooking;
using Malabak.Modules.Booking.Domain;
using Malabak.Modules.Booking.Infrastructure;
using Malabak.SharedKernel;
using Malabak.SharedKernel.Contracts;
using Malabak.SharedKernel.Time;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Malabak.IntegrationTests;

public sealed class SquadPromoBookingRedemptionIntegrationTests
{
    [Fact]
    public async Task RewardRedemptionIsCommittedWithFirstBookingAndBlocksSecondAsync()
    {
        var options = new DbContextOptionsBuilder<BookingDbContext>()
            .UseNpgsql(IntegrationTestEnvironment.PostgresConnectionString,
                npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory", BookingDbContext.Schema))
            .Options;
        await using (var migrate = new BookingDbContext(options))
        {
            await migrate.Database.MigrateAsync();
        }

        var now = new DateTime(2027, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        var teamId = Guid.NewGuid();
        var venueId = Guid.NewGuid();
        var pitchId = Guid.NewGuid();
        var firstPlayerId = Guid.NewGuid();
        var clock = new FakeClock(now);
        var quote = new PriceQuoteSnapshot(venueId, pitchId, now.AddDays(1), now.AddDays(1).AddHours(1), 60,
            "EGP", 100m, 0m, null, 85m, 25m, "Fixed", [], now,
            NetPitchPrice: 100m, PlatformCommission: 10m, OnlineDepositAmount: 25m, VenuePayAmount: 60m,
            SquadPromoTeamId: teamId, SquadPromoDiscount: 15m);
        var validator = new StubQuoteValidator(quote);
        var rewards = new RedeemableRewardService(teamId);

        var first = await CreateAsync(options, clock, validator, rewards, pitchId, firstPlayerId, now.AddDays(1));
        var second = await CreateAsync(options, clock, validator, rewards, pitchId, Guid.NewGuid(), now.AddDays(2));

        first.IsSuccess.Should().BeTrue();
        first.Value.SquadPromoDiscount.Should().Be(15m);
        first.Value.SquadPromoTeamId.Should().Be(teamId);
        second.IsFailure.Should().BeTrue();
        second.Error.Should().Be(BookingErrors.SquadPromoAlreadyRedeemed);

        await using var verify = new BookingDbContext(options);
        (await verify.Bookings.CountAsync(booking => booking.PlayerId == firstPlayerId &&
            booking.StartUtc >= now.AddDays(1) && booking.StartUtc < now.AddDays(3))).Should().Be(1);
        var redemption = await verify.SquadPromoBookingRedemptions.SingleAsync(item => item.TeamId == teamId);
        redemption.BookingId.Should().Be(first.Value.BookingId);
    }

    private static async Task<Result<CreateBookingResponse>> CreateAsync(
        DbContextOptions<BookingDbContext> options,
        FakeClock clock,
        IBookingQuoteValidator validator,
        ISquadPromoRewardService rewards,
        Guid pitchId,
        Guid playerId,
        DateTime startUtc)
    {
        await using var db = new BookingDbContext(options);
        var handler = new CreateBookingHandler(db, clock, validator, new NoPolicyProvider(), new BookingReferenceGenerator(),
            new NoAvailabilityInvalidator(), new NoExpiryScheduler(), new NoBroadcaster(),
            NullLogger<CreateBookingHandler>.Instance, rewards);
        return await handler.HandleAsync(new CreateBookingCommand(pitchId, playerId, startUtc, startUtc.AddHours(1),
            "signed", 85m, playerId.ToString("D")));
    }

    private sealed class StubQuoteValidator(PriceQuoteSnapshot quote) : IBookingQuoteValidator
    {
        public Task<Result<PriceQuoteSnapshot>> ValidateAsync(string quoteToken, Guid playerId, Guid pitchId,
            DateTime startUtc, DateTime endUtc, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success(quote with { StartUtc = startUtc, EndUtc = endUtc, PitchId = pitchId }));
    }

    private sealed class RedeemableRewardService(Guid rewardedTeamId) : ISquadPromoRewardService
    {
        public Task<Result<SquadPromoRewardStatus>> GetStatusAsync(Guid teamId, Guid playerId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(teamId == rewardedTeamId
                ? Result.Success(new SquadPromoRewardStatus("available", "reward_ready", true, true, true, 5, 5, 4, 4, 15, null, null))
                : Result.Failure<SquadPromoRewardStatus>(Error.NotFound("Test.TeamMissing", "Team was not found.")));
    }

    private sealed class NoPolicyProvider : IBookingPolicyProvider
    {
        public Task<BookingPolicySnapshot?> GetCurrentSnapshotAsync(Guid venueId, CancellationToken cancellationToken = default) =>
            Task.FromResult<BookingPolicySnapshot?>(null);
    }

    private sealed class NoAvailabilityInvalidator : IAvailabilityInvalidator
    {
        public Task InvalidatePitchAsync(Guid pitchId, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task InvalidateVenueAsync(Guid venueId, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class NoExpiryScheduler : IHoldExpiryScheduler
    {
        public void ScheduleHoldExpiry(Guid bookingId, DateTime holdExpiresAtUtc) { }
    }

    private sealed class NoBroadcaster : IBookingRealtimeBroadcaster
    {
        public Task BroadcastSlotStatusChangedAsync(Guid venueId, Guid pitchId, DateTime startUtc, DateTime endUtc,
            string status, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task BroadcastBookingUpdatedAsync(Guid userId, Guid venueId, Guid bookingId, string reference, string status,
            DateTime updatedAtUtc, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}
