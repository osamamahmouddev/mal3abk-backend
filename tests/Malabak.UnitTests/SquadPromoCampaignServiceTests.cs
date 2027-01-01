using FluentAssertions;
using Malabak.Modules.Teams.Application.SquadPromo;
using Malabak.Modules.Teams.Domain;
using Malabak.Modules.Teams.Infrastructure;
using Malabak.SharedKernel.Contracts;
using Malabak.SharedKernel.Time;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Malabak.UnitTests;

public sealed class SquadPromoCampaignServiceTests
{
    private static readonly DateTime _now = new(2027, 1, 1, 10, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task CreateInvite_RequiresActiveMemberAndEnabledFlagAsync()
    {
        await using var db = Db();
        var (team, captain) = await SeedTeamAsync(db);
        var service = Service(db, enabled: true);

        var created = await service.CreateInviteAsync(team.Id, captain);
        var nonMember = await service.CreateInviteAsync(team.Id, Guid.NewGuid());
        var switchedOff = await Service(db, enabled: false).CreateInviteAsync(team.Id, captain);

        created.IsSuccess.Should().BeTrue();
        SquadPromoInviteCode.Normalize(created.Value.Code).Should().NotBeEmpty();
        nonMember.Error.Code.Should().Be("Teams.SquadPromoNotActiveMember");
        switchedOff.Error.Code.Should().Be("Teams.SquadPromoDisabled");
        (await db.SquadPromoInvites.CountAsync()).Should().Be(1);
    }

    [Fact]
    public async Task RecordReferral_RequiresValidActiveExternalInviteAndIsIdempotentAsync()
    {
        await using var db = Db();
        var (team, captain) = await SeedTeamAsync(db);
        var service = Service(db, enabled: true);
        var code = (await service.CreateInviteAsync(team.Id, captain)).Value.Code;
        var referred = Guid.NewGuid();

        (await service.RecordNewPlayerReferralAsync(referred, code)).Value.Should().BeTrue();
        (await service.RecordNewPlayerReferralAsync(referred, code)).Value.Should().BeFalse();
        (await service.RecordNewPlayerReferralAsync(Guid.NewGuid(), "bad-token")).Value.Should().BeFalse();
        (await service.RecordNewPlayerReferralAsync(captain, code)).Value.Should().BeFalse();
        (await db.SquadPromoReferrals.CountAsync()).Should().Be(1);
        (await service.ValidateInviteAsync(code)).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task RevokedInvite_CannotBeValidatedOrAttributedAsync()
    {
        await using var db = Db();
        var (team, captain) = await SeedTeamAsync(db);
        var service = Service(db, enabled: true);
        var code = (await service.CreateInviteAsync(team.Id, captain)).Value.Code;
        var invite = await db.SquadPromoInvites.SingleAsync();
        invite.Revoke(_now);
        await db.SaveChangesAsync();

        (await service.ValidateInviteAsync(code)).Error.Code.Should().Be("Teams.SquadPromoInviteNotFound");
        (await service.RecordNewPlayerReferralAsync(Guid.NewGuid(), code)).Value.Should().BeFalse();
        (await db.SquadPromoReferrals.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task RevokeInvite_IsRestrictedToItsCreatorAsync()
    {
        await using var db = Db();
        var (team, captain) = await SeedTeamAsync(db);
        var service = Service(db, enabled: true);
        var created = (await service.CreateInviteAsync(team.Id, captain)).Value;

        (await service.RevokeInviteAsync(team.Id, created.InviteId, Guid.NewGuid())).IsFailure.Should().BeTrue();
        (await service.ValidateInviteAsync(created.Code)).IsSuccess.Should().BeTrue();
        (await service.RevokeInviteAsync(team.Id, created.InviteId, captain)).IsSuccess.Should().BeTrue();
        (await service.ValidateInviteAsync(created.Code)).IsFailure.Should().BeTrue();
    }

    private static SquadPromoCampaignService Service(TeamsDbContext db, bool enabled) =>
        new(db, new TestFeatureFlags(enabled), new FakeClock(_now), QualificationService(db, enabled));

    private static SquadPromoQualificationService QualificationService(TeamsDbContext db, bool enabled) =>
        new(db, new TestFeatureFlags(enabled), new FakeClock(_now));

    private static TeamsDbContext Db() => new(new DbContextOptionsBuilder<TeamsDbContext>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private static async Task<(Team Team, Guid Captain)> SeedTeamAsync(TeamsDbContext db)
    {
        var captain = Guid.NewGuid();
        var team = Team.Create(Guid.NewGuid(), "Promo team", $"promo-{Guid.NewGuid():N}", "Cairo", "Cairo", captain,
            "ABC234", _now).Value;
        db.Teams.Add(team);
        await db.SaveChangesAsync();
        return (team, captain);
    }

    private sealed class TestFeatureFlags(bool enabled) : IFeatureFlags
    {
        public Task<bool> IsEnabledAsync(string key, CancellationToken cancellationToken = default) => Task.FromResult(enabled);
    }
}
