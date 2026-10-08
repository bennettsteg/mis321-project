using CraftStore.Web.Services.Auth;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CraftStore.Web.Pages.Account;

/// <summary>Sign-out is POST-only (antiforgery-validated) so a third-party page cannot log a Customer out with a link or image.</summary>
public class LogoutModel : PageModel
{
    public IActionResult OnGet() => RedirectToPage("/Index");

    public async Task<IActionResult> OnPostAsync()
    {
        await CustomerAuth.SignOutAsync(HttpContext);
        return RedirectToPage("/Index");
    }
}
