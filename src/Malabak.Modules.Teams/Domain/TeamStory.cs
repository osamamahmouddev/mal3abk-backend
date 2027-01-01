using Malabak.SharedKernel;

namespace Malabak.Modules.Teams.Domain;

public sealed class TeamStory : Entity<Guid>
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromHours(24);

    private TeamStory()
    {
    }

    public Guid TeamId { get; private set; }
    public Guid MediaId { get; private set; }
    public Guid CreatedByPlayerId { get; private set; }
    public DateTime ExpiresAtUtc { get; private set; }

    public static TeamStory Create(Guid teamId, Guid mediaId, Guid createdByPlayerId, DateTime createdAtUtc)
    {
        return new TeamStory
        {
            Id = Guid.CreateVersion7(),
            TeamId = teamId,
            MediaId = mediaId,
            CreatedByPlayerId = createdByPlayerId,
            CreatedAtUtc = createdAtUtc,
            ExpiresAtUtc = createdAtUtc + Lifetime
        };
    }

    public bool IsActiveAt(DateTime nowUtc) => ExpiresAtUtc > nowUtc && !IsDeleted;

    public void Remove(DateTime removedAtUtc) => SoftDelete(removedAtUtc);
}
