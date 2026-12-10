namespace Malabak.Modules.Community;

public sealed class ChatOptions
{
    public const string SectionName = "Chat";

    public int RetentionDays { get; set; } = 15;
    public int RetentionBatchSize { get; set; } = 500;

    public void Validate()
    {
        if (RetentionDays is < 1 or > 31)
        {
            throw new InvalidOperationException("Chat:RetentionDays must be between 1 and 31 days.");
        }

        if (RetentionBatchSize is < 1 or > 10_000)
        {
            throw new InvalidOperationException("Chat:RetentionBatchSize must be between 1 and 10000.");
        }
    }
}
