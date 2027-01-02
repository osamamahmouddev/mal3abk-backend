using FluentAssertions;
using Malabak.Modules.Identity.Domain;
using Malabak.Modules.Identity.Infrastructure;
using Malabak.SharedKernel.Events;
using Malabak.SharedKernel.Time;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Malabak.UnitTests;

public sealed class SquadPromoAccountAttributionOutboxTests
{
    private static readonly DateTime _now = new(2027, 1, 1, 10, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task NewPlayerAndCampaignEvent_ArePersistedTogetherInIdentityOutboxAsync()
    {
        await using var db = Db();
        const string code = "0123456789ABCDEF0123456789ABCDEF";
        var player = User.CreatePlayer(Guid.NewGuid(), "+201012345678", "Player", _now, code);

        db.Users.Add(player);
        await db.SaveChangesAsync();

        var outboxMessage = await db.OutboxMessages.SingleAsync();
        outboxMessage.Type.Should().Contain(nameof(SquadPromoAccountRegisteredDomainEvent));
        outboxMessage.Content.Should().Contain(player.Id.ToString());
        outboxMessage.Content.Should().Contain(code);
        player.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public async Task NewPlayerWithoutCampaignCode_DoesNotCreateAttributionEventAsync()
    {
        await using var db = Db();
        db.Users.Add(User.CreatePlayer(Guid.NewGuid(), "+201012345678", "Player", _now));

        await db.SaveChangesAsync();

        (await db.OutboxMessages.CountAsync()).Should().Be(0);
    }

    private static IdentityDbContext Db() => new(
        new DbContextOptionsBuilder<IdentityDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options,
        new FakeClock(_now));
}
