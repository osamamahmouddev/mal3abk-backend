using Malabak.SharedKernel;

namespace Malabak.Modules.Community.Domain;

public sealed class ChatRoom : Entity<Guid>
{
    public ChatRoomType Type { get; private set; }
    public Guid? TeamId { get; private set; }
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
}
