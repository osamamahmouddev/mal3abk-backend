using Malabak.Modules.Matches.Application.Matches.BookingWatch;

namespace Malabak.Api.Infrastructure;

/// <summary>
/// Runs <see cref="MatchBookingWatch"/> every few minutes in-process (the Hangfire jobs are off on the host), so unbooked
/// matches are reminded, flagged when their hour is taken, and called off at the deadline.
/// </summary>
public sealed class MatchBookingWatchService : BackgroundService
{
    private static readonly TimeSpan _interval = TimeSpan.FromMinutes(5);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<MatchBookingWatchService> _logger;

    public MatchBookingWatchService(IServiceScopeFactory scopeFactory, ILogger<MatchBookingWatchService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(_interval);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var result = await scope.ServiceProvider.GetRequiredService<MatchBookingWatch>().RunAsync(stoppingToken);
                if (result.Reminded + result.SlotsTaken + result.CancelledUnbooked > 0)
                {
                    _logger.LogInformation(
                        "Match booking watch: {Reminded} reminded, {SlotsTaken} hours taken, {Cancelled} called off unbooked",
                        result.Reminded, result.SlotsTaken, result.CancelledUnbooked);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "Match booking watch cycle failed");
            }
        }
    }
}
