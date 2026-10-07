using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;

namespace CraftStore.Tests;

/// <summary>
/// Browser-like helpers over the shared <see cref="CraftStoreWebApplicationFactory"/>: an HTTPS client that keeps
/// cookies but does not follow redirects, plus form posting that first fetches the page's antiforgery token.
/// Real logins only; there is no fake auth handler.
/// </summary>
public static class BrowserClient
{
    private static readonly Regex AntiforgeryToken = new(
        @"<input[^>]*name=""__RequestVerificationToken""[^>]*value=""([^""]+)""",
        RegexOptions.IgnoreCase);

    /// <summary>
    /// Secure cookies are only sent back over https, so the client's base address is https.
    /// Redirects are not followed so tests can assert on them.
    /// </summary>
    public static HttpClient CreateBrowser(this CraftStoreWebApplicationFactory factory) =>
        factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false,
            HandleCookies = true
        });

    /// <summary>GETs the form page and returns the antiforgery token embedded in it.</summary>
    public static async Task<string> GetAntiforgeryTokenAsync(this HttpClient client, string formUrl)
    {
        var response = await client.GetAsync(formUrl);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();
        var match = AntiforgeryToken.Match(html);
        Assert.True(match.Success, $"No antiforgery token found in the form at {formUrl}.");
        return WebUtility.HtmlDecode(match.Groups[1].Value);
    }

    /// <summary>
    /// Fetches the form at <paramref name="url"/> for its antiforgery token, then POSTs the fields to
    /// <paramref name="postUrl"/> (default: the same URL).
    /// </summary>
    public static async Task<HttpResponseMessage> SubmitFormAsync(
        this HttpClient client, string url, IDictionary<string, string> fields, string? postUrl = null)
    {
        var token = await client.GetAntiforgeryTokenAsync(url);
        var content = new FormUrlEncodedContent(
            fields.Append(KeyValuePair.Create("__RequestVerificationToken", token)));
        return await client.PostAsync(postUrl ?? url, content);
    }

    /// <summary>Logs a seeded Customer in through the real /Account/Login form; the client keeps the resulting cookie.</summary>
    public static async Task<HttpResponseMessage> LoginCustomerAsync(this HttpClient client, string email, string password)
    {
        var response = await client.SubmitFormAsync("/Account/Login", new Dictionary<string, string>
        {
            ["Input.Email"] = email,
            ["Input.Password"] = password
        });
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        return response;
    }

    /// <summary>Logs a Staff member in through the real /admin/login form; the client keeps the resulting Staff cookie.</summary>
    public static async Task<HttpResponseMessage> LoginStaffAsync(this HttpClient client, string email, string password)
    {
        var response = await client.SubmitFormAsync("/admin/login", new Dictionary<string, string>
        {
            ["Input.Email"] = email,
            ["Input.Password"] = password
        });
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        return response;
    }

    public static IEnumerable<string> SetCookieHeaders(this HttpResponseMessage response) =>
        response.Headers.TryGetValues("Set-Cookie", out var values) ? values : [];
}
