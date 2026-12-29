using eDhaq.Common.Constants;

namespace eDhaq.Web.Core.Services;

/// <summary>The page each role starts on after signing in.</summary>
public static class HomePage
{
    public static string For(Func<string, bool> isInRole)
    {
        if (isInRole(AppRoles.Administrator) || isInRole(AppRoles.Manager)) return "/Admin/Index";
        if (isInRole(AppRoles.PickupDriver) || isInRole(AppRoles.DeliveryDriver)) return "/Driver/Index";
        if (isInRole(AppRoles.LaundryStaff)) return "/Staff/Index";
        if (isInRole(AppRoles.Cashier)) return "/Finance/Index";
        return "/Customer/Index";
    }
}
