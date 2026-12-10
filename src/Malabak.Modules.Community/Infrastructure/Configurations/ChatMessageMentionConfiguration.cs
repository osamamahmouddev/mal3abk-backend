using Malabak.Modules.Community.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Malabak.Modules.Community.Infrastructure.Configurations;

public sealed class ChatMessageMentionConfiguration : IEntityTypeConfiguration<ChatMessageMention>
{
    public void Configure(EntityTypeBuilder<ChatMessageMention> builder)
    {
        builder.ToTable("chat_message_mentions");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Type).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.HasIndex(x => new { x.MessageId, x.TargetId, x.Type }).IsUnique();
        builder.HasIndex(x => x.TargetId);
    }
}
