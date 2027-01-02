using Malabak.SharedKernel;

namespace Malabak.Modules.Teams.Application.Teams.Settings.UpdateTeamProfile;

public sealed record UpdateTeamProfileCommand(
    Guid TeamId,
    Guid CallerPlayerId,
    string Name,
    string? Description,
    string City,
    string Governorate,
    string? District,
    string? LogoUrl,
    bool UpdateLogo,
    string? TeamColor,
    bool IsPublic,
    bool IsRecruiting,
    bool IsOpenForChallenges) : ICommand<Result>;
