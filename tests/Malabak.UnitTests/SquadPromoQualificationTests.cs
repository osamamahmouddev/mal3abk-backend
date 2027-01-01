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

public sealed class SquadPromoQualificationTests
{
    private static readonly DateTime _nowUtc = new(2027, 1, 1, 10, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public async Task TeamDoesNotQualifyBeforeFourExternalActiveMembersAsync(int referredMemberCount)
    {
        await using var db = NewDb();
        var (team, captainId) = await SeedTeamAsync(db);
        await AddExternalMembersAndReferralsAsync(db, team, captainId, referredMemberCount);

        await QualificationService(db).EvaluateTeamAsync(team.Id);

        (await db.SquadPromoQualifications.CountAsync()).Should().Be(0);
    }

    [Theory]
    [InlineData(4)]
    [InlineData(5)]
    public async Task CaptainPlusAtLeastFourActiveAttributedMembersQualifiesOnceAndRaisesOneEventAsync(int referredMemberCount)
    {
        await using var db = NewDb();
        var (team, captainId) = await SeedTeamAsync(db);
        await AddExternalMembersAndReferralsAsync(db, team, captainId, referredMemberCount);
        var service = QualificationService(db);

        await service.EvaluateTeamAsync(team.Id);
        await service.EvaluateTeamAsync(team.Id);

        var qualification = await db.SquadPromoQualifications.SingleAsync();
        qualification.QualifyingMemberCount.Should().Be(referredMemberCount + 1);
        qualification.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<SquadPromoQualifiedDomainEvent>();

        var departedMember = await db.TeamMembers.FirstAsync(member => member.TeamId == team.Id && member.PlayerId != captainId);
        departedMember.SoftDelete(_nowUtc);
        await db.SaveChangesAsync();
        await service.EvaluateTeamAsync(team.Id);

        (await db.SquadPromoQualifications.CountAsync()).Should().Be(1);
    }

    [Fact]
    public async Task InactiveReferredMemberDoesNotCountAsync()
    {
        await using var db = NewDb();
        var (team, captainId) = await SeedTeamAsync(db);
        var referredIds = await AddExternalMembersAndReferralsAsync(db, team, captainId, 4);
        var inactiveMember = await db.TeamMembers.SingleAsync(member => member.TeamId == team.Id && member.PlayerId == referredIds[0]);
        inactiveMember.SoftDelete(_nowUtc);
        await db.SaveChangesAsync();

        await QualificationService(db).EvaluateTeamAsync(team.Id);

        (await db.SquadPromoQualifications.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task ReferredAccountsForAnotherTeamDoNotCountAsync()
    {
        await using var db = NewDb();
        var (team, _) = await SeedTeamAsync(db);
        var otherTeamId = Guid.NewGuid();
        var referredIds = Enumerable.Range(0, 4).Select(_ => Guid.NewGuid()).ToArray();
        var invite = SquadPromoInvite.Create(otherTeamId, Guid.NewGuid(), "AABBCCDDEEFF00112233445566778899", _nowUtc);
        db.SquadPromoInvites.Add(invite);
        foreach (var playerId in referredIds)
        {
            db.TeamMembers.Add(TeamMember.Create(team.Id, playerId, TeamRole.Member, _nowUtc));
            db.SquadPromoReferrals.Add(SquadPromoReferral.Create(otherTeamId, invite.Id, playerId, _nowUtc));
        }

        await db.SaveChangesAsync();
        await QualificationService(db).EvaluateTeamAsync(team.Id);

        (await db.SquadPromoQualifications.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task UnattributedActiveMembersDoNotCountAsync()
    {
        await using var db = NewDb();
        var (team, captainId) = await SeedTeamAsync(db);
        var referredIds = await AddExternalMembersAndReferralsAsync(db, team, captainId, 3);
        db.TeamMembers.Add(TeamMember.Create(team.Id, Guid.NewGuid(), TeamRole.Member, _nowUtc));
        referredIds.Should().HaveCount(3);
        await db.SaveChangesAsync();

        await QualificationService(db).EvaluateTeamAsync(team.Id);

        (await db.SquadPromoQualifications.CountAsync()).Should().Be(0);
    }

    private static async Task<Guid[]> AddExternalMembersAndReferralsAsync(
        TeamsDbContext db,
        Team team,
        Guid captainId,
        int count)
    {
        var invite = SquadPromoInvite.Create(team.Id, captainId, SquadPromoInviteCode.Generate(), _nowUtc);
        db.SquadPromoInvites.Add(invite);
        var referredIds = Enumerable.Range(0, count).Select(_ => Guid.NewGuid()).ToArray();
        foreach (var playerId in referredIds)
        {
            db.TeamMembers.Add(TeamMember.Create(team.Id, playerId, TeamRole.Member, _nowUtc));
            db.SquadPromoReferrals.Add(SquadPromoReferral.Create(team.Id, invite.Id, playerId, _nowUtc));
        }

        await db.SaveChangesAsync();
        return referredIds;
    }

    private static async Task<(Team Team, Guid CaptainId)> SeedTeamAsync(TeamsDbContext db)
    {
        var captainId = Guid.NewGuid();
        var team = Team.Create(Guid.NewGuid(), "Qualification team", $"qual-{Guid.NewGuid():N}", "Cairo", "Cairo",
            captainId, "ABC234", _nowUtc).Value;
        db.Teams.Add(team);
        await db.SaveChangesAsync();
        return (team, captainId);
    }

    private static SquadPromoQualificationService QualificationService(TeamsDbContext db) =>
        new(db, new EnabledReferralFlag(), new FakeClock(_nowUtc));

    private static TeamsDbContext NewDb() => new(new DbContextOptionsBuilder<TeamsDbContext>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private sealed class EnabledReferralFlag : IFeatureFlags
    {
        public Task<bool> IsEnabledAsync(string key, CancellationToken cancellationToken = default) =>
            Task.FromResult(key == "referrals");
    }
}
