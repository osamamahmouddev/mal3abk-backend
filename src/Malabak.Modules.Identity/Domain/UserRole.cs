namespace Malabak.Modules.Identity.Domain;

public static class UserRole
{
    public const string Player = "Player";
    public const string VenueOwner = "VenueOwner";
    public const string VenueStaff = "VenueStaff";
    public const string Admin = "Admin";
    public const string SuperAdmin = "SuperAdmin";
    public const string SupportAgent = "SupportAgent";
    public const string Finance = "Finance";
    public const string VenueSales = "VenueSales";
    public const string Marketing = "Marketing";

    public static readonly IReadOnlyCollection<string> All =
    [
        Player,
        VenueOwner,
        VenueStaff,
        Admin,
        SuperAdmin,
        SupportAgent,
        Finance,
        VenueSales,
        Marketing
    ];
}
