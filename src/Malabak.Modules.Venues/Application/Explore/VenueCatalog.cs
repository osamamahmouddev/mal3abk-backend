using Malabak.Modules.Venues.Application.Common;
using Malabak.Modules.Venues.Domain;
using Malabak.Modules.Venues.Infrastructure;
using Malabak.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Malabak.Modules.Venues.Application.Explore;

/// <summary>Explore settings.</summary>
public sealed class ExploreOptions
{
    public const string SectionName = "Explore";

    /// <summary>
    /// How long the searchable-venue catalog is reused before it is read again (0 = read it on every request). A change to a
    /// venue, its pitches, prices or offers shows in explore and the home feed within this time.
    /// </summary>
    public int CatalogCacheSeconds { get; set; } = 30;
}

internal sealed record PitchCandidate(Guid Id, Guid VenueId, int Capacity, string TurfType, bool IsCovered);

internal sealed record VenueCandidate(
    Guid Id, string Name, string Slug, string City, string Area, double? Latitude, double? Longitude,
    IReadOnlyCollection<string> Facilities, IReadOnlyCollection<string> Photos, List<PitchCandidate> Pitches,
    List<(Guid? PitchId, decimal Amount)> BaseRates, string Currency, int FavoritesCount, List<OfferRule> Offers,
    double? RatingAverage = null, int RatingCount = 0)
{
    /// <summary>City and area in lower case, matched against the place variants of a search.</summary>
    public string CityKey { get; } = City.ToLowerInvariant();

    public string AreaKey { get; } = Area.ToLowerInvariant();
}

/// <summary>
/// Every searchable venue (approved, published, not deleted) with what explore and the home feed need to filter, rank and
/// price it. Nothing in it depends on who is asking: the player's favorite flag and live availability are added per
/// request. Kept in memory for <see cref="ExploreOptions.CatalogCacheSeconds"/> so a search does not read five tables
/// each time; one request rebuilds it when it is stale while the others keep using the previous one.
/// </summary>
public sealed class VenueCatalogCache
{
    private readonly IOptions<ExploreOptions> _options;
    private readonly SemaphoreSlim _rebuild = new(1, 1);
    private Snapshot? _snapshot;

    public VenueCatalogCache(IOptions<ExploreOptions> options) => _options = options;

    private sealed record Snapshot(IReadOnlyList<VenueCandidate> Venues, DateOnly Day, DateTime BuiltAtUtc);

    internal async Task<IReadOnlyList<VenueCandidate>> GetAsync(VenuesDbContext db, IClock clock, CancellationToken cancellationToken)
    {
        var ttl = TimeSpan.FromSeconds(Math.Max(0, _options.Value.CatalogCacheSeconds));
        if (ttl == TimeSpan.Zero)
        {
            return await LoadAsync(db, clock.CairoToday, cancellationToken);
        }

        var current = _snapshot;
        if (IsFresh(current, clock, ttl))
        {
            return current!.Venues;
        }

        // A stale catalog is still served to everyone else while one request rebuilds it; only the very first load waits.
        if (current is not null && !await _rebuild.WaitAsync(0, cancellationToken))
        {
            return current.Venues;
        }

        if (current is null)
        {
            await _rebuild.WaitAsync(cancellationToken);
        }

        try
        {
            current = _snapshot;
            if (IsFresh(current, clock, ttl))
            {
                return current!.Venues;
            }

            var today = clock.CairoToday;
            var venues = await LoadAsync(db, today, cancellationToken);
            _snapshot = new Snapshot(venues, today, clock.UtcNow);
            return venues;
        }
        finally
        {
            _rebuild.Release();
        }
    }

    /// <summary>Drops the cached catalog, so the next search reads it again.</summary>
    public void Invalidate() => _snapshot = null;

    private static bool IsFresh(Snapshot? s, IClock clock, TimeSpan ttl) =>
        s is not null && s.Day == clock.CairoToday && clock.UtcNow - s.BuiltAtUtc < ttl;

    /// <summary>Reads the catalog: five queries, each one round trip whatever the number of venues.</summary>
    internal static async Task<IReadOnlyList<VenueCandidate>> LoadAsync(VenuesDbContext db, DateOnly today, CancellationToken cancellationToken)
    {
        var list = await db.Venues.AsNoTracking()
            .Where(v => v.ApprovalStatus == VenueApprovalStatus.Approved && v.IsPublished && !v.IsDeleted)
            .OrderBy(v => v.Id)
            .Select(v => new { v.Id, v.Name, v.Slug, v.City, v.Area, v.Latitude, v.Longitude, v.Facilities, v.Photos })
            .ToListAsync(cancellationToken);
        var ids = list.Select(v => v.Id).ToList();

        var pitches = await db.Pitches.AsNoTracking()
            .Where(p => ids.Contains(p.VenueId) && p.IsActive && !p.IsDeleted)
            .Select(p => new PitchCandidate(p.Id, p.VenueId, p.Capacity, p.TurfType, p.IsCovered))
            .ToListAsync(cancellationToken);
        var baseRules = await db.PriceRules.AsNoTracking()
            .Where(r => ids.Contains(r.VenueId) && r.Kind == PriceRuleKind.Base && r.IsActive && !r.IsDeleted)
            .Select(r => new { r.VenueId, r.PitchId, r.Amount, r.Currency })
            .ToListAsync(cancellationToken);
        var offers = await db.PriceRules.AsNoTracking()
            .CurrentDiscounts(ids, today)
            .ToListAsync(cancellationToken);
        var favorites = await db.FavoriteVenues.AsNoTracking()
            .Where(f => ids.Contains(f.VenueId))
            .GroupBy(f => f.VenueId)
            .Select(g => new { VenueId = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);

        var ratings = await Reviews.VenueReviews.RatingsAsync(db, ids, cancellationToken);

        // Lookups keep assembly linear in the number of venues.
        var pitchesByVenue = pitches.ToLookup(p => p.VenueId);
        var rulesByVenue = baseRules.ToLookup(r => r.VenueId);
        var favoritesByVenue = favorites.ToDictionary(f => f.VenueId, f => f.Count);
        var offersByVenue = offers.ToLookup(o => o.VenueId);
        return list.Select(v => new VenueCandidate(
            v.Id, v.Name, v.Slug, v.City, v.Area, v.Latitude, v.Longitude, v.Facilities, v.Photos,
            pitchesByVenue[v.Id].ToList(),
            rulesByVenue[v.Id].Select(r => (r.PitchId, r.Amount ?? 0m)).ToList(),
            rulesByVenue[v.Id].FirstOrDefault()?.Currency ?? Money.DefaultCurrency,
            favoritesByVenue.GetValueOrDefault(v.Id),
            offersByVenue[v.Id].ToList(),
            ratings.TryGetValue(v.Id, out var rating) ? rating.Average : null,
            ratings.TryGetValue(v.Id, out var counted) ? counted.Count : 0)).ToList();
    }
}
