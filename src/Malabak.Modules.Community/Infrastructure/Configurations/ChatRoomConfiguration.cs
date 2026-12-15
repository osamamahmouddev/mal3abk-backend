using Malabak.Modules.Community.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Malabak.Modules.Community.Infrastructure.Configurations;

public sealed class ChatRoomConfiguration : IEntityTypeConfiguration<ChatRoom>
{
    public void Configure(EntityTypeBuilder<ChatRoom> builder)
    {
        builder.ToTable("chat_rooms");
        builder.HasKey(room => room.Id);
        builder.Property(room => room.Type).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(room => room.IsActive).IsRequired();
        builder.HasIndex(room => room.Type)
            .IsUnique()
            .HasFilter("\"Type\" = 'Global'");
        builder.HasIndex(room => room.TeamId)
            .IsUnique()
            .HasFilter("\"Type\" = 'Team' AND \"TeamId\" IS NOT NULL");
        builder.HasIndex(room => new { room.Type, room.TeamId, room.OtherTeamId })
            .IsUnique()
            .HasFilter("\"Type\" = 'TeamDirect'");
    }
}
