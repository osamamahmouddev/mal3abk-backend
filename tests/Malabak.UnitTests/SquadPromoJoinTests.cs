using FluentAssertions;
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

namespace Malabak.UnitTests;

/// <summary>Joining a team with a squad campaign link (T09).</summary>
public sealed class SquadPromoJoinTests
{
    private static readonly DateTime _now = new(2027, 1, 1, 10, 0, 0, DateTimeKind.Utc);
    private static readonly FakeClock _clock = new(_now);

    [Fact]
    public async Task Preview_WithCampaignCode_ShowsTheTeamWithoutJoiningAsync()
    {
        await using var db = Db();
        var team = await SeedTeamAsync(db);
        var code = await InviteAsync(db, team.Id, team.CaptainId);
        var player = Guid.NewGuid();

        var preview = await PreviewAsync(db, code.ToLowerInvariant(), player);

        preview.Value.TeamId.Should().Be(team.Id);
        preview.Value.IsAlreadyMember.Should().BeFalse();
        preview.Value.ExpiresAtUtc.Should().BeNull("a campaign link has no time limit");
        (await db.TeamMembers.CountAsync(m => m.PlayerId == player)).Should().Be(0);
    }

    [Fact]
    public async Task Accept_WithCampaignCode_JoinsEvenWhenTheSharedCodeExpiredAsync()
    {
        await using var db = Db();
        var team = await SeedTeamAsync(db, sharedCodeExpiresAtUtc: _now.AddDays(-1));
        var code = await InviteAsync(db, team.Id, team.CaptainId);
        var player = Guid.NewGuid();

        var joined = await AcceptAsync(db, code, player);

        joined.IsSuccess.Should().BeTrue();
        (await db.TeamMembers.SingleAsync(m => m.PlayerId == player)).Role.Should().Be(TeamRole.Member);
        (await AcceptAsync(db, code, player)).Error.Should().Be(TeamErrors.PlayerAlreadyInTeam);
    }

    [Fact]
    public async Task CampaignCode_StopsWorkingWhenRevokedCreatorLeavesOrFeatureIsOffAsync()
    {
        await using var db = Db();
        var team = await SeedTeamAsync(db);
        var member = Guid.NewGuid();
        (await AcceptAsync(db, "ABC234", member)).IsSuccess.Should().BeTrue();
        var memberCode = await InviteAsync(db, team.Id, member);
        var captainInvite = (await Campaigns(db).CreateInviteAsync(team.Id, team.CaptainId)).Value;

        (await PreviewAsync(db, memberCode, Guid.NewGuid(), enabled: false)).Error.Should().Be(TeamErrors.InvalidInviteCode);
        (await AcceptAsync(db, memberCode, Guid.NewGuid(), enabled: false)).Error.Should().Be(TeamErrors.InvalidInviteCode);

        await Campaigns(db).RevokeInviteAsync(team.Id, captainInvite.InviteId, team.CaptainId);
        (await AcceptAsync(db, captainInvite.Code, Guid.NewGuid())).Error.Should().Be(TeamErrors.InvalidInviteCode);

        team.LeaveTeam(member, _now).IsSuccess.Should().BeTrue();
        await db.SaveChangesAsync();
        (await PreviewAsync(db, memberCode, Guid.NewGuid())).Error.Should().Be(TeamErrors.InvalidInviteCode);
        (await AcceptAsync(db, memberCode, Guid.NewGuid())).Error.Should().Be(TeamErrors.InvalidInviteCode);
        (await Campaigns(db).ValidateInviteAsync(memberCode)).IsFailure.Should().BeTrue();
    }

    [Fact]
    public async Task Accept_WithCampaignCode_KeepsARemovedPlayerOutAsync()
    {
        await using var db = Db();
        var team = await SeedTeamAsync(db);
        var code = await InviteAsync(db, team.Id, team.CaptainId);
        var player = Guid.NewGuid();
        (await AcceptAsync(db, code, player)).IsSuccess.Should().BeTrue();
        team.RemoveMember(player, team.CaptainId, _now).IsSuccess.Should().BeTrue();
        await db.SaveChangesAsync();

        (await AcceptAsync(db, code, player)).Error.Should().Be(TeamErrors.RemovedFromTeam);
    }

