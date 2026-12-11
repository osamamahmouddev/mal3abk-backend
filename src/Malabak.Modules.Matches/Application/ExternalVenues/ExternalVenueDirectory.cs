using Malabak.Modules.Matches.Application.Common;
using Malabak.Modules.Matches.Domain;
using Microsoft.EntityFrameworkCore;

namespace Malabak.Modules.Matches.Application.ExternalVenues;

/// <summary>A pitch outside Malabak that teams have agreed to play at, for other teams to pick again.</summary>
public sealed record ExternalVenueSuggestion(
    string Name,
    double Latitude,
    double Longitude,
    string PhoneNumber,
    int TimesPlayed,
    double? DistanceKm);

/// <summary>A pitch outside Malabak as staff see it: how much it is used, as a lead for the sales team.</summary>
public sealed record AdminExternalVenueItem(
    string Name,
    double Latitude,
    double Longitude,
    string PhoneNumber,
    int MatchCount,
    int TeamCount,
    DateTime FirstMatchUtc,
    DateTime LastMatchUtc,
    bool InCrm = false);

public sealed record AdminExternalVenuePage(IReadOnlyList<AdminExternalVenueItem> Items, int Page, int PageSize, int Total);

/// <summary>
/// The external pitches teams actually agreed on (matches that were not cancelled), one per phone number since that is
/// what identifies a pitch: the latest name and pin win, so a typo fixed by a later team replaces the old one.
/// </summary>
public sealed class ExternalVenueDirectory
{
    public const int MaxSuggestions = 20;
    public const int DefaultSuggestions = 10;
    public const int MaxPageSize = 100;

    /// <summary>About 25 km around the player in Cairo: a box first, then the exact distance.</summary>
    private const double _nearbyDegrees = 0.25;
    private const double _nearbyKm = 25;

    private readonly IMatchesDbContext _dbContext;

    public ExternalVenueDirectory(IMatchesDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    /// <summary>
    /// Pitches matching <paramref name="query"/> by name, or near the given point; nearest first when a point is given,
    /// otherwise the most played. The point is used for this request only and never stored.
    /// </summary>
    public async Task<IReadOnlyList<ExternalVenueSuggestion>> SuggestAsync(
        string? query, double? latitude, double? longitude, int? limit, CancellationToken cancellationToken = default)
    {
        var take = Math.Clamp(limit ?? DefaultSuggestions, 1, MaxSuggestions);
        var rows = Played();

        var text = query?.Trim();
        if (!string.IsNullOrEmpty(text))
        {
            var lowered = text.ToLowerInvariant();
            rows = rows.Where(m => m.VenueName!.ToLower().Contains(lowered));
        }

        var near = latitude is { } lat && longitude is { } lng && double.IsFinite(lat) && double.IsFinite(lng)
            && lat is >= -90 and <= 90 && lng is >= -180 and <= 180
            ? (Lat: lat, Lng: lng)
            : ((double Lat, double Lng)?)null;
        if (near is { } box && string.IsNullOrEmpty(text))
        {
            rows = rows.Where(m => m.VenueLatitude >= box.Lat - _nearbyDegrees && m.VenueLatitude <= box.Lat + _nearbyDegrees
                && m.VenueLongitude >= box.Lng - _nearbyDegrees && m.VenueLongitude <= box.Lng + _nearbyDegrees);
        }

        var venues = Group(await LoadAsync(rows, cancellationToken));
        var suggestions = venues
            .Select(v => new ExternalVenueSuggestion(v.Name, v.Latitude, v.Longitude, v.PhoneNumber, v.MatchCount,
                near is { } p ? Math.Round(DistanceKm(p.Lat, p.Lng, v.Latitude, v.Longitude), 1) : null))
            .Where(s => s.DistanceKm is null || !string.IsNullOrEmpty(text) || s.DistanceKm <= _nearbyKm);

        return (near is null
                ? suggestions.OrderByDescending(s => s.TimesPlayed).ThenBy(s => s.Name, StringComparer.Ordinal)
                : suggestions.OrderBy(s => s.DistanceKm).ThenByDescending(s => s.TimesPlayed))
            .Take(take)
            .ToList();
    }

    /// <summary>Every external pitch, most played first, optionally filtered by name or phone.</summary>
    public async Task<AdminExternalVenuePage> ListAsync(string? query, int? page, int? pageSize, CancellationToken cancellationToken = default)
    {
        var size = Math.Clamp(pageSize ?? 25, 1, MaxPageSize);
        var number = Math.Max(page ?? 1, 1);
        var rows = Played();

        var text = query?.Trim();
        if (!string.IsNullOrEmpty(text))
        {
            var lowered = text.ToLowerInvariant();
            // Part of a number: its digits, so "2555-1234" finds 0225551234.
            var typed = new string(text.Where(char.IsAsciiDigit).ToArray());
            var digits = typed.Length >= 4 ? typed : null;
            rows = rows.Where(m => m.VenueName!.ToLower().Contains(lowered) || (digits != null && m.VenuePhone!.Contains(digits)));
        }

        var venues = Group(await LoadAsync(rows, cancellationToken))
            .OrderByDescending(v => v.MatchCount)
            .ThenByDescending(v => v.LastMatchUtc)
            .ToList();

        return new AdminExternalVenuePage(venues.Skip((number - 1) * size).Take(size).ToList(), number, size, venues.Count);
    }

    private IQueryable<Match> Played() =>
        _dbContext.Matches.AsNoTracking()
            .Where(m => m.VenuePhone != null && m.VenueLatitude != null && m.VenueLongitude != null && m.Status != MatchStatus.Cancelled);

    private static Task<List<PlayedRow>> LoadAsync(IQueryable<Match> rows, CancellationToken cancellationToken) =>
        rows.Select(m => new PlayedRow(m.VenueName ?? string.Empty, m.VenueLatitude!.Value, m.VenueLongitude!.Value, m.VenuePhone!,
                m.HomeTeamId, m.AwayTeamId, m.ScheduledStartUtc))
            .ToListAsync(cancellationToken);

    private static List<AdminExternalVenueItem> Group(List<PlayedRow> rows) =>
        rows.GroupBy(r => r.Phone, StringComparer.Ordinal)
            .Select(g =>
            {
                var latest = g.MaxBy(r => r.StartUtc)!;
                return new AdminExternalVenueItem(
                    latest.Name,
                    latest.Latitude,
                    latest.Longitude,
                    g.Key,
                    g.Count(),
                    g.SelectMany(r => new[] { r.HomeTeamId, r.AwayTeamId }).Distinct().Count(),
                    g.Min(r => r.StartUtc),
                    latest.StartUtc);
            })
            .ToList();

    private static double DistanceKm(double lat1, double lng1, double lat2, double lng2)
    {
        const double earthRadiusKm = 6371;
        var dLat = (lat2 - lat1) * Math.PI / 180;
        var dLng = (lng2 - lng1) * Math.PI / 180;
        var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2)
            + Math.Cos(lat1 * Math.PI / 180) * Math.Cos(lat2 * Math.PI / 180) * Math.Sin(dLng / 2) * Math.Sin(dLng / 2);
        return earthRadiusKm * 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
    }

    private sealed record PlayedRow(string Name, double Latitude, double Longitude, string Phone, Guid HomeTeamId, Guid AwayTeamId, DateTime StartUtc);
}
