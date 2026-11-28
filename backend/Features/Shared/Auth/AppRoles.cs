using ShopManagement.Api.Domain;

namespace ShopManagement.Api.Features.Shared.Auth;

// Role groups for [Authorize(Roles = ...)]; "Cashier" is shown as "Seller" in the UI
public static class AppRoles
{
    public const string Admin = Role.Admin;
    public const string ManagerOrAdmin = Role.Admin + "," + Role.Manager;
}
