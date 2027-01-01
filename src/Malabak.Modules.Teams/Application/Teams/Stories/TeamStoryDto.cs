namespace Malabak.Modules.Teams.Application.Teams.Stories;

public sealed record TeamStoryDto(
    Guid Id,
    Guid TeamId,
    string TeamName,
    string? TeamLogoUrl,
    Guid MediaId,
    string MediaUrl,
    DateTime CreatedAtUtc,
    DateTime ExpiresAtUtc);
