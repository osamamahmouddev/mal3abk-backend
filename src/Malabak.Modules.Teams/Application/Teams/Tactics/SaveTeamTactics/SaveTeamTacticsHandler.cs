using System.Text.Json;
using Malabak.Modules.Teams.Application.Common;
using Malabak.Modules.Teams.Domain;
using Malabak.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Malabak.Modules.Teams.Application.Teams.Tactics.SaveTeamTactics;

public sealed class SaveTeamTacticsHandler : ICommandHandler<SaveTeamTacticsCommand, Result<TeamTacticsDto>>
{
    private readonly ITeamsDbContext _dbContext;
    private readonly IClock _clock;

    public SaveTeamTacticsHandler(ITeamsDbContext dbContext, IClock clock)
    {
        _dbContext = dbContext;
        _clock = clock;
    }

    public async Task<Result<TeamTacticsDto>> HandleAsync(
        SaveTeamTacticsCommand command,
        CancellationToken cancellationToken = default)
    {
        var team = await _dbContext.Teams
            .Include(t => t.Members)
            .FirstOrDefaultAsync(t => t.Id == command.TeamId, cancellationToken);

        if (team is null)
        {
            return Result.Failure<TeamTacticsDto>(TeamErrors.NotFound);
        }

        var slots = command.Slots;
        if (command.PlayersPerSide is not (5 or 7 or 11) ||
            slots.Count != command.PlayersPerSide ||
            slots.Any(id => id is { } value && value == Guid.Empty) ||
            slots.Where(id => id.HasValue).Distinct().Count() != slots.Count(id => id.HasValue))
        {
            return Result.Failure<TeamTacticsDto>(TeamErrors.InvalidTactics);
        }

        var activePlayerIds = team.Members
            .Where(member => member.IsActive)
            .Select(member => member.PlayerId)
            .ToHashSet();

        if (slots.Any(id => id.HasValue && !activePlayerIds.Contains(id.Value)))
        {
            return Result.Failure<TeamTacticsDto>(TeamErrors.TacticsPlayerNotMember);
        }

        var slotsJson = JsonSerializer.Serialize(slots);
        var updateResult = team.UpdateTactics(
            command.PlayersPerSide,
            command.FormationName,
            slotsJson,
            command.CallerPlayerId,
            _clock.UtcNow);

        if (!updateResult.IsSuccess)
        {
            return Result.Failure<TeamTacticsDto>(updateResult.Error);
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        return Result.Success(TeamMapper.ToTacticsDto(team)!);
    }
}
