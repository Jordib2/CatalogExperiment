using CatalogExperiment.Domain.Entities;
using CatalogExperiment.Persistence.Data;
using CatalogExperiment.Web.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace CatalogExperiment.Web.Pages;

// Only for logged-in users. Every query is filtered on the id of the logged-in user,
// which comes from the login cookie and never from the request, so nobody can see or
// change the favourites of someone else.
[Authorize]
public class FavoritesModel(
    AppIdentityDbContext identityDb,
    CatalogDbContext catalogDb,
    UserManager<IdentityUser> users) : PageModel
{
    private const int MaxFavorites = 200;

    [BindProperty(SupportsGet = true)]
    public string? Q { get; set; }

    public List<Film> Favorites { get; private set; } = [];
    public List<Film> SearchResults { get; private set; } = [];
    public HashSet<int> FavoriteIds { get; private set; } = [];

    public async Task OnGetAsync() => await LoadAsync();

    public async Task<IActionResult> OnPostAddAsync(int filmId, string? q)
    {
        var userId = users.GetUserId(User)!;

        if (!await catalogDb.Films.AnyAsync(f => f.Id == filmId))
        {
            return NotFound();
        }

        var count = await identityDb.Favorites.CountAsync(f => f.UserId == userId);
        var exists = await identityDb.Favorites.AnyAsync(f => f.UserId == userId && f.FilmId == filmId);

        if (!exists && count < MaxFavorites)
        {
            identityDb.Favorites.Add(new Favorite
            {
                UserId = userId,
                FilmId = filmId,
                CreatedUtc = DateTime.UtcNow
            });

            try
            {
                await identityDb.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                // Added at the same moment from another tab: the unique index protects us.
            }
        }

        return RedirectToPage(new { q });
    }

    public async Task<IActionResult> OnPostRemoveAsync(int filmId, string? q)
    {
        var userId = users.GetUserId(User)!;

        await identityDb.Favorites
            .Where(f => f.UserId == userId && f.FilmId == filmId)
            .ExecuteDeleteAsync();

        return RedirectToPage(new { q });
    }

    private async Task LoadAsync()
    {
        var userId = users.GetUserId(User)!;

        var rows = await identityDb.Favorites
            .AsNoTracking()
            .Where(f => f.UserId == userId)
            .OrderByDescending(f => f.CreatedUtc)
            .Select(f => f.FilmId)
            .ToListAsync();

        FavoriteIds = rows.ToHashSet();

        var films = await catalogDb.Films
            .AsNoTracking()
            .Where(f => rows.Contains(f.Id))
            .ToListAsync();

        // Keep the order "most recently added first".
        Favorites = rows
            .Select(id => films.FirstOrDefault(f => f.Id == id))
            .Where(f => f is not null)
            .Select(f => f!)
            .ToList();

        if (!string.IsNullOrWhiteSpace(Q))
        {
            var term = Q.Trim();
            if (term.Length > 100)
            {
                term = term[..100];
            }

            var pattern = "%" + term.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";

            SearchResults = await catalogDb.Films
                .AsNoTracking()
                .Where(f => EF.Functions.ILike(f.Title, pattern))
                .OrderBy(f => f.Title)
                .Take(12)
                .ToListAsync();
        }
    }
}
