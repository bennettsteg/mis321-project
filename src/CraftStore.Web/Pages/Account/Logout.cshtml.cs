using CraftStore.Web.Services.Auth;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CraftStore.Web.Pages.Account;

/// <summary>POST-only with antiforgery, so a third-party link or image can't log a Customer out.</summary>
public class LogoutModel : PageModel
{
    public IActionResult OnGet() => RedirectToPage("/Index");

    public async Task<IActionResult> OnPostAsync()
    {
        await CustomerAuth.SignOutAsync(HttpContext);
        return RedirectToPage("/Index");
    }
}
