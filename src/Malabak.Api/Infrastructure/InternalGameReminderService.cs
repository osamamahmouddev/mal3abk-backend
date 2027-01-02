using Malabak.Modules.Matches.Infrastructure;
using Malabak.Modules.Matches.Domain;
using Malabak.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Malabak.Api.Infrastructure;

/// <summary>Bounded batches; reminder intent and domain event commit together in the Matches outbox.</summary>
public sealed class InternalGameReminderService(IServiceScopeFactory scopeFactory, ILogger<InternalGameReminderService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                using var scope = scopeFactory.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<MatchesDbContext>();
                var now = scope.ServiceProvider.GetRequiredService<IClock>().UtcNow;
                var games = await db.InternalGames.Where(x =>
                        (x.Status == InternalGameStatus.Open || x.Status == InternalGameStatus.Finalized) &&
                        x.ReminderSentAtUtc == null && x.ResponseDeadlineUtc > now && x.ResponseDeadlineUtc <= now.AddMinutes(30))
                    .OrderBy(x => x.ResponseDeadlineUtc).Take(50).ToListAsync(stoppingToken);
                foreach (var game in games) game.SendReminder(now);
                await db.SaveChangesAsync(stoppingToken);
            }
            catch (DbUpdateConcurrencyException) { /* Another instance or player won; retry the next cycle. */ }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Internal game reminder cycle failed");
            }
        }
    }
}
