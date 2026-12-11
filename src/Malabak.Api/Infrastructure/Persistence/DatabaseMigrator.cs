using Malabak.Api.Infrastructure.Media;
using Malabak.Api.Infrastructure.Security;
using Malabak.Modules.Audit.Infrastructure;
using Malabak.Modules.Booking.Infrastructure;
using Malabak.Modules.Community.Infrastructure;
using Malabak.Modules.Identity.Infrastructure;
using Malabak.Modules.Matches.Infrastructure;
using Malabak.Modules.Notifications.Infrastructure;
using Malabak.Modules.Teams.Infrastructure;
using Malabak.Modules.Venues.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Malabak.Api.Infrastructure.Persistence;

/// <summary>
/// The one list of module databases to migrate, shared by the <c>--migrate</c> release step and
/// <c>Database:MigrateOnStartup</c> so a new module can't be added to one and forgotten in the other.
/// </summary>
public static class DatabaseMigrator
{
    public static readonly IReadOnlyList<Type> Contexts =
    [
        typeof(IdentityDbContext),
        typeof(VenuesDbContext),
        typeof(BookingDbContext),
        typeof(TeamsDbContext),
        typeof(CommunityDbContext),
        typeof(MatchesDbContext),
        typeof(MediaDbContext),
        typeof(NotificationsDbContext),
        typeof(SecurityDbContext),
        typeof(AuditDbContext),
        typeof(Platform.PlatformDbContext),
        typeof(Malabak.Modules.Subscriptions.Infrastructure.SubscriptionsDbContext),
        typeof(Malabak.Modules.Support.Infrastructure.SupportDbContext),
        typeof(Malabak.Modules.Payments.Infrastructure.PaymentsDbContext),
    ];

    public static async Task MigrateAllAsync(IServiceProvider services, CancellationToken cancellationToken = default)
    {
        foreach (var contextType in Contexts)
        {
            var context = (DbContext)services.GetRequiredService(contextType);
            await context.Database.MigrateAsync(cancellationToken);
        }
    }

    public static async Task ResetAndMigrateAllAsync(IServiceProvider services, CancellationToken cancellationToken = default)
    {
        var identityContext = services.GetRequiredService<IdentityDbContext>();
        await identityContext.Database.ExecuteSqlRawAsync(@"
            DO $$
            DECLARE
                s text;
            BEGIN
                FOR s IN (SELECT nspname FROM pg_namespace WHERE nspname NOT IN ('pg_catalog', 'information_schema', 'pg_toast', 'public')) LOOP
                    EXECUTE 'DROP SCHEMA IF EXISTS ' || quote_ident(s) || ' CASCADE';
                END LOOP;
            END $$;
            DROP TABLE IF EXISTS public.""__EFMigrationsHistory"" CASCADE;
        ", cancellationToken);

        await MigrateAllAsync(services, cancellationToken);
    }
}
