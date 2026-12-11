using Malabak.Modules.Community.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Malabak.Modules.Community.Infrastructure.Configurations;

public sealed class ChatBanConfiguration : IEntityTypeConfiguration<ChatBan>
{
    public void Configure(EntityTypeBuilder<ChatBan> builder)
    {
        builder.ToTable("chat_bans");
        builder.HasKey(ban => ban.Id);
        builder.Property(ban => ban.Reason).HasMaxLength(500).IsRequired();
        builder.HasIndex(ban => new { ban.UserId, ban.RoomId, ban.ExpiresAtUtc });
        builder.HasIndex(ban => ban.CreatedAtUtc);
    }
}
