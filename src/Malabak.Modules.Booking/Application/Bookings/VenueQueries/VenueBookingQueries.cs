using Malabak.Modules.Booking.Application.Abstractions;
using Malabak.Modules.Booking.Application.Bookings.PlayerQueries;
using Malabak.Modules.Booking.Domain;
using Malabak.SharedKernel;
using Malabak.SharedKernel.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Malabak.Modules.Booking.Application.Bookings.VenueQueries;

public sealed record VenueBookingItemDto(
    Guid Id,
    string Reference,
    Guid PitchId,
    DateTime StartUtc,
    DateTime EndUtc,
    decimal TotalPrice,
    decimal DepositAmount,
    string Currency,
    BookingStatus Status,
    string? CustomerName,
    string? CustomerPhone,
    DateTime CreatedAtUtc,
    bool IsManual = false,
    decimal PlatformCommission = 0m,
    decimal VenueNetAmount = 0m,
    decimal OnlinePaidAmount = 0m,
    decimal VenuePayAmount = 0m,
    bool IsCommissionPaid = false);

public sealed record VenueBookingDetailDto(
    Guid Id,
    string Reference,
    Guid VenueId,
    Guid PitchId,
    Guid PlayerId,
    DateTime StartUtc,
    DateTime EndUtc,
    decimal TotalPrice,
    decimal DepositAmount,
    string Currency,
    BookingStatus Status,
    DateTime? HoldExpiresAtUtc,
    string? CustomerName,
    string? CustomerPhone,
    string? Notes,
    IReadOnlyList<VenueProofItemDto> Proofs,
    IReadOnlyList<PlayerStatusHistoryDto> StatusHistory,
    DateTime CreatedAtUtc,
    string? PitchName = null,
    decimal PlatformCommission = 0m,
    decimal VenueNetAmount = 0m,
    decimal OnlinePaidAmount = 0m,
    decimal VenuePayAmount = 0m,
    bool IsCommissionPaid = false,
    bool IsManual = false,
    bool CanReviewDeposit = false);

/// <summary>A payment proof as venue staff review it. The storage key is internal and never exposed; the image is fetched through <see cref="DownloadUrl"/>, a short-lived signed link the API adds.</summary>
public sealed record VenueProofItemDto(
    Guid Id,
    Guid? MediaId,
    string OriginalFileName,
    string ContentType,
    long FileSizeBytes,
    string Sha256Hash,
    bool? IsApproved,
    string? RejectionReason,
    bool IsScanClean,
    DateTime UploadedAtUtc,
    string? DownloadUrl = null);

public sealed record CalendarSlotDto(
    Guid Id,
    Guid PitchId,
    DateTime StartUtc,
    DateTime EndUtc,
    string Status,
    string? CustomerName,
    string BookingReference,
    bool IsManual,
    string? Reason = null,
    string? CustomerPhone = null,
    decimal DepositAmount = 0m,
    bool IsTentative = false);

public sealed record GetVenueBookingsQuery(
    Guid VenueId,
    BookingStatus? Status,
    DateTime? StartDateUtc,
    DateTime? EndDateUtc,
    Guid? PitchId,
    string? Search,
    int Page = 1,
    int PageSize = 20,
    IReadOnlyList<BookingStatus>? Statuses = null,
    string? Sort = null,
    bool? IsManual = null
) : IQuery<Result<PagedList<VenueBookingItemDto>>>;

public sealed record GetVenuePendingBookingsQuery(
    Guid VenueId
) : IQuery<Result<IReadOnlyList<VenueBookingItemDto>>>;

public sealed record GetVenueBookingDetailQuery(
    Guid VenueId,
    Guid BookingId
) : IQuery<Result<VenueBookingDetailDto>>;

public sealed record GetVenueCalendarQuery(
    Guid VenueId,
    DateTime RangeStartUtc,
    DateTime RangeEndUtc,
    Guid? PitchId
) : IQuery<Result<IReadOnlyList<CalendarSlotDto>>>;

