namespace Malabak.Modules.Teams.Application.Teams.Following.GetMyFollowedTeams;

public sealed record TeamFollowedDto(
    Guid Id,
    string Name,
    string? LogoUrl,
    string City,
    int MatchesAgainst);
