using eDhaq.Web.Core.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace eDhaq.Web.Pages;

public class IndexModel : PageModel
{
    /// <summary>Visitors see the public page; signed-in users go straight to their own dashboard.</summary>
    public IActionResult OnGet()
        => User.Identity?.IsAuthenticated == true ? RedirectToPage(HomePage.For(User.IsInRole)) : Page();
}
