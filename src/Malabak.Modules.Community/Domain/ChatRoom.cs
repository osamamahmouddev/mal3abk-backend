using Malabak.SharedKernel;

namespace Malabak.Modules.Community.Domain;

public sealed class ChatRoom : Entity<Guid>
{
    public ChatRoomType Type { get; private set; }
    public Guid? TeamId { get; private set; }
    public Guid? OtherTeamId { get; private set; }
    public bool IsActive { get; private set; } = true;

    private ChatRoom()
    {
    }

    public static ChatRoom CreateGlobal(Guid id, DateTime nowUtc)
    {
        return new ChatRoom
        {
            Id = id,
            Type = ChatRoomType.Global,
            CreatedAtUtc = nowUtc
        };
    }

    public static ChatRoom CreateTeam(Guid id, Guid teamId, DateTime nowUtc)
    {
        if (teamId == Guid.Empty)
        {
            throw new ArgumentException("A team chat room requires a team id.", nameof(teamId));
        }

        return new ChatRoom
        {
            Id = id,
            Type = ChatRoomType.Team,
            TeamId = teamId,
            CreatedAtUtc = nowUtc
        };
    }

    public static ChatRoom CreateTeamDirect(Guid id, Guid firstTeamId, Guid secondTeamId, DateTime nowUtc)
    {
        if (firstTeamId == Guid.Empty || secondTeamId == Guid.Empty || firstTeamId == secondTeamId)
        {
            throw new ArgumentException("A direct team chat requires two different teams.");
        }

        var ordered = firstTeamId.CompareTo(secondTeamId) < 0
            ? (First: firstTeamId, Second: secondTeamId)
            : (First: secondTeamId, Second: firstTeamId);

        return new ChatRoom
        {
            Id = id,
            Type = ChatRoomType.TeamDirect,
            TeamId = ordered.First,
            OtherTeamId = ordered.Second,
            CreatedAtUtc = nowUtc
        };
    }
}
