using FluentAssertions;
using Malabak.IntegrationTests.Infrastructure;
using Malabak.Modules.Teams.Application.SquadPromo;
using Malabak.Modules.Teams.Application.Teams.Invitations.AcceptTeamInvitation;
using Malabak.Modules.Teams.Application.Teams.Invitations.PreviewTeamInvitation;
using Malabak.Modules.Teams.Domain;
using Malabak.Modules.Teams.Domain.Events;
using Malabak.Modules.Teams.Infrastructure;
using Malabak.SharedKernel.Contracts;
using Malabak.SharedKernel.Time;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Malabak.IntegrationTests;

public sealed class SquadPromoCampaignIntegrationTests
{
    private static readonly DateTime _nowUtc = new(2027, 1, 1, 12, 0, 0, DateTimeKind.Utc);

    private static DbContextOptions<TeamsDbContext> Options() => new DbContextOptionsBuilder<TeamsDbContext>()
        .UseNpgsql(IntegrationTestEnvironment.PostgresConnectionString,
            npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory", TeamsDbContext.Schema))
        .Options;

    [Fact]
    public async Task SameNewAccountCannotBeAttributedTwiceUnderConcurrentRequestsAsync()
    {
        await using (var migrate = new TeamsDbContext(Options()))
        {
            await migrate.Database.MigrateAsync();
        }

        var captainId = Guid.NewGuid();
        var team = Team.Create(Guid.NewGuid(), "Promo integration", $"promo-it-{Guid.NewGuid():N}", "Cairo", "Cairo",
            captainId, "ABTL23", _nowUtc).Value;
        await using (var seed = new TeamsDbContext(Options(), new FakeClock(_nowUtc)))
        {
            seed.Teams.Add(team);
            await seed.SaveChangesAsync();
        }

        string code;
        await using (var createDb = new TeamsDbContext(Options(), new FakeClock(_nowUtc)))
        {
            var service = Service(createDb);
            var created = await service.CreateInviteAsync(team.Id, captainId);
            created.IsSuccess.Should().BeTrue();
            code = created.Value.Code;
        }

        var referredPlayerId = Guid.NewGuid();
        var results = await Task.WhenAll(Enumerable.Range(0, 8).Select(async _ =>
        {
            await using var db = new TeamsDbContext(Options(), new FakeClock(_nowUtc));
            return await Service(db).RecordNewPlayerReferralAsync(referredPlayerId, code);
        }));

        results.Count(result => result.IsSuccess && result.Value).Should().Be(1);
        await using var verify = new TeamsDbContext(Options());
        (await verify.SquadPromoReferrals.CountAsync(referral => referral.ReferredPlayerId == referredPlayerId)).Should().Be(1);
    }

    [Fact]
    public async Task CampaignCodeShowsTheTeamAndJoinsAPlayerOnceUnderConcurrentRequestsAsync()
    {
        await using (var migrate = new TeamsDbContext(Options()))
        {
            await migrate.Database.MigrateAsync();
        }

        var captainId = Guid.NewGuid();
        var team = Team.Create(Guid.NewGuid(), "Promo join integration", $"promo-join-it-{Guid.NewGuid():N}", "Cairo", "Cairo",
            captainId, "JNTL23", _nowUtc, inviteCodeExpiresAtUtc: _nowUtc.AddDays(-1)).Value;
        await using (var seed = new TeamsDbContext(Options(), new FakeClock(_nowUtc)))
        {
            seed.Teams.Add(team);
            await seed.SaveChangesAsync();
        }

        var playerId = Guid.NewGuid();
        string code;
        await using (var db = new TeamsDbContext(Options(), new FakeClock(_nowUtc)))
        {
            code = (await Service(db).CreateInviteAsync(team.Id, captainId)).Value.Code;
            (await Service(db).CreateInviteAsync(team.Id, captainId)).Value.Code.Should().Be(code);
            var preview = await new PreviewTeamInvitationHandler(db, new FakeClock(_nowUtc), Service(db))
                .HandleAsync(new PreviewTeamInvitationQuery(code, playerId));
            preview.Value.TeamId.Should().Be(team.Id);
        }

        var results = await Task.WhenAll(Enumerable.Range(0, 6).Select(async _ =>
        {
            await using var db = new TeamsDbContext(Options(), new FakeClock(_nowUtc));
            return await new AcceptTeamInvitationHandler(db, new FakeClock(_nowUtc), campaigns: Service(db))
                .HandleAsync(new AcceptTeamInvitationCommand(code, playerId));
        }));

        results.Count(result => result.IsSuccess).Should().Be(1);
        results.Where(result => !result.IsSuccess).Should().OnlyContain(result => result.Error == TeamErrors.PlayerAlreadyInTeam);
        await using var verify = new TeamsDbContext(Options());
        (await verify.TeamMembers.CountAsync(member => member.TeamId == team.Id && member.PlayerId == playerId)).Should().Be(1);
    }

    [Fact]
    public async Task ConcurrentQualificationEvaluationsPersistOneQualificationAndOneOutboxEventAsync()
    {
        await using (var migrate = new TeamsDbContext(Options()))
        {
            await migrate.Database.MigrateAsync();
        }

        var captainId = Guid.NewGuid();
        var team = Team.Create(Guid.NewGuid(), "Qualification integration", $"qualification-it-{Guid.NewGuid():N}",
            "Cairo", "Cairo", captainId, "QWERTY", _nowUtc).Value;
        var invite = SquadPromoInvite.Create(team.Id, captainId, SquadPromoInviteCode.Generate(), _nowUtc);
        await using (var seed = new TeamsDbContext(Options(), new FakeClock(_nowUtc)))
        {
            seed.Teams.Add(team);
            seed.SquadPromoInvites.Add(invite);
            for (var index = 0; index < 4; index++)
            {
                var playerId = Guid.NewGuid();
                team.JoinWithInviteCode(team.InviteCode, playerId, _nowUtc).IsSuccess.Should().BeTrue();
                seed.SquadPromoReferrals.Add(SquadPromoReferral.Create(team.Id, invite.Id, playerId, _nowUtc));
            }

            await seed.SaveChangesAsync();
        }

        await Task.WhenAll(Enumerable.Range(0, 8).Select(async _ =>
        {
            await using var db = new TeamsDbContext(Options(), new FakeClock(_nowUtc));
            await QualificationService(db).EvaluateTeamAsync(team.Id);
        }));

        await using var verify = new TeamsDbContext(Options());
        (await verify.SquadPromoQualifications.CountAsync(qualification => qualification.TeamId == team.Id)).Should().Be(1);
        (await verify.OutboxMessages.CountAsync(message => message.Type == typeof(SquadPromoQualifiedDomainEvent).AssemblyQualifiedName
            && message.Content.Contains(team.Id.ToString())))
            .Should().Be(1);
    }

    [Fact]
    public async Task RewardIsIssuedOnceAndStatusIsVisibleOnlyToActiveTeamMembersAsync()
    {
        await using (var migrate = new TeamsDbContext(Options()))
        {
            await migrate.Database.MigrateAsync();
        }

        var captainId = Guid.NewGuid();
        var team = Team.Create(Guid.NewGuid(), "Reward visibility integration", $"reward-visibility-{Guid.NewGuid():N}",
            "Cairo", "Cairo", captainId, "ZXCVBN", _nowUtc).Value;
        var invite = SquadPromoInvite.Create(team.Id, captainId, SquadPromoInviteCode.Generate(), _nowUtc);
        var activeMemberId = Guid.NewGuid();
        var qualification = SquadPromoQualification.Create(team.Id, _nowUtc, 5).Value;
        var qualificationEvent = qualification.DomainEvents.OfType<SquadPromoQualifiedDomainEvent>().Single();
        var flags = new MutableReferralFlag(enabled: true);
        var audit = new RecordingAuditLog();

        await using var db = new TeamsDbContext(Options(), new FakeClock(_nowUtc));
        db.Teams.Add(team);
        db.SquadPromoInvites.Add(invite);
        db.TeamMembers.Add(TeamMember.Create(team.Id, activeMemberId, TeamRole.Member, _nowUtc));
        for (var index = 0; index < 4; index++)
        {
            var playerId = index == 0 ? activeMemberId : Guid.NewGuid();
            if (playerId != activeMemberId)
            {
                db.TeamMembers.Add(TeamMember.Create(team.Id, playerId, TeamRole.Member, _nowUtc));
            }

            db.SquadPromoReferrals.Add(SquadPromoReferral.Create(team.Id, invite.Id, playerId, _nowUtc));
        }

        db.SquadPromoQualifications.Add(qualification);
        await db.SaveChangesAsync();

        var issuer = new SquadPromoRewardIssuer(db, new FakeClock(_nowUtc), audit);
        await issuer.HandleAsync(qualificationEvent);
        await issuer.HandleAsync(qualificationEvent);
        (await db.SquadPromoRewards.CountAsync(reward => reward.TeamId == team.Id)).Should().Be(1);
        audit.Entries.Should().ContainSingle();

        var rewardService = new SquadPromoRewardService(db, flags, new EmptyRedemptionReader());
        (await rewardService.GetStatusAsync(team.Id, captainId)).Value.CanRedeem.Should().BeTrue();
        (await rewardService.GetStatusAsync(team.Id, activeMemberId)).Value.CanRedeem.Should().BeTrue();
        (await rewardService.GetStatusAsync(team.Id, Guid.NewGuid())).IsFailure.Should().BeTrue();
        flags.Enabled = false;
        var disabledStatus = (await rewardService.GetStatusAsync(team.Id, captainId)).Value;
        disabledStatus.IsQualified.Should().BeTrue();
        disabledStatus.CanRedeem.Should().BeFalse();
        disabledStatus.Status.Should().Be("feature_disabled");
    }

    private static SquadPromoCampaignService Service(TeamsDbContext db) =>
        new(db, new EnabledReferralFlag(), new FakeClock(_nowUtc),
            new SquadPromoQualificationService(db, new EnabledReferralFlag(), new FakeClock(_nowUtc)));

    private static SquadPromoQualificationService QualificationService(TeamsDbContext db) =>
        new(db, new EnabledReferralFlag(), new FakeClock(_nowUtc));

    private sealed class EnabledReferralFlag : IFeatureFlags
    {
        public Task<bool> IsEnabledAsync(string key, CancellationToken cancellationToken = default) => Task.FromResult(key == "referrals");
    }

    private sealed class EmptyRedemptionReader : ISquadPromoBookingRedemptionReader
    {
        public Task<DateTime?> GetRedeemedAtUtcAsync(Guid teamId, CancellationToken cancellationToken = default) =>
            Task.FromResult<DateTime?>(null);
    }

    private sealed class MutableReferralFlag(bool enabled) : IFeatureFlags
    {
        public bool Enabled { get; set; } = enabled;

        public Task<bool> IsEnabledAsync(string key, CancellationToken cancellationToken = default) =>
            Task.FromResult(key == "referrals" && Enabled);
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
