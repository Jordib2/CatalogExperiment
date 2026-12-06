namespace CatalogExperiment.Web.Data;

// One row = one film in the favourites list of one user.
// No foreign key to the films table: films live in another DbContext (same database).
public class Favorite
{
    public int Id { get; set; }
    public string UserId { get; set; } = "";
    public int FilmId { get; set; }
    public DateTime CreatedUtc { get; set; }
}
