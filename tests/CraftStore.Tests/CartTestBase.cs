using System.Net;
using System.Text.RegularExpressions;
using CraftStore.Web.Models;

namespace CraftStore.Tests;

/// <summary>Shared arrange/act helpers for the Cart tests: each test seeds its own products so tests never share stock.</summary>
public abstract class CartTestBase : IClassFixture<CraftStoreWebApplicationFactory>
{
    protected const string CartCookieName = "CraftStore.Cart";
    private static int _nextProductId = 1000;

    protected readonly CraftStoreWebApplicationFactory _factory;

    protected CartTestBase(CraftStoreWebApplicationFactory factory) => _factory = factory;

    protected async Task<int> SeedProductAsync(string name, decimal price, int stock)
    {
        var id = Interlocked.Increment(ref _nextProductId);
        await _factory.SeedAsync(db =>
        {
            db.Products.Add(new Product { Id = id, Name = name, Price = price, CategoryId = 1, Aisle = "Aisle 5", StockQuantity = stock, Description = "Test product.", Brand = "Test Brand" });
            return Task.CompletedTask;
        });
        return id;
    }

    protected Task ChangeProductAsync(int id, Action<Product> change) =>
        _factory.SeedAsync(async db => change((await db.Products.FindAsync(id))!));

    protected static Task<HttpResponseMessage> AddAsync(HttpClient client, int productId, string? returnUrl = null)
    {
        var fields = new Dictionary<string, string> { ["productId"] = productId.ToString() };
        if (returnUrl is not null) fields["returnUrl"] = returnUrl;
        return client.SubmitFormAsync("/SearchResults", fields, "/Cart?handler=Add");
    }

    protected static Task<HttpResponseMessage> SetQuantityAsync(HttpClient client, int productId, int quantity) =>
        client.SubmitFormAsync("/Cart", new Dictionary<string, string>
        {
            ["productId"] = productId.ToString(),
            ["quantity"] = quantity.ToString()
        }, "/Cart?handler=Update");

    protected static Task<HttpResponseMessage> RemoveAsync(HttpClient client, int productId) =>
        client.SubmitFormAsync("/Cart", new Dictionary<string, string> { ["productId"] = productId.ToString() }, "/Cart?handler=Remove");

    protected static async Task<string> CartPageAsync(HttpClient client)
    {
        var response = await client.GetAsync("/Cart");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
    }

    /// <summary>Quantities per product id as rendered on the Cart page.</summary>
    protected static Dictionary<int, int> Quantities(string cartHtml) =>
        Regex.Matches(cartHtml, @"data-product-id=""(\d+)""\s+data-quantity=""(\d+)""")
            .ToDictionary(m => int.Parse(m.Groups[1].Value), m => int.Parse(m.Groups[2].Value));

    protected static string CartToken(HttpResponseMessage response)
    {
        var header = response.SetCookieHeaders().Single(c => c.StartsWith(CartCookieName + "="));
        return header[(CartCookieName.Length + 1)..].Split(';')[0];
    }

    /// <summary>A bare client that sends exactly the given cart cookie: a browser restarted with the cookie still in its jar.</summary>
    protected async Task<string> CartPageWithTokenAsync(string token)
    {
        var client = _factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false,
            HandleCookies = false
        });
        var request = new HttpRequestMessage(HttpMethod.Get, "/Cart");
        request.Headers.Add("Cookie", $"{CartCookieName}={token}");
        var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
    }
}
