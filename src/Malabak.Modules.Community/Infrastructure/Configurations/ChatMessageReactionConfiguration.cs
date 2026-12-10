using Malabak.Modules.Community.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Malabak.Modules.Community.Infrastructure.Configurations;

public sealed class ChatMessageReactionConfiguration : IEntityTypeConfiguration<ChatMessageReaction>
{
    public void Configure(EntityTypeBuilder<ChatMessageReaction> builder)
    {
        builder.ToTable("chat_message_reactions");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Reaction).HasMaxLength(16).IsRequired();
        builder.HasIndex(x => new { x.MessageId, x.UserId }).IsUnique();
        builder.HasIndex(x => x.MessageId);
    }
}
