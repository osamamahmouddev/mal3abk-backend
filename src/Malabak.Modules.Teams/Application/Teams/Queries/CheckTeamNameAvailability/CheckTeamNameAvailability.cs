using Malabak.Modules.Teams.Application.Common;
using Malabak.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Malabak.Modules.Teams.Application.Teams.Queries.CheckTeamNameAvailability;

public sealed record CheckTeamNameAvailabilityQuery(string Name, string City)
    : IQuery<Result<TeamNameAvailabilityDto>>;

public sealed class CheckTeamNameAvailabilityHandler
    : IQueryHandler<CheckTeamNameAvailabilityQuery, Result<TeamNameAvailabilityDto>>
{
    private readonly ITeamsDbContext _db;

    public CheckTeamNameAvailabilityHandler(ITeamsDbContext db)
    {
        _db = db;
    }

    public async Task<Result<TeamNameAvailabilityDto>> HandleAsync(
        CheckTeamNameAvailabilityQuery query,
        CancellationToken cancellationToken = default)
    {
        var name = query.Name.Trim();
        var city = query.City.Trim();
        if (name.Length < 2 || city.Length == 0)
        {
            return Result.Success(new TeamNameAvailabilityDto(false, "Enter a team name and city first."));
        }

        var normalizedName = name.ToLower();
        var normalizedCity = city.ToLower();
        var taken = await _db.Teams.AnyAsync(
            team => team.SuspendedAtUtc == null &&
                team.Name.ToLower() == normalizedName &&
                team.City.ToLower() == normalizedCity,
            cancellationToken);

        return Result.Success(new TeamNameAvailabilityDto(
            !taken,
            taken ? "A team with this name already exists in this city." : null));
    }
}
