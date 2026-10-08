using System.ComponentModel.DataAnnotations;
using CraftStore.Web.Services.Auth;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CraftStore.Web.Pages.Admin;

/// <summary>Staff sign-in. Deliberately outside any gate: it must be reachable while signed out.</summary>
public class LoginModel(IAuthService authService) : PageModel
{
    [BindProperty] public InputModel Input { get; set; } = new();

    [BindProperty(SupportsGet = true)] public string? ReturnUrl { get; set; }

    public void OnGet()
    {
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid)
            return Page();

        var result = await authService.LoginStaffAsync(Input.Email, Input.Password);
        if (!result.Success)
        {
            ModelState.AddModelError(string.Empty, result.ErrorMessage!);
            return Page();
        }

        await StaffAuth.SignInAsync(HttpContext, result.Staff!); // Sends to StaffAuth to create cookie
        return LocalRedirect(Url.IsLocalUrl(ReturnUrl) ? ReturnUrl! : StaffAuth.PortalPath);
    }

    public class InputModel
    {
        [Required(ErrorMessage = "Enter your email.")]
        [EmailAddress(ErrorMessage = "Enter a valid email address.")]
        public string Email { get; set; } = "";

        [Required(ErrorMessage = "Enter your password.")]
        [DataType(DataType.Password)]
        public string Password { get; set; } = "";
    }
}
