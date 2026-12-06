using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace CatalogExperiment.Web.Data;

// Users and their favourites live in the same PostgreSQL database as the films
// (tables AspNetUsers, AspNetRoles, ..., Favorites).
public sealed class AppIdentityDbContext(DbContextOptions<AppIdentityDbContext> options)
    : IdentityDbContext<IdentityUser>(options), IDataProtectionKeyContext
{
    // Keys that protect the login cookie and the anti-forgery tokens. Stored in the database
    // so that all API replicas share them and they survive a restart.
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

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
