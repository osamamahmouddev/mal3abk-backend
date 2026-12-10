using Hangfire;
using Malabak.Modules.Community.Domain;
using Malabak.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Malabak.Modules.Community.Infrastructure.Jobs;

public sealed class ChatMessageRetentionJob
{
    public const string RecurringJobId = "community-chat-message-retention-job";
    public const string CronSchedule = "15 3 * * *"; // Daily at 03:15 UTC

    private readonly CommunityDbContext _dbContext;
    private readonly ChatOptions _options;
    private readonly IClock _clock;
    private readonly ILogger<ChatMessageRetentionJob> _logger;

    public ChatMessageRetentionJob(
        CommunityDbContext dbContext,
        ChatOptions options,
        IClock clock,
        ILogger<ChatMessageRetentionJob> logger)
    {
        _dbContext = dbContext;
        _options = options;
        _clock = clock;
        _logger = logger;
    }

    [Queue("low")]
    [DisableConcurrentExecution(timeoutInSeconds: 300)]
    public async Task ExecuteAsync(CancellationToken cancellationToken = default)
    {
        var cutoffUtc = _clock.UtcNow.AddDays(-_options.RetentionDays);
        var ids = await _dbContext.ChatMessages
            .IgnoreQueryFilters()
            .Where(message => message.CreatedAtUtc < cutoffUtc)
            .OrderBy(message => message.CreatedAtUtc)
            .ThenBy(message => message.Id)
            .Select(message => message.Id)
            .Take(_options.RetentionBatchSize)
            .ToListAsync(cancellationToken);

        if (ids.Count == 0)
        {
            return;
        }

        var messages = await _dbContext.ChatMessages
            .IgnoreQueryFilters()
            .Where(message => ids.Contains(message.Id))
            .ToListAsync(cancellationToken);

        _dbContext.HardDelete(messages);
        await _dbContext.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Permanently deleted {Count} chat messages older than {RetentionDays} days",
            messages.Count,
            _options.RetentionDays);
    }
}
