using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace eDhaq.Web.Pages.Staff.Board;

/// <summary>The board was merged into the Laundry step of /Staff.</summary>
[Authorize(Roles = "Administrator,LaundryStaff")]
public class IndexModel : PageModel
{
    public IActionResult OnGet() => RedirectToPage("/Staff/Index", new { Step = "laundry" });
}
