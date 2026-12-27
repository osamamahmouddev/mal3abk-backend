namespace Malabak.Modules.Matches.Application.InternalGames;

public sealed record InternalGamePage(IReadOnlyList<InternalGameDto> Items, int TotalCount, int Page, int PageSize);