    [Fact]
    public async Task CreateInvite_AskedTwice_ReturnsTheSameLinkUntilRevokedAsync()
    {
        await using var db = Db();
        var team = await SeedTeamAsync(db);
        var service = Campaigns(db);

        var first = (await service.CreateInviteAsync(team.Id, team.CaptainId)).Value;
        var again = (await service.CreateInviteAsync(team.Id, team.CaptainId)).Value;
        await service.RevokeInviteAsync(team.Id, first.InviteId, team.CaptainId);
        var fresh = (await service.CreateInviteAsync(team.Id, team.CaptainId)).Value;

        again.Should().Be(first);
        fresh.Code.Should().NotBe(first.Code);
    }

    /// <summary>The whole journey: only the four accounts created from the link complete the squad.</summary>
    [Fact]
    public async Task Squad_QualifiesOnlyWithFourNewAccountsWhoJoinedThroughTheLinkAsync()
    {
        await using var db = Db();
        var team = await SeedTeamAsync(db);
        var code = await InviteAsync(db, team.Id, team.CaptainId);

        // Four players who already had accounts: two with the team's own code, two through the link.
        foreach (var joinCode in new[] { "ABC234", "ABC234", code, code })
        {
            await JoinAndEvaluateAsync(db, joinCode, Guid.NewGuid());
        }

        (await db.SquadPromoQualifications.CountAsync()).Should().Be(0, "five members are not enough by themselves");

        for (var joined = 1; joined <= 4; joined++)
        {
            (await db.SquadPromoQualifications.CountAsync()).Should().Be(0);
            var newcomer = Guid.NewGuid();
            await Campaigns(db).RecordNewPlayerReferralAsync(newcomer, code);
            await JoinAndEvaluateAsync(db, code, newcomer);
        }

        (await db.SquadPromoQualifications.CountAsync(q => q.TeamId == team.Id)).Should().Be(1);
    }

    private static async Task JoinAndEvaluateAsync(TeamsDbContext db, string code, Guid player)
    {
        (await AcceptAsync(db, code, player)).IsSuccess.Should().BeTrue();
        var team = await db.Teams.SingleAsync();
        await Qualification(db, enabled: true).HandleAsync(new TeamMemberJoinedDomainEvent(team.Id, player, TeamRole.Member));
    }

    private static async Task<string> InviteAsync(TeamsDbContext db, Guid teamId, Guid playerId) =>
        (await Campaigns(db).CreateInviteAsync(teamId, playerId)).Value.Code;

    private static Task<Malabak.SharedKernel.Result<TeamInvitePreviewDto>> PreviewAsync(
        TeamsDbContext db, string code, Guid player, bool enabled = true) =>
        new PreviewTeamInvitationHandler(db, _clock, Campaigns(db, enabled))
            .HandleAsync(new PreviewTeamInvitationQuery(code, player));

    private static Task<Malabak.SharedKernel.Result<Malabak.Modules.Teams.Application.Common.TeamDetailDto>> AcceptAsync(
        TeamsDbContext db, string code, Guid player, bool enabled = true) =>
        new AcceptTeamInvitationHandler(db, _clock, campaigns: Campaigns(db, enabled))
            .HandleAsync(new AcceptTeamInvitationCommand(code, player));

    private static SquadPromoCampaignService Campaigns(TeamsDbContext db, bool enabled = true) =>
        new(db, new TestFeatureFlags(enabled), _clock, Qualification(db, enabled));

    private static SquadPromoQualificationService Qualification(TeamsDbContext db, bool enabled) =>
        new(db, new TestFeatureFlags(enabled), _clock);

    private static TeamsDbContext Db() => new(new DbContextOptionsBuilder<TeamsDbContext>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private static async Task<Team> SeedTeamAsync(TeamsDbContext db, DateTime? sharedCodeExpiresAtUtc = null)
    {
        var team = Team.Create(Guid.NewGuid(), "Promo team", $"promo-{Guid.NewGuid():N}", "Cairo", "Cairo", Guid.NewGuid(),
            "ABC234", _now, inviteCodeExpiresAtUtc: sharedCodeExpiresAtUtc ?? _now.AddDays(7)).Value;
        db.Teams.Add(team);
        await db.SaveChangesAsync();
        return team;
    }

    private sealed class TestFeatureFlags(bool enabled) : IFeatureFlags
    {
        public Task<bool> IsEnabledAsync(string key, CancellationToken cancellationToken = default) => Task.FromResult(enabled);
    }
}
