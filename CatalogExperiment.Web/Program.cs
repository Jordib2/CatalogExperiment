using CatalogExperiment.Api.Controllers;
using CatalogExperiment.Core.Interfaces;
using CatalogExperiment.Persistence.Caching;
using CatalogExperiment.Persistence.Data;
using CatalogExperiment.Persistence.Repositories;
using CatalogExperiment.Services;
using CatalogExperiment.Web.Data;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorPages();

builder.Services
    .AddControllers()
    .AddApplicationPart(typeof(CatalogController).Assembly);

builder.Services.AddDbContext<CatalogDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("CatalogDb")));

// Users (ASP.NET Core Identity) in the same PostgreSQL database.
builder.Services.AddDbContext<AppIdentityDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("CatalogDb")));

builder.Services
    .AddIdentity<IdentityUser, IdentityRole>(options =>
    {
        options.Password.RequiredLength = 12;
        options.Password.RequireDigit = true;
        options.Password.RequireLowercase = true;
        options.Password.RequireUppercase = true;
        options.Password.RequireNonAlphanumeric = false;

        options.User.RequireUniqueEmail = true;

        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
        options.Lockout.AllowedForNewUsers = true;
    })
    .AddEntityFrameworkStores<AppIdentityDbContext>();

// Share the data protection keys between all replicas (login cookie, anti-forgery tokens).
builder.Services.AddDataProtection()
    .SetApplicationName("CatalogExperiment")
    .PersistKeysToDbContext<AppIdentityDbContext>();

builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.AccessDeniedPath = "/Account/Login";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    // SameAsRequest: the cookie is "Secure" on https and still works on the http
    // ports used by Docker Compose (8080) and Kubernetes (8081).
    options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
    options.ExpireTimeSpan = TimeSpan.FromHours(8);
    options.SlidingExpiration = true;

    // For /api/* answer 401/403 instead of redirecting to the login page.
    options.Events.OnRedirectToLogin = ctx =>
    {
        if (ctx.Request.Path.StartsWithSegments("/api"))
        {
            ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return Task.CompletedTask;
        }
        ctx.Response.Redirect(ctx.RedirectUri);
        return Task.CompletedTask;
    };
    options.Events.OnRedirectToAccessDenied = ctx =>
    {
        if (ctx.Request.Path.StartsWithSegments("/api"))
        {
            ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
            return Task.CompletedTask;
        }
        ctx.Response.Redirect(ctx.RedirectUri);
        return Task.CompletedTask;
    };
});

builder.Services.AddScoped<SqlCatalogRepository>();

var cachingEnabled = builder.Configuration.GetValue<bool>("Caching:Enabled");

if (cachingEnabled)
{
    builder.Services.AddStackExchangeRedisCache(options =>
    {
        options.Configuration = builder.Configuration["Caching:RedisConnectionString"];
    });

    var ttl = TimeSpan.FromSeconds(
        builder.Configuration.GetValue("Caching:TtlSeconds", 60));

    builder.Services.AddScoped<ICatalogRepository>(sp =>
        new CachedCatalogRepository(
            sp.GetRequiredService<SqlCatalogRepository>(),
            sp.GetRequiredService<IDistributedCache>(),
            ttl));
}
else
{
    builder.Services.AddScoped<ICatalogRepository>(sp =>
        sp.GetRequiredService<SqlCatalogRepository>());
}

builder.Services.AddScoped<ICatalogService, CatalogService>();

builder.Services.AddHealthChecks()
    .AddNpgSql(builder.Configuration.GetConnectionString("CatalogDb")!);

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
    await DatabaseSeeder.InitializeAsync(dbContext);

    // Must run after the seeder: the seeder creates the database and the film tables.
    await IdentityInitializer.InitializeAsync(scope.ServiceProvider, app.Configuration);
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

if (!app.Environment.IsEnvironment("Docker"))
{
    app.UseHttpsRedirection();
}

app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();
app.MapRazorPages().WithStaticAssets();
app.MapControllers();
app.MapHealthChecks("/health");
app.MapHealthChecks("/health/live", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions
{
    Predicate = _ => false   // no dependency checks: only "the process responds"
});

app.Run();

public partial class Program { }
