using System.Diagnostics;
using CatalogExperiment.Core.Interfaces;
using CatalogExperiment.Domain.Entities;
using CatalogExperiment.Domain.ValueObjects;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CatalogExperiment.Web.Pages;

public class IndexModel(ICatalogService catalogService) : PageModel
{
    private const int PageSize = 48;

    // Pas deze lijst aan op de bestanden in wwwroot/videos.
    private static readonly string[] DemoVideos =
    [
        "/videos/demo1.mp4",
        "/videos/demo2.mp4",
        "/videos/demo3.mp4",
        "/videos/demo4.mp4",
        "/videos/demo5.mp4",
    ];

    public sealed record FilmRow(string Title, IReadOnlyList<Film> Films);

    [BindProperty(SupportsGet = true)]
    public int PageNumber { get; set; } = 1;

    [BindProperty(SupportsGet = true)]
    public string? Genre { get; set; }

    public PagedResult<Film> Result { get; private set; } = new([], 0, 1, PageSize);

    public IReadOnlyList<FilmRow> Rows { get; private set; } = [];

    public double ElapsedMilliseconds { get; private set; }

    public string VideoFor(int filmId) => DemoVideos[filmId % DemoVideos.Length];

    // Stockafbeeldingen in het juiste formaat (zelfde seed, andere afmetingen)
    public static string Thumb(Film film) => film.PosterUrl?.Replace("/300/450", "/480/270") ?? "";
    public static string Backdrop(Film film) => film.PosterUrl?.Replace("/300/450", "/1280/720") ?? "";

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();

        Result = await catalogService.GetCatalogueAsync(
            new CatalogQuery(PageNumber, PageSize, Genre),
            cancellationToken);

        stopwatch.Stop();
        ElapsedMilliseconds = stopwatch.Elapsed.TotalMilliseconds;

        Rows = BuildRows(Result.Items, Genre);
    }

    private static List<FilmRow> BuildRows(IEnumerable<Film> source, string? genre)
    {
        var items = source.ToList();
        var rows = new List<FilmRow>();

        void Add(string title, IEnumerable<Film> films)
        {
            var list = films.Take(14).ToList();
            if (list.Count >= 3)
            {
                rows.Add(new FilmRow(title, list));
            }
        }

        Add("Nu populair", items);
        Add("Nieuw toegevoegd", items.OrderByDescending(f => f.ReleaseYear));
        Add("Klassiekers", items.Where(f => f.ReleaseYear < 1985).OrderBy(f => f.ReleaseYear));

        if (genre is null)
        {
            foreach (var group in items.GroupBy(f => f.Genre).OrderBy(g => g.Key))
            {
                Add(group.Key, group);
            }
        }

        return rows;
    }
}