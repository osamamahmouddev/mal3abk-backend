using FluentAssertions;
using Malabak.Modules.Teams.Domain;
using Xunit;

namespace Malabak.UnitTests;

public sealed class TeamSocialDomainTests
{
    [Fact]
    public void FollowTeam_RejectsSelfFollow()
    {
        var teamId = Guid.NewGuid();

        var result = TeamFollow.Create(teamId, teamId, DateTime.UtcNow);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(TeamErrors.CannotFollowSelf);
    }

    [Fact]
    public void TeamStory_ExpiresAfterTwentyFourHours()
    {
        var createdAtUtc = new DateTime(2027, 1, 1, 10, 0, 0, DateTimeKind.Utc);
        var story = TeamStory.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), createdAtUtc);

        story.ExpiresAtUtc.Should().Be(createdAtUtc.AddHours(24));
        story.IsActiveAt(createdAtUtc.AddHours(23)).Should().BeTrue();
        story.IsActiveAt(createdAtUtc.AddHours(24)).Should().BeFalse();
    }
}
