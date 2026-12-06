using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CatalogExperiment.Web.Pages.Account;

[Authorize]
public class LogoutModel(SignInManager<IdentityUser> signInManager) : PageModel
{
    // Logging out is a POST (with anti-forgery token), so another site cannot log you out with a link.
    public IActionResult OnGet() => RedirectToPage("/Index");

    public async Task<IActionResult> OnPostAsync()
    {
        await signInManager.SignOutAsync();
        return RedirectToPage("/Index");
    }
}
