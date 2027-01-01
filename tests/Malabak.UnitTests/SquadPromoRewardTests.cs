using FluentAssertions;
using Malabak.Modules.Teams.Application.SquadPromo;
using Malabak.Modules.Teams.Domain;
using Malabak.Modules.Teams.Domain.Events;
using Malabak.Modules.Teams.Infrastructure;
using Malabak.SharedKernel.Contracts;
using Malabak.SharedKernel.Time;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Malabak.UnitTests;

public sealed class SquadPromoRewardTests
{
    private static readonly DateTime _nowUtc = new(2027, 1, 1, 14, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task RewardIssueIsIdempotentAndAuditsOnlySafeRewardFactsAsync()
    {
        await using var db = NewDb();
        var (teamId, captainId, qualification) = await SeedQualifiedTeamAsync(db, memberCount: 5);
        var auditLog = new RecordingAuditLog();
        var issuer = new SquadPromoRewardIssuer(db, new FakeClock(_nowUtc), auditLog);
        var domainEvent = qualification!.DomainEvents.OfType<SquadPromoQualifiedDomainEvent>().Single();

        await issuer.HandleAsync(domainEvent);
        await issuer.HandleAsync(domainEvent);

        var reward = await db.SquadPromoRewards.SingleAsync();
        reward.TeamId.Should().Be(teamId);
        reward.DiscountPercent.Should().Be(15);
        auditLog.Entries.Should().ContainSingle();
        auditLog.Entries[0].ActorType.Should().Be(AuditActorType.System);
        auditLog.Entries[0].After.Should().BeEquivalentTo(new { DiscountPercent = 15, UsageLimit = 1 });
        auditLog.Entries[0].EntityId.Should().Be(teamId.ToString("D"));
        auditLog.Entries[0].After!.ToString().Should().NotContain(captainId.ToString());
    }

    [Fact]
    public async Task AnyActiveTeamMemberCanSeeAvailableRewardButNonMemberCannotAsync()
    {
        await using var db = NewDb();
        var (teamId, captainId, qualification) = await SeedQualifiedTeamAsync(db, memberCount: 5);
        var ordinaryMemberId = await db.TeamMembers
            .Where(member => member.TeamId == teamId && member.PlayerId != captainId)
            .Select(member => member.PlayerId)
            .FirstAsync();
        await IssueRewardAsync(db, qualification!);
        var service = NewService(db, enabled: true);

        var captainStatus = await service.GetStatusAsync(teamId, captainId);
        var memberStatus = await service.GetStatusAsync(teamId, ordinaryMemberId);
        var nonMemberStatus = await service.GetStatusAsync(teamId, Guid.NewGuid());

        captainStatus.Value.Status.Should().Be("available");
        captainStatus.Value.CanRedeem.Should().BeTrue();
        captainStatus.Value.DiscountPercent.Should().Be(15);
        captainStatus.Value.AttributedActiveMembers.Should().Be(4);
        memberStatus.IsSuccess.Should().BeTrue();
        nonMemberStatus.IsFailure.Should().BeTrue();
    }

    [Fact]
    public async Task DisabledFeaturePreservesRewardHistoryAndBlocksUseAsync()
    {
        await using var db = NewDb();
        var (teamId, captainId, qualification) = await SeedQualifiedTeamAsync(db, memberCount: 5);
        await IssueRewardAsync(db, qualification!);

        var status = await NewService(db, enabled: false)
            .GetStatusAsync(teamId, captainId);

        status.Value.Status.Should().Be("feature_disabled");
        status.Value.IsQualified.Should().BeTrue();
        status.Value.FeatureEnabled.Should().BeFalse();
        status.Value.CanRedeem.Should().BeFalse();
        status.Value.QualifiedAtUtc.Should().Be(qualification!.QualifiedAtUtc);
    }

    [Fact]
    public async Task ProgressStatusDoesNotExposeReferralIdentityAsync()
    {
        await using var db = NewDb();
        var (teamId, captainId, _) = await SeedQualifiedTeamAsync(db, memberCount: 3);

        var status = await NewService(db, enabled: true)
            .GetStatusAsync(teamId, captainId);

        status.Value.Status.Should().Be("in_progress");
        status.Value.ActiveTeamMembers.Should().Be(3);
        status.Value.AttributedActiveMembers.Should().Be(2);
        status.Value.RequiredAttributedMembers.Should().Be(4);
        status.Value.CanRedeem.Should().BeFalse();
        status.Value.GetType().GetProperties().Select(property => property.Name)
            .Should().NotContain("PlayerId").And.NotContain("InviteCode");
    }

    [Fact]
    public async Task ConsumedRewardReportsUsedStateAndCannotBeConsumedForAnotherBookingAsync()
    {
        await using var db = NewDb();
        var (teamId, captainId, qualification) = await SeedQualifiedTeamAsync(db, memberCount: 5);
        await IssueRewardAsync(db, qualification!);
        var reward = await db.SquadPromoRewards.SingleAsync();
        var bookingId = Guid.NewGuid();

        reward.Consume(bookingId, _nowUtc).Value.Should().BeTrue();
        reward.Consume(bookingId, _nowUtc).Value.Should().BeFalse();
        reward.Consume(Guid.NewGuid(), _nowUtc).Error.Code.Should().Be("Teams.SquadPromoRewardAlreadyConsumed");
        await db.SaveChangesAsync();

        var status = await NewService(db, enabled: true)
            .GetStatusAsync(teamId, captainId);
        status.Value.Status.Should().Be("consumed");
        status.Value.CanRedeem.Should().BeFalse();
        status.Value.ConsumedAtUtc.Should().Be(_nowUtc);
    }

    private static async Task<(Guid TeamId, Guid CaptainId, SquadPromoQualification? Qualification)> SeedQualifiedTeamAsync(
        TeamsDbContext db,
        int memberCount)
    {
        var captainId = Guid.NewGuid();
        var team = Team.Create(Guid.NewGuid(), "Reward team", $"reward-{Guid.NewGuid():N}", "Cairo", "Cairo",
            captainId, "ABC234", _nowUtc).Value;
        db.Teams.Add(team);
        var invite = SquadPromoInvite.Create(team.Id, captainId, SquadPromoInviteCode.Generate(), _nowUtc);
        db.SquadPromoInvites.Add(invite);
        for (var index = 1; index < memberCount; index++)
        {
            var memberId = Guid.NewGuid();
            db.TeamMembers.Add(TeamMember.Create(team.Id, memberId, TeamRole.Member, _nowUtc));
            if (index <= 4)
            {
                db.SquadPromoReferrals.Add(SquadPromoReferral.Create(team.Id, invite.Id, memberId, _nowUtc));
            }
        }

        await db.SaveChangesAsync();
        SquadPromoQualification? qualification = null;
        if (memberCount >= 5)
        {
            qualification = SquadPromoQualification.Create(team.Id, _nowUtc, memberCount).Value;
            db.SquadPromoQualifications.Add(qualification);
            await db.SaveChangesAsync();
        }
        return (team.Id, captainId, qualification);
    }

    private static async Task IssueRewardAsync(TeamsDbContext db, SquadPromoQualification qualification)
    {
        var domainEvent = qualification.DomainEvents.OfType<SquadPromoQualifiedDomainEvent>().Single();
        await new SquadPromoRewardIssuer(db, new FakeClock(_nowUtc), new RecordingAuditLog()).HandleAsync(domainEvent);
    }

    private static TeamsDbContext NewDb() => new(new DbContextOptionsBuilder<TeamsDbContext>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private static SquadPromoRewardService NewService(TeamsDbContext db, bool enabled) =>
        new(db, new TestFeatureFlags(enabled), new EmptyRedemptionReader());

    private sealed class EmptyRedemptionReader : ISquadPromoBookingRedemptionReader
    {
        public Task<DateTime?> GetRedeemedAtUtcAsync(Guid teamId, CancellationToken cancellationToken = default) =>
            Task.FromResult<DateTime?>(null);
    }

    private sealed class TestFeatureFlags(bool enabled) : IFeatureFlags
    {
        public Task<bool> IsEnabledAsync(string key, CancellationToken cancellationToken = default) => Task.FromResult(enabled);
    }

    private sealed class RecordingAuditLog : IAuditLog
    {
        public List<AuditEntry> Entries { get; } = [];

        public Task RecordAsync(AuditEntry entry, CancellationToken cancellationToken = default)
        {
            Entries.Add(entry);
            return Task.CompletedTask;
        }
    }
}
