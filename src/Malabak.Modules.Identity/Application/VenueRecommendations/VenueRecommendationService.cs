using Malabak.Modules.Identity.Application.Common;
using Malabak.Modules.Identity.Domain;
using Malabak.Modules.Identity.Infrastructure;
using Malabak.SharedKernel;
using Malabak.SharedKernel.Contracts;
using Malabak.SharedKernel.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Malabak.Modules.Identity.Application.VenueRecommendations;

public sealed record VenueRecommendationInput(
    string? VenueName,
    string? OwnerName,
    string? PhoneNumber,
    string? LocationDescription,
    string? LocationUrl);

public sealed record VenueRecommendationItem(
    Guid Id,
    string VenueName,
    string? OwnerName,
    string PhoneNumber,
    string? LocationDescription,
    string? LocationUrl,
    string Status,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc);

public sealed record VenueRecommendationPage(
    IReadOnlyList<VenueRecommendationItem> Items,
    int TotalCount,
    int Page,
    int PageSize);

public static class VenueRecommendationErrors
{
    public static readonly Error Invalid = Error.Validation("VenueRecommendation.Invalid", "اكتب اسم الملعب ورقم هاتف صحيح ومكانه أو رابط الخريطة.");
    public static readonly Error NotFound = Error.NotFound("VenueRecommendation.NotFound", "الترشيح غير موجود.");
    public static readonly Error ReasonRequired = Error.Validation("VenueRecommendation.ReasonRequired", "سبب تغيير الحالة مطلوب.");
}

/// <summary>Receives public venue leads and lets the venue team follow up without exposing encrypted contact fields at rest.</summary>
public sealed class VenueRecommendationService(
    IdentityDbContext dbContext,
    IPhoneNumberNormalizer phones,
    IFieldCipher cipher,
    IClock clock,
    IAuditLog audit,
    ILogger<VenueRecommendationService> _logger)
{
    private const string _tableName = "venue_recommendations";

    public async Task<Result<VenueRecommendationItem>> CreateAsync(VenueRecommendationInput input, CancellationToken cancellationToken = default)
    {
        var venueName = input.VenueName?.Trim();
        var ownerName = input.OwnerName?.Trim();
        var locationDescription = input.LocationDescription?.Trim();
        var locationUrl = input.LocationUrl?.Trim();
        var phone = phones.Normalize(input.PhoneNumber ?? string.Empty);

        if (string.IsNullOrWhiteSpace(venueName) || venueName.Length > VenueRecommendation.MaxVenueNameLength
            || (!string.IsNullOrWhiteSpace(ownerName) && ownerName.Length > VenueRecommendation.MaxOwnerNameLength)
            || (!string.IsNullOrWhiteSpace(locationDescription) && locationDescription.Length > VenueRecommendation.MaxLocationDescriptionLength)
            || (!string.IsNullOrWhiteSpace(locationUrl) && !ValidMapUrl(locationUrl))
            || (string.IsNullOrWhiteSpace(locationDescription) && string.IsNullOrWhiteSpace(locationUrl))
            || phone.IsFailure)
        {
            return Result.Failure<VenueRecommendationItem>(VenueRecommendationErrors.Invalid);
        }

        var id = Guid.CreateVersion7();
        var encryptedPhone = await cipher.EncryptAsync(phone.Value, Context(id, "phone"), cancellationToken);
        var encryptedOwnerName = string.IsNullOrWhiteSpace(ownerName)
            ? null
            : await cipher.EncryptAsync(ownerName, Context(id, "owner_name"), cancellationToken);
        var now = clock.UtcNow;
        var recommendation = VenueRecommendation.Create(id, venueName, encryptedOwnerName, encryptedPhone,
            locationDescription, locationUrl, now);

        dbContext.VenueRecommendations.Add(recommendation);
        await dbContext.SaveChangesAsync(cancellationToken);
        return Result.Success(new VenueRecommendationItem(id, venueName, ownerName, phone.Value,
            recommendation.LocationDescription, recommendation.LocationUrl, recommendation.Status.ToString(), now, now));
    }

    public async Task<Result<VenueRecommendationPage>> ListAsync(
        VenueRecommendationStatus? status, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var query = dbContext.VenueRecommendations.AsNoTracking();
        if (status.HasValue)
        {
            query = query.Where(recommendation => recommendation.Status == status.Value);
        }

        var total = await query.CountAsync(cancellationToken);
        var records = await query.OrderByDescending(recommendation => recommendation.CreatedAtUtc)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        var items = new List<VenueRecommendationItem>(records.Count);
        foreach (var record in records)
        {
            try
            {
                var phone = await cipher.DecryptAsync(record.PhoneEncrypted, Context(record.Id, "phone"), cancellationToken);
                var ownerName = record.OwnerNameEncrypted is null
                    ? null
                    : await cipher.DecryptAsync(record.OwnerNameEncrypted, Context(record.Id, "owner_name"), cancellationToken);
                items.Add(ToItem(record, phone, ownerName));
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                _logger.LogWarning(exception, "Could not decrypt a venue recommendation contact record {RecommendationId}", record.Id);
                items.Add(ToItem(record, "", null));
            }
        }

        return Result.Success(new VenueRecommendationPage(items, total, page, pageSize));
    }

    public async Task<Result<VenueRecommendationItem>> SetStatusAsync(
        Guid id,
        VenueRecommendationStatus status,
        string? reason,
        Guid adminId,
        CancellationToken cancellationToken = default)
    {
        if (!Enum.IsDefined(status)) return Result.Failure<VenueRecommendationItem>(VenueRecommendationErrors.Invalid);
        if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length < 5)
            return Result.Failure<VenueRecommendationItem>(VenueRecommendationErrors.ReasonRequired);

        var recommendation = await dbContext.VenueRecommendations.FirstOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (recommendation is null) return Result.Failure<VenueRecommendationItem>(VenueRecommendationErrors.NotFound);

        var previousStatus = recommendation.Status;
        recommendation.SetStatus(status, clock.UtcNow);
        await dbContext.SaveChangesAsync(cancellationToken);
        await audit.RecordAsync(new AuditEntry(
            "admin.venue_recommendation.status_changed",
            "VenueRecommendation",
            recommendation.Id.ToString("D"),
            adminId,
            AuditActorType.Admin,
            Before: new { Status = previousStatus.ToString() },
            After: new { Status = status.ToString() },
            Reason: reason.Trim()), cancellationToken);

        var phone = await cipher.DecryptAsync(recommendation.PhoneEncrypted, Context(recommendation.Id, "phone"), cancellationToken);
        var ownerName = recommendation.OwnerNameEncrypted is null
            ? null
            : await cipher.DecryptAsync(recommendation.OwnerNameEncrypted, Context(recommendation.Id, "owner_name"), cancellationToken);
        return Result.Success(ToItem(recommendation, phone, ownerName));
    }

    private static bool ValidMapUrl(string value) =>
        value.Length <= VenueRecommendation.MaxLocationUrlLength
        && Uri.TryCreate(value, UriKind.Absolute, out var uri)
        && uri.Scheme == Uri.UriSchemeHttps
        && !string.IsNullOrWhiteSpace(uri.Host);

    private static FieldEncryptionContext Context(Guid id, string column) => new(_tableName, column, id);

    private static VenueRecommendationItem ToItem(VenueRecommendation record, string phone, string? ownerName) =>
        new(record.Id, record.VenueName, ownerName, phone, record.LocationDescription, record.LocationUrl,
            record.Status.ToString(), record.CreatedAtUtc, record.UpdatedAtUtc);
}
