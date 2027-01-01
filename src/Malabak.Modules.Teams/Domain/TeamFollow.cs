using Malabak.SharedKernel;

namespace Malabak.Modules.Teams.Domain;

public sealed class TeamFollow : Entity<Guid>
{
    private TeamFollow()
    {
    }

    public Guid SourceTeamId { get; private set; }
    public Guid TargetTeamId { get; private set; }

    public static Result<TeamFollow> Create(Guid sourceTeamId, Guid targetTeamId, DateTime createdAtUtc)
    {
        if (sourceTeamId == targetTeamId)
        {
            return Result.Failure<TeamFollow>(TeamErrors.CannotFollowSelf);
        }

        return Result.Success(new TeamFollow
        {
            Id = Guid.CreateVersion7(),
            SourceTeamId = sourceTeamId,
            TargetTeamId = targetTeamId,
            CreatedAtUtc = createdAtUtc
        });
    }
}
