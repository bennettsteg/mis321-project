using CraftStore.Web.Services.Auth;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CraftStore.Web.Pages.Admin;

/// <summary>POST-only with antiforgery, so a third-party link or image can't log Staff out.</summary>
public class LogoutModel : PageModel
{
    public IActionResult OnGet() => RedirectToPage("/Admin/Login");

    public async Task<IActionResult> OnPostAsync()
    {
        await StaffAuth.SignOutAsync(HttpContext);
        return RedirectToPage("/Admin/Login");
    }
}
