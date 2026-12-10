using Malabak.Modules.Community.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Malabak.Modules.Community.Infrastructure.Configurations;

public sealed class ChatMessageConfiguration : IEntityTypeConfiguration<ChatMessage>
{
    public void Configure(EntityTypeBuilder<ChatMessage> builder)
    {
        builder.ToTable("chat_messages");
        builder.HasKey(message => message.Id);
        builder.Property(message => message.RoomId).IsRequired();
        builder.Property(message => message.ReplyToMessageId);
        builder.Property(message => message.SenderUserId).IsRequired();
        builder.Property(message => message.Body).HasMaxLength(ChatMessage.MaxBodyLength).IsRequired();
        builder.Property(message => message.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(message => message.RowVersion)
            .IsRowVersion();
        builder.HasIndex(message => new { message.RoomId, message.CreatedAtUtc, message.Id });
        builder.HasIndex(message => message.CreatedAtUtc);
        builder.HasIndex(message => new { message.SenderUserId, message.CreatedAtUtc });
    }
}
