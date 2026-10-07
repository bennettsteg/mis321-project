using CraftStore.Web.Services.Auth;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CraftStore.Web.Pages.Admin;

/// <summary>Sign-out is POST-only (antiforgery-validated) so a third-party page cannot log Staff out with a link or image.</summary>
public class LogoutModel : PageModel
{
    public IActionResult OnGet() => RedirectToPage("/Admin/Login");

    public async Task<IActionResult> OnPostAsync()
    {
        await StaffAuth.SignOutAsync(HttpContext);
        return RedirectToPage("/Admin/Login");
    }
}
