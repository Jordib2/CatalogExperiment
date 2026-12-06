using CatalogExperiment.Persistence.Data;
using CatalogExperiment.Web.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CatalogExperiment.Web.Controllers;

// Read-only API for the favourites of the logged-in user.
// Without a login the answer is 401. Useful for security tests (for example ZAP).
[ApiController]
[Authorize]
[Route("api/favorites")]
public class FavoritesApiController(
    AppIdentityDbContext identityDb,
    CatalogDbContext catalogDb,
    UserManager<IdentityUser> users) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get()
    {
        var userId = users.GetUserId(User)!;

        var ids = await identityDb.Favorites
            .AsNoTracking()
            .Where(f => f.UserId == userId)
            .Select(f => f.FilmId)
            .ToListAsync();

        var films = await catalogDb.Films
            .AsNoTracking()
            .Where(f => ids.Contains(f.Id))
            .Select(f => new { f.Id, f.Title, f.Genre, f.ReleaseYear })
            .ToListAsync();

        return Ok(films);
    }
}
