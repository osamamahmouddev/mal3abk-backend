using FluentAssertions;
using Malabak.Modules.Matches.Application.ExternalVenues;
using Malabak.Modules.Matches.Domain;
using Malabak.Modules.Matches.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Malabak.UnitTests;

/// <summary>External pitches other teams played at: suggested to players, listed for the sales team.</summary>
public sealed class ExternalVenueDirectoryTests
{
    private static readonly DateTime _now = new(2026, 12, 7, 12, 0, 0, DateTimeKind.Utc);

    // Helwan, Maadi (about 13 km away) and Alexandria (far away).
    private const double _helwanLat = 29.8414, _helwanLng = 31.3008;
    private const double _maadiLat = 29.9602, _maadiLng = 31.2569;
    private const double _alexLat = 31.2001, _alexLng = 29.9187;

    [Fact]
    public async Task A_pitch_is_one_entry_per_phone_with_its_latest_name_and_cancelled_matches_are_ignoredAsync()
    {
        await using var db = CreateDb();
        var teamA = Guid.NewGuid();
        var teamB = Guid.NewGuid();
        var teamC = Guid.NewGuid();
        Add(db, "ملعب حلون", _helwanLat, _helwanLng, "01001234567", days: 1, teamA, teamB);
        Add(db, "ملعب حلوان", _helwanLat, _helwanLng, "0100 123 4567", days: 3, teamA, teamC);
        Add(db, "ملعب المعادي", _maadiLat, _maadiLng, "0225551234", days: 2, cancelled: true);
        await db.SaveChangesAsync();

        var page = await new ExternalVenueDirectory(db).ListAsync(null, null, null);

        var helwan = page.Items.Should().ContainSingle().Subject;
        page.Total.Should().Be(1);
        helwan.Name.Should().Be("ملعب حلوان", "the latest team's spelling wins");
        helwan.PhoneNumber.Should().Be("01001234567");
        helwan.MatchCount.Should().Be(2);
        helwan.TeamCount.Should().Be(3);
        helwan.FirstMatchUtc.Should().Be(_now.AddDays(1));
        helwan.LastMatchUtc.Should().Be(_now.AddDays(3));
    }

    [Fact]
    public async Task Suggestions_near_a_player_are_nearest_first_and_skip_far_pitchesAsync()
    {
        await using var db = CreateDb();
        Add(db, "ملعب المعادي", _maadiLat, _maadiLng, "0225551234", days: 1);
        Add(db, "ملعب حلوان", _helwanLat, _helwanLng, "01001234567", days: 1);
        Add(db, "ملعب حلوان", _helwanLat, _helwanLng, "01001234567", days: 2);
        Add(db, "ملعب سيدي جابر", _alexLat, _alexLng, "034567890", days: 1);
        await db.SaveChangesAsync();

        var near = await new ExternalVenueDirectory(db).SuggestAsync(null, _helwanLat + 0.001, _helwanLng, null);

        near.Select(s => s.Name).Should().Equal("ملعب حلوان", "ملعب المعادي");
        near[0].TimesPlayed.Should().Be(2);
        near[0].DistanceKm.Should().BeLessThan(1);
        near[1].DistanceKm.Should().BeInRange(10, 20);
    }

    [Fact]
    public async Task Suggestions_by_name_ignore_case_and_distance_and_without_a_point_are_most_played_firstAsync()
    {
        await using var db = CreateDb();
        Add(db, "Wadi Degla Club", _maadiLat, _maadiLng, "0225551234", days: 1);
        Add(db, "Smouha Club", _alexLat, _alexLng, "034567890", days: 1);
        Add(db, "Smouha Club", _alexLat, _alexLng, "034567890", days: 2);
        await db.SaveChangesAsync();
        var directory = new ExternalVenueDirectory(db);

        var byName = await directory.SuggestAsync("club", _helwanLat, _helwanLng, null);
        var popular = await directory.SuggestAsync(null, null, null, 1);

        byName.Select(s => s.Name).Should().Equal("Wadi Degla Club", "Smouha Club");
        popular.Should().ContainSingle(s => s.Name == "Smouha Club" && s.DistanceKm == null);
    }

    [Fact]
    public async Task Staff_find_a_pitch_by_part_of_its_numberAsync()
    {
        await using var db = CreateDb();
        Add(db, "ملعب حلوان", _helwanLat, _helwanLng, "01001234567", days: 1);
        Add(db, "ملعب المعادي", _maadiLat, _maadiLng, "0225551234", days: 1);
        await db.SaveChangesAsync();

        var page = await new ExternalVenueDirectory(db).ListAsync("2555-1234", 1, 10);

        page.Items.Should().ContainSingle(v => v.Name == "ملعب المعادي");
    }

    private static void Add(MatchesDbContext db, string name, double lat, double lng, string phone, int days,
        Guid? home = null, Guid? away = null, bool cancelled = false)
    {
        var homeTeam = home ?? Guid.NewGuid();
        var match = Match.Schedule(null, homeTeam, away ?? Guid.NewGuid(), _now.AddDays(days), 60, null, null, null, null, null, _now,
            ExternalVenue.Create(name, lat, lng, phone).Value).Value;
        if (cancelled)
        {
            match.Cancel(homeTeam, "rain", _now).IsSuccess.Should().BeTrue();
        }

        db.Matches.Add(match);
    }

    private static MatchesDbContext CreateDb() =>
        new(new DbContextOptionsBuilder<MatchesDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
}
