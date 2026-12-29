using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace eDhaq.Web.Pages.Staff.Orders;

/// <summary>
/// The separate staff lists were merged into /Staff. Saved notifications and
/// bookmarks still use the old addresses, so they are sent to the right step.
/// </summary>
[Authorize(Roles = "Administrator,LaundryStaff")]
public class LegacyModel : PageModel
{
    public IActionResult OnGet(string list, string? search) => Go(list, search);

    public IActionResult OnPost(string list, string? search) => Go(list, search);

    private IActionResult Go(string list, string? search)
    {
        if (!string.IsNullOrWhiteSpace(search))
        {
            return RedirectToPage("/Staff/Index", new { Search = search });
        }

        var step = list.ToLowerInvariant() switch
        {
            "pickup" => "pickup",
            "delivery" => "delivery",
            "process" => "laundry",
            _ => "new"
        };

        return RedirectToPage("/Staff/Index", new { Step = step });
    }
}
