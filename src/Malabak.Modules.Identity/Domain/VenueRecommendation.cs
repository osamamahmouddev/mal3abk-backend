namespace Malabak.Modules.Identity.Domain;

public enum VenueRecommendationStatus
{
    New = 0,
    Contacted = 1,
    AddedToPlatform = 2,
    NotInterested = 3
}

/// <summary>A venue a visitor wants Malabak to contact and invite to the platform.</summary>
public sealed class VenueRecommendation
{
    public const int MaxVenueNameLength = 160;
    public const int MaxOwnerNameLength = 120;
    public const int MaxLocationDescriptionLength = 300;
    public const int MaxLocationUrlLength = 500;

    private VenueRecommendation()
    {
    }

    public Guid Id { get; private set; }
    public string VenueName { get; private set; } = string.Empty;
    public byte[]? OwnerNameEncrypted { get; private set; }
    public byte[] PhoneEncrypted { get; private set; } = [];
    public string? LocationDescription { get; private set; }
    public string? LocationUrl { get; private set; }
    public VenueRecommendationStatus Status { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }

    public static VenueRecommendation Create(
        Guid id,
        string venueName,
        byte[]? ownerNameEncrypted,
        byte[] phoneEncrypted,
        string? locationDescription,
        string? locationUrl,
        DateTime nowUtc) => new()
        {
            Id = id,
            VenueName = venueName.Trim(),
            OwnerNameEncrypted = ownerNameEncrypted,
            PhoneEncrypted = phoneEncrypted,
            LocationDescription = Clean(locationDescription),
            LocationUrl = Clean(locationUrl),
            Status = VenueRecommendationStatus.New,
            CreatedAtUtc = nowUtc,
            UpdatedAtUtc = nowUtc
        };

    public void SetStatus(VenueRecommendationStatus status, DateTime nowUtc)
    {
        Status = status;
        UpdatedAtUtc = nowUtc;
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
