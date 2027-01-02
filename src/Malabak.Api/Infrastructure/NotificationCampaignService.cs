using Malabak.Modules.Notifications.Application.Campaigns;
using Microsoft.EntityFrameworkCore;

namespace Malabak.Api.Infrastructure;

public sealed class NotificationCampaignService(IServiceScopeFactory scopes, ILogger<NotificationCampaignService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(5));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                using var scope = scopes.CreateScope();
                await scope.ServiceProvider.GetRequiredService<DefaultCampaignSeeder>().SeedAsync(stoppingToken);
                await scope.ServiceProvider.GetRequiredService<CampaignWorker>().ScheduleAsync(stoppingToken);
                await scope.ServiceProvider.GetRequiredService<CampaignWorker>().ProcessAsync(stoppingToken);
            }
            catch (DbUpdateConcurrencyException) { /* Another worker or admin won; retry in a new scope. */ }
            catch (DbUpdateException ex) { logger.LogWarning(ex, "Campaign database conflict; retrying next cycle"); }
            catch (Exception ex) when (ex is not OperationCanceledException) { logger.LogError(ex, "Campaign scheduler cycle failed"); }
        }
    }
}
