using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace CatalogExperiment.Web.Data;

// Users and their favourites live in the same PostgreSQL database as the films
// (tables AspNetUsers, AspNetRoles, ..., Favorites).
public sealed class AppIdentityDbContext(DbContextOptions<AppIdentityDbContext> options)
    : IdentityDbContext<IdentityUser>(options)
{
    public DbSet<Favorite> Favorites => Set<Favorite>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<Favorite>(entity =>
        {
            entity.ToTable("Favorites");
            entity.HasKey(f => f.Id);
            entity.Property(f => f.UserId).IsRequired();
            entity.HasIndex(f => new { f.UserId, f.FilmId }).IsUnique();
        });
    }
}