public sealed class VenueBookingQueriesHandler :
    IQueryHandler<GetVenueBookingsQuery, Result<PagedList<VenueBookingItemDto>>>,
    IQueryHandler<GetVenuePendingBookingsQuery, Result<IReadOnlyList<VenueBookingItemDto>>>,
    IQueryHandler<GetVenueBookingDetailQuery, Result<VenueBookingDetailDto>>,
    IQueryHandler<GetVenueCalendarQuery, Result<IReadOnlyList<CalendarSlotDto>>>
{
    /// <summary>The longest span one calendar request may cover (a month view plus the days around it).</summary>
    public const int MaxCalendarDays = 45;

    /// <summary>Sort keys the reservations table may ask for; anything else falls back to newest start first.</summary>
    public static readonly IReadOnlySet<string> SortKeys = new HashSet<string>(StringComparer.Ordinal) { "start_desc", "start_asc", "created_desc", "price_desc" };

    private readonly IBookingDbContext _dbContext;
    private readonly IVenueDirectory _venues;
    private readonly IUserAccountsContract _users;

    public VenueBookingQueriesHandler(IBookingDbContext dbContext, IVenueDirectory venues, IUserAccountsContract users)
    {
        _dbContext = dbContext;
        _venues = venues;
        _users = users;
    }

    public async Task<Result<PagedList<VenueBookingItemDto>>> HandleAsync(
        GetVenueBookingsQuery query,
        CancellationToken cancellationToken = default)
    {
        var baseQuery = _dbContext.Bookings.AsNoTracking()
            .Where(b => b.VenueId == query.VenueId && !b.IsDeleted);

        if (query.Status.HasValue)
        {
            baseQuery = baseQuery.Where(b => b.Status == query.Status.Value);
        }

        if (query.Statuses is { Count: > 0 } statuses)
        {
            baseQuery = baseQuery.Where(b => statuses.Contains(b.Status));
        }

        if (query.StartDateUtc.HasValue)
        {
            baseQuery = baseQuery.Where(b => b.StartUtc >= query.StartDateUtc.Value);
        }

        if (query.EndDateUtc.HasValue)
        {
            baseQuery = baseQuery.Where(b => b.StartUtc <= query.EndDateUtc.Value);
        }

        if (query.PitchId.HasValue && query.PitchId.Value != Guid.Empty)
        {
            baseQuery = baseQuery.Where(b => b.PitchId == query.PitchId.Value);
        }

        // true: only bookings the venue entered by hand (phone / walk-in); false: only those made in the app.
        if (query.IsManual.HasValue)
        {
            baseQuery = baseQuery.Where(b => b.IsManualBooking == query.IsManual.Value);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var search = query.Search.Trim().ToUpperInvariant();
            baseQuery = baseQuery.Where(b =>
                b.BookingReference.Contains(search) ||
                (b.CustomerName != null && b.CustomerName.ToUpper().Contains(search)) ||
                (b.CustomerPhone != null && b.CustomerPhone.Contains(query.Search.Trim())));
        }

        var totalCount = await baseQuery.CountAsync(cancellationToken);
        var page = query.Page < 1 ? 1 : query.Page;
        var pageSize = query.PageSize is < 1 or > 100 ? 20 : query.PageSize;

        var ordered = query.Sort switch
        {
            "start_asc" => baseQuery.OrderBy(b => b.StartUtc),
            "created_desc" => baseQuery.OrderByDescending(b => b.CreatedAtUtc),
            "price_desc" => baseQuery.OrderByDescending(b => b.TotalPrice.Amount).ThenByDescending(b => b.StartUtc),
            _ => baseQuery.OrderByDescending(b => b.StartUtc)
        };

        var rows = await ordered
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(b => new ItemRow(
                new VenueBookingItemDto(
                    b.Id,
                    b.BookingReference,
                    b.PitchId,
                    b.StartUtc,
                    b.EndUtc,
                    b.TotalPrice.Amount,
                    b.DepositAmount.Amount,
                    b.TotalPrice.Currency,
                    b.Status,
                    b.CustomerName,
                    b.CustomerPhone,
                    b.CreatedAtUtc,
                    b.IsManualBooking,
                    b.PlatformCommission.Amount,
                    b.VenueNetAmount.Amount,
                    b.OnlinePaidAmount.Amount,
                    b.VenuePayAmount.Amount,
                    b.IsCommissionPaid),
                b.PlayerId))
            .ToListAsync(cancellationToken);

        return Result.Success(new PagedList<VenueBookingItemDto>(await WithPlayerNamesAsync(rows, cancellationToken), totalCount, page, pageSize));
    }

    public async Task<Result<IReadOnlyList<VenueBookingItemDto>>> HandleAsync(
        GetVenuePendingBookingsQuery query,
        CancellationToken cancellationToken = default)
    {
        var items = await _dbContext.Bookings.AsNoTracking()
            .Where(b => b.VenueId == query.VenueId
                     && (b.Status == BookingStatus.ProofSubmitted || b.Status == BookingStatus.UnderReview || b.Status == BookingStatus.PendingDeposit)
                     && !b.IsDeleted)
            .OrderBy(b => b.HoldExpiresAtUtc)
            .Select(b => new ItemRow(
                new VenueBookingItemDto(
                    b.Id,
                    b.BookingReference,
                    b.PitchId,
                    b.StartUtc,
                    b.EndUtc,
                    b.TotalPrice.Amount,
                    b.DepositAmount.Amount,
                    b.TotalPrice.Currency,
                    b.Status,
                    b.CustomerName,
                    b.CustomerPhone,
                    b.CreatedAtUtc,
                    b.IsManualBooking,
                    b.PlatformCommission.Amount,
                    b.VenueNetAmount.Amount,
                    b.OnlinePaidAmount.Amount,
                    b.VenuePayAmount.Amount,
                    b.IsCommissionPaid),
                b.PlayerId))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<VenueBookingItemDto>>(await WithPlayerNamesAsync(items, cancellationToken));
    }

    public async Task<Result<VenueBookingDetailDto>> HandleAsync(
        GetVenueBookingDetailQuery query,
        CancellationToken cancellationToken = default)
    {
        var booking = await _dbContext.Bookings.AsNoTracking()
            .Include(b => b.Proofs)
            .Include(b => b.History)
            .FirstOrDefaultAsync(b => b.Id == query.BookingId && b.VenueId == query.VenueId && !b.IsDeleted, cancellationToken);

        if (booking is null)
        {
            return Result.Failure<VenueBookingDetailDto>(BookingErrors.NotFound);
        }

        var proofs = booking.Proofs
            .OrderByDescending(p => p.UploadedAtUtc)
            .Select(p => new VenueProofItemDto(
                p.Id,
                p.MediaId,
                p.OriginalFileName,
                p.ContentType,
                p.FileSizeBytes,
                p.Sha256Hash,
                p.IsApproved,
                p.RejectionReason,
                p.IsScanClean,
                p.UploadedAtUtc))
            .ToList();

        var history = booking.History
            .OrderBy(h => h.ChangedAtUtc)
            .Select(h => new PlayerStatusHistoryDto(
                h.Status,
                h.ChangedBy,
                h.Reason,
                h.ChangedAtUtc))
            .ToList();

        // Resolve the display name server-side so the details drawer does not depend on
        // the dashboard's cached pitch list or expose the internal pitch id as a label.
        var pitchNames = await _venues.GetPitchNamesAsync([booking.PitchId], cancellationToken);

        var dto = new VenueBookingDetailDto(
            booking.Id,
            booking.BookingReference,
            booking.VenueId,
            booking.PitchId,
            booking.PlayerId,
            booking.StartUtc,
            booking.EndUtc,
            booking.TotalPrice.Amount,
            booking.DepositAmount.Amount,
            booking.TotalPrice.Currency,
            booking.Status,
            booking.HoldExpiresAtUtc,
            booking.CustomerName,
            booking.CustomerPhone,
            booking.Notes,
            proofs,
            history,
            booking.CreatedAtUtc,
            pitchNames.GetValueOrDefault(booking.PitchId),
            booking.PlatformCommission.Amount,
            booking.VenueNetAmount.Amount,
            booking.OnlinePaidAmount.Amount,
            booking.VenuePayAmount.Amount,
            booking.IsCommissionPaid,
            booking.IsManualBooking,
            booking.Status is BookingStatus.ProofSubmitted or BookingStatus.UnderReview);

        return Result.Success(dto);
    }

    public async Task<Result<IReadOnlyList<CalendarSlotDto>>> HandleAsync(
        GetVenueCalendarQuery query,
        CancellationToken cancellationToken = default)
    {
        if (query.RangeEndUtc <= query.RangeStartUtc || (query.RangeEndUtc - query.RangeStartUtc).TotalDays > MaxCalendarDays)
        {
            return Result.Failure<IReadOnlyList<CalendarSlotDto>>(Error.Validation(
                "Calendar.InvalidRange", $"The calendar range must end after it starts and cover at most {MaxCalendarDays} days."));
        }

        var activeStatuses = new[]
        {
            BookingStatus.PendingDeposit,
            BookingStatus.ProofSubmitted,
            BookingStatus.UnderReview,
            BookingStatus.Confirmed
        };

        var bookingsQuery = _dbContext.Bookings.AsNoTracking()
            .Where(b => b.VenueId == query.VenueId
                     && activeStatuses.Contains(b.Status)
                     && b.StartUtc < query.RangeEndUtc
                     && b.EndUtc > query.RangeStartUtc
                     && !b.IsDeleted);

        if (query.PitchId.HasValue && query.PitchId.Value != Guid.Empty)
        {
            bookingsQuery = bookingsQuery.Where(b => b.PitchId == query.PitchId.Value);
        }

        var rows = await bookingsQuery
            .Select(b => new
            {
                Slot = new CalendarSlotDto(
                    b.Id,
                    b.PitchId,
                    b.StartUtc,
                    b.EndUtc,
                    b.Status.ToString(),
                    b.CustomerName,
                    b.BookingReference,
                    b.IsManualBooking,
                    null,
                    b.IsManualBooking ? b.CustomerPhone : null,
                    b.DepositAmount.Amount,
                    // Entered by the venue as taken but not confirmed yet: no deposit asked, held until it is confirmed.
                    b.IsManualBooking && b.Status == BookingStatus.PendingDeposit && b.DepositAmount.Amount == 0),
                b.PlayerId,
            })
            .ToListAsync(cancellationToken);

        // App bookings carry no typed name: show the player's account name so the venue knows who booked.
        var players = rows.Where(r => !r.Slot.IsManual && string.IsNullOrWhiteSpace(r.Slot.CustomerName)).Select(r => r.PlayerId).Distinct().ToList();
        var names = players.Count == 0 ? new Dictionary<Guid, string>() : await _users.GetFullNamesAsync(players, cancellationToken);
        var bookings = rows
            .Select(r => !r.Slot.IsManual && string.IsNullOrWhiteSpace(r.Slot.CustomerName) && names.TryGetValue(r.PlayerId, out var name)
                ? r.Slot with { CustomerName = name }
                : r.Slot)
            .ToList();

        // Closed periods share the grid, so the manager sees why a slot cannot be sold.
        var blocked = await _venues.GetBlockedPeriodsAsync(query.VenueId, query.RangeStartUtc, query.RangeEndUtc, query.PitchId, cancellationToken);
        var slots = bookings
            .Concat(blocked.Select(b => new CalendarSlotDto(b.Id, b.PitchId, b.StartUtc, b.EndUtc, "Blocked", null, string.Empty, false, b.Reason)))
            .OrderBy(s => s.StartUtc)
            .ToList();

        return Result.Success<IReadOnlyList<CalendarSlotDto>>(slots);
    }

    /// <summary>Online bookings carry no typed name; show the player's account name instead (manual bookings keep theirs).</summary>
    private async Task<IReadOnlyList<VenueBookingItemDto>> WithPlayerNamesAsync(List<ItemRow> rows, CancellationToken cancellationToken)
    {
        var players = rows.Where(r => !r.Item.IsManual && string.IsNullOrWhiteSpace(r.Item.CustomerName)).Select(r => r.PlayerId).Distinct().ToList();
        var names = players.Count == 0 ? new Dictionary<Guid, string>() : await _users.GetFullNamesAsync(players, cancellationToken);
        return rows
            .Select(r => !r.Item.IsManual && string.IsNullOrWhiteSpace(r.Item.CustomerName) && names.TryGetValue(r.PlayerId, out var name)
                ? r.Item with { CustomerName = name }
                : r.Item)
            .ToList();
    }

    private sealed record ItemRow(VenueBookingItemDto Item, Guid PlayerId);
}
