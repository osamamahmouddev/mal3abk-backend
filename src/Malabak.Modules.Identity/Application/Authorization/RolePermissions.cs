using Malabak.Modules.Identity.Domain;
using Malabak.SharedKernel.Authorization;

namespace Malabak.Modules.Identity.Application.Authorization;

/// <summary>
/// Maps platform roles to platform permissions (least privilege). Venue-scoped permissions are never
/// granted by role alone — a VenueOwner/VenueStaff still needs a relationship with the specific venue.
/// </summary>
public static class RolePermissions
{
    private static readonly IReadOnlyDictionary<string, IReadOnlyCollection<string>> _map =
        new Dictionary<string, IReadOnlyCollection<string>>(StringComparer.OrdinalIgnoreCase)
        {
            [UserRole.Player] = [Permissions.ProfileManage, Permissions.BookingsCreate, Permissions.TeamsParticipate],
            // Venue owners and staff are also players in the mobile app; keep venue management separate
            // while allowing them to join teams and use the community features.
            [UserRole.VenueOwner] = [Permissions.ProfileManage, Permissions.VenuesManage, Permissions.TeamsParticipate],
            [UserRole.VenueStaff] = [Permissions.ProfileManage, Permissions.VenuesManage, Permissions.TeamsParticipate],
            [UserRole.Admin] =
            [
                Permissions.ProfileManage,
                Permissions.AdminUsersView,
                Permissions.AdminUsersManage,
                Permissions.AdminAccountsManage,
                Permissions.AdminImpersonate,
                Permissions.AdminVenuesApprove,
                Permissions.AdminBookingsView,
                Permissions.AdminDisputesResolve,
                Permissions.AdminChatModerate,
                Permissions.AdminSettingsManage,
                Permissions.AdminPaymentsManage,
                Permissions.AuditLogView,
                Permissions.SupportTicketsManage,
                Permissions.SubscriptionsManage,
                Permissions.InvoicesView,
                Permissions.AdminMarketingView,
                Permissions.AdminMarketingManage,
                Permissions.AdminDepositsReview
            ],
            [UserRole.SuperAdmin] =
            [
                Permissions.ProfileManage,
                Permissions.AdminUsersView,
                Permissions.AdminUsersManage,
                Permissions.AdminMalabakMemberVerificationManage,
                Permissions.AdminAccountsManage,
                Permissions.AdminImpersonate,
                Permissions.AdminVenuesApprove,
                Permissions.AdminBookingsView,
                Permissions.AdminDisputesResolve,
                Permissions.AdminChatModerate,
                Permissions.AdminSettingsManage,
                Permissions.AdminPaymentsManage,
                Permissions.AuditLogView,
                Permissions.SupportTicketsManage,
                Permissions.SubscriptionsManage,
                Permissions.InvoicesView,
                Permissions.AdminMarketingView,
                Permissions.AdminMarketingManage,
                Permissions.AdminDepositsReview
            ],
            [UserRole.SupportAgent] =
            [
                Permissions.ProfileManage,
                Permissions.SupportTicketsManage,
                Permissions.AdminUsersView,
                Permissions.AdminImpersonate,
                Permissions.AdminBookingsView
            ],
            [UserRole.Finance] =
            [
                Permissions.ProfileManage,
                Permissions.AdminBookingsView,
                Permissions.AdminPaymentsManage,
                Permissions.AdminDepositsReview,
                Permissions.SubscriptionsManage,
                Permissions.InvoicesView
            ],
            [UserRole.VenueSales] =
            [
                Permissions.ProfileManage,
                Permissions.AdminUsersView,
                Permissions.AdminVenuesApprove,
                Permissions.AdminBookingsView,
                Permissions.AdminDepositsReview
            ],
            [UserRole.Marketing] =
            [
                Permissions.ProfileManage,
                Permissions.AdminUsersView,
                Permissions.AdminMarketingView,
                Permissions.AdminMarketingManage
            ]
        };

    /// <summary>The full role → permissions catalog (admin roles screen, TASK-713).</summary>
    public static IReadOnlyDictionary<string, IReadOnlyCollection<string>> Catalog => _map;

    public static IReadOnlySet<string> For(IEnumerable<string> roles)
    {
        ArgumentNullException.ThrowIfNull(roles);

        var permissions = new HashSet<string>(StringComparer.Ordinal);
        foreach (var role in roles)
        {
            if (_map.TryGetValue(role, out var granted))
            {
                permissions.UnionWith(granted);
            }
        }

        return permissions;
    }
}
