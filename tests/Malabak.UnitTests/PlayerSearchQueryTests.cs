using Malabak.Modules.Identity.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Malabak.UnitTests;

public sealed class PlayerSearchQueryTests
{
    [Fact]
    public void PlayerSearchQuery_IsTranslatableByPostgres()
    {
        var options = new DbContextOptionsBuilder<IdentityDbContext>()
            .UseNpgsql("Host=127.0.0.1;Port=1;Database=test;Username=test;Password=test")
            .Options;
        using var db = new IdentityDbContext(options);

        var playerRolePattern = "%\"Player\"%";
        var query = db.Users
            .FromSqlInterpolated($"SELECT * FROM \"identity\".\"users\" WHERE \"Roles\" LIKE {playerRolePattern}")
            .AsNoTracking()
            .Where(u => u.Id != Guid.Empty
                && !u.IsDeleted
                && u.OnboardingCompletedAtUtc != null
                && u.FullName.ToLower().Contains("ali"))
            .OrderBy(u => u.FullName)
            .Take(20)
            .Select(u => new { u.Id, u.FullName, u.AvatarUrl, u.City });

        var sql = query.ToQueryString();

        sql.Should().Contain("FullName");
    }
}
