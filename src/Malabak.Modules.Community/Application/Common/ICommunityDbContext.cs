using Malabak.Modules.Community.Domain;
using Microsoft.EntityFrameworkCore;

namespace Malabak.Modules.Community.Application.Common;

public interface ICommunityDbContext
{
    DbSet<ChatRoom> ChatRooms { get; }
    DbSet<ChatMessage> ChatMessages { get; }
    DbSet<ChatMessageMention> ChatMessageMentions { get; }
    DbSet<ChatMute> ChatMutes { get; }
    DbSet<ChatMessageReaction> ChatMessageReactions { get; }
    DbSet<ChatRoomReadState> ChatRoomReadStates { get; }
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
