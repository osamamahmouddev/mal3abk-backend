using Malabak.Modules.Community.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Malabak.Modules.Community.Infrastructure.Configurations;

public sealed class ChatRoomReadStateConfiguration : IEntityTypeConfiguration<ChatRoomReadState>
{
    public void Configure(EntityTypeBuilder<ChatRoomReadState> builder)
    {
        builder.ToTable("chat_room_read_states");
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => new { x.RoomId, x.UserId }).IsUnique();
        builder.HasIndex(x => new { x.UserId, x.LastReadAtUtc });
    }
}
