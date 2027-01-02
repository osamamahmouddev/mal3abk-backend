namespace Malabak.Api.Infrastructure.Media;

public sealed class ExpiredTeamStoryMediaCleanupService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<ExpiredTeamStoryMediaCleanupService> _logger;

    public ExpiredTeamStoryMediaCleanupService(
        IServiceScopeFactory scopeFactory,
        ILogger<ExpiredTeamStoryMediaCleanupService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(30));
        do
        {
            try
            {
                await using var scope = _scopeFactory.CreateAsyncScope();
                var mediaService = scope.ServiceProvider.GetRequiredService<MediaService>();
                await mediaService.DeleteExpiredStoryMediaAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                _logger.LogError(exception, "Failed to delete expired team story media.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
