using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CatalogExperiment.Web.Pages.Account;

// Protected page: only reachable when logged in. Useful for authenticated security tests (ZAP).
[Authorize]
public class ManageModel : PageModel
{
    public string Email => User.Identity?.Name ?? "";

    public void OnGet()
    {
    }
}
