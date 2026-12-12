using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;

namespace CatalogExperiment.Api.Tests.EndToEnd;

// Tests for the login and the private favourites list. They share the application and the
// containers of the other end-to-end tests (collection "WebApp").
[Collection("WebApp")]
public sealed class AuthenticationTests(WebAppFixture app)
{
    private const string Password = "Test-Password-123";

    private HttpClient NewClient() => app.Factory.CreateClient(new WebApplicationFactoryClientOptions
    {
        AllowAutoRedirect = false,   // see the 302 answers ourselves
        HandleCookies = true         // every client is one browser with its own login cookie
    });

    private static string NewEmail() => $"user-{Guid.NewGuid():N}@example.com";

    private static string Token(string html)
    {
        var match = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"");
        Assert.True(match.Success, "No anti-forgery token found in the page");
        return match.Groups[1].Value;
    }

    private static async Task<HttpResponseMessage> PostAsync(HttpClient client, string url, Dictionary<string, string> form)
        => await client.PostAsync(url, new FormUrlEncodedContent(form));

    private async Task<HttpClient> RegisterAsync(string email)
    {
        var client = NewClient();
        var token = Token(await client.GetStringAsync("/Account/Register"));

        var response = await PostAsync(client, "/Account/Register", new()
        {
            ["Input.Email"] = email,
            ["Input.Password"] = Password,
            ["Input.ConfirmPassword"] = Password,
            ["__RequestVerificationToken"] = token
        });

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);   // registered and logged in
        return client;
    }

    private static async Task<HttpResponseMessage> LoginAsync(HttpClient client, string email, string password)
    {
        var token = Token(await client.GetStringAsync("/Account/Login"));
        return await PostAsync(client, "/Account/Login", new()
        {
            ["Input.Email"] = email,
            ["Input.Password"] = password,
            ["__RequestVerificationToken"] = token
        });
    }

    private static async Task AddFirstSearchResultAsync(HttpClient client)
    {
        var page = await client.GetStringAsync("/Favorites?q=" + Uri.EscapeDataString("Film 00001"));
        var action = Regex.Match(page, "action=\"([^\"]*handler=Add[^\"]*)\"");
        Assert.True(action.Success, "No add button found on the favourites page");

        var response = await PostAsync(client, WebUtility.HtmlDecode(action.Groups[1].Value), new()
        {
            ["__RequestVerificationToken"] = Token(page)
        });

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
    }

    private static async Task<int> FavouriteCountAsync(HttpClient client)
    {
        var json = await client.GetFromJsonAsync<JsonElement>("/api/favorites");
        return json.GetArrayLength();
    }

    [Fact]
    public async Task Api_Favorites_WithoutLogin_Returns401()
    {
        var response = await NewClient().GetAsync("/api/favorites");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task FavoritesPage_WithoutLogin_RedirectsToLogin()
    {
        var response = await NewClient().GetAsync("/Favorites");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/Account/Login", response.Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task Login_WithSeedUser_GivesAccessToTheApi()
    {
        var client = NewClient();

        var login = await LoginAsync(client, WebAppFixture.SeedEmail, WebAppFixture.SeedPassword);

        Assert.Equal(HttpStatusCode.Redirect, login.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/favorites")).StatusCode);
    }

    [Fact]
    public async Task Login_WithWrongPassword_GivesNoAccess()
    {
        var client = NewClient();

        var login = await LoginAsync(client, WebAppFixture.SeedEmail, "Wrong-Password-123");

        Assert.Equal(HttpStatusCode.OK, login.StatusCode);   // the login page again, with an error
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/favorites")).StatusCode);
    }

    [Fact]
    public async Task Account_IsLockedAfterFiveWrongPasswords()
    {
        var email = NewEmail();
        await RegisterAsync(email);
        var client = NewClient();

        for (var i = 0; i < 5; i++)
        {
            await LoginAsync(client, email, "Wrong-Password-123");
        }

        // Even the correct password is refused while the account is locked.
        var login = await LoginAsync(client, email, Password);

        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/favorites")).StatusCode);
    }

    [Fact]
    public async Task UserB_CannotSeeTheFavouritesOfUserA()
    {
        var userA = await RegisterAsync(NewEmail());
        var userB = await RegisterAsync(NewEmail());

        await AddFirstSearchResultAsync(userA);

        Assert.Equal(1, await FavouriteCountAsync(userA));
        Assert.Equal(0, await FavouriteCountAsync(userB));
    }
}
