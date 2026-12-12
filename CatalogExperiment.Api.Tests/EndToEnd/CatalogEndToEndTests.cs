using System;
using System.Collections.Generic;
using System.Text;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CatalogExperiment.Api.Tests.Fixtures;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Testcontainers.PostgreSql;
using Testcontainers.Redis;

namespace CatalogExperiment.Api.Tests.EndToEnd;

[CollectionDefinition("WebApp")]
public sealed class WebAppCollection : ICollectionFixture<WebAppFixture>
{
}

public sealed class WebAppFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17").Build();
    private readonly RedisContainer _redis = new RedisBuilder("redis:7").Build();
    private WebApplicationFactory<Program>? _factory;

    public HttpClient Client { get; private set; } = null!;

    public WebApplicationFactory<Program> Factory => _factory!;

    // Test user that the application creates at startup (SeedUser settings).
    public const string SeedEmail = "seed-user@example.com";
    public const string SeedPassword = "Seed-Password-123";

    public async Task InitializeAsync()
    {
        await Task.WhenAll(_postgres.StartAsync(), _redis.StartAsync());

        // Program.cs reads configuration at startup, so use environment variables.
        Environment.SetEnvironmentVariable("ConnectionStrings__CatalogDb", _postgres.GetConnectionString());
        Environment.SetEnvironmentVariable("SeedUser__Email", SeedEmail);
        Environment.SetEnvironmentVariable("SeedUser__Password", SeedPassword);
        Environment.SetEnvironmentVariable("Caching__Enabled", "true");
        Environment.SetEnvironmentVariable("Caching__RedisConnectionString", _redis.GetConnectionString());

        _factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder => builder.UseEnvironment("Testing"));
        Client = _factory.CreateClient();
    }

    public async Task DisposeAsync()
    {
        Client.Dispose();

        if (_factory is not null)
        {
            await _factory.DisposeAsync();
        }

        await _postgres.DisposeAsync();
        await _redis.DisposeAsync();
    }
}

[Collection("WebApp")]
public sealed class CatalogEndToEndTests(WebAppFixture app)
{
    [Fact]
    public async Task HomePage_ShowsHeroAndShelves()
    {
        var html = await app.Client.GetStringAsync("/");

        Assert.Contains("Film 00001", html);                 // de hero is de eerste film
        Assert.Contains("class=\"shelf-title\"", html);       // er zijn rijen
        Assert.Contains("catalogus geladen in", html);
    }

    [Fact]
    public async Task Api_ReturnsTwentyFilmsByDefault()
    {
        var json = await app.Client.GetFromJsonAsync<JsonElement>("/api/catalogue");

        Assert.Equal(20, json.GetProperty("items").GetArrayLength());
        Assert.Equal(10_000, json.GetProperty("totalCount").GetInt32());
    }

    [Fact]
    public async Task HealthEndpoint_ReportsHealthy()
    {
        var response = await app.Client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Responses_HaveSecurityHeaders()
    {
        var response = await app.Client.GetAsync("/");

        // The test client may put a custom header in the response or in the content headers.
        string? Header(string name) => response.Headers.Concat(response.Content.Headers)
            .Where(h => string.Equals(h.Key, name, StringComparison.OrdinalIgnoreCase))
            .SelectMany(h => h.Value)
            .SingleOrDefault();

        var seen = string.Join(", ", response.Headers.Concat(response.Content.Headers).Select(h => h.Key));

        Assert.True(Header("X-Content-Type-Options") is not null, $"Headers seen: {seen}");
        Assert.Equal("nosniff", Header("X-Content-Type-Options"));
        Assert.Equal("DENY", Header("X-Frame-Options"));
        Assert.Contains("frame-ancestors 'none'", Header("Content-Security-Policy"));
    }
}
