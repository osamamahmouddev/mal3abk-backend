using FluentAssertions;
using Malabak.Modules.Matches.Domain;
using Xunit;

namespace Malabak.UnitTests;

public sealed class MatchAttendanceTests
{
    [Fact]
    public void Create_ShouldPersistInitialChoiceAndAuditTimestamps()
    {
        var now = new DateTime(2026, 12, 13, 16, 0, 0, DateTimeKind.Utc);

        var attendance = MatchAttendance.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            MatchAttendanceStatus.Going,
            now);

        attendance.Id.Should().NotBeEmpty();
        attendance.Status.Should().Be(MatchAttendanceStatus.Going);
        attendance.CreatedAtUtc.Should().Be(now);
        attendance.UpdatedAtUtc.Should().Be(now);
    }

    [Fact]
    public void ChangeStatus_ShouldUpdateChoiceAndTimestamp()
    {
        var createdAt = new DateTime(2026, 12, 13, 16, 0, 0, DateTimeKind.Utc);
        var updatedAt = createdAt.AddMinutes(5);
        var attendance = MatchAttendance.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            MatchAttendanceStatus.Maybe,
            createdAt);

        attendance.ChangeStatus(MatchAttendanceStatus.NotGoing, updatedAt);

        attendance.Status.Should().Be(MatchAttendanceStatus.NotGoing);
        attendance.CreatedAtUtc.Should().Be(createdAt);
        attendance.UpdatedAtUtc.Should().Be(updatedAt);
    }
}
