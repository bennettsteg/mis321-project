using CraftStore.Web.Models;
using CraftStore.Web.Services.Orders;
using Microsoft.EntityFrameworkCore;

namespace CraftStore.Web.Data;

/// <summary>
/// Development-only historical Orders, so Reporting has realistic data to chart. Creates a few Orders a day for the
/// last <see cref="DaysOfHistory"/> days across both Channels, with 1-4 lines each priced from the current catalog,
/// and a small share marked Returned. Follows the same dev-startup precedent as <see cref="DevStaffSeeder"/> and
/// <see cref="ProductCatalogSeeder"/>: never in a migration, only run by Program.cs in Development.
/// <para>
/// Every seeded Order's contact email ends in <see cref="SeedEmailDomain"/>, which is how the seeder recognises its
/// own data: if any such Order exists it does nothing, so running it on every startup never duplicates history.
/// Seeded Orders do not change Product stock: they describe the past, and the catalog's stock is "now".
/// </para>
/// </summary>
public static class OrderHistorySeeder
{
    public const int DaysOfHistory = 120;
    public const string SeedEmailDomain = "@seed.craftstore.test";

    /// <summary>Config switch (default on). The test host turns it off so tests that count Orders start from zero.</summary>
    public const string EnabledSetting = "DevSeed:OrderHistory";

    private const int RandomSeed = 321;
    private const double InStoreShare = 0.4;
    private const double ReturnedShare = 0.03;

    private static readonly string[] FirstNames =
        ["Avery", "Jordan", "Riley", "Morgan", "Casey", "Taylor", "Quinn", "Harper", "Rowan", "Emerson", "Sage", "Parker"];

    private static readonly string[] LastNames =
        ["Brooks", "Ellis", "Hayes", "Reed", "Morgan", "Patel", "Nguyen", "Garcia", "Kim", "Foster", "Lane", "Price"];

    private static readonly (string City, string State, string Postal)[] Places =
    [
        ("Tuscaloosa", "AL", "35401"), ("Birmingham", "AL", "35203"), ("Huntsville", "AL", "35801"),
        ("Montgomery", "AL", "36104"), ("Mobile", "AL", "36602"), ("Atlanta", "GA", "30303")
    ];

    /// <summary>Adds the order history unless it is already there; safe to run on every startup.</summary>
    public static async Task EnsureSeededAsync(CraftStoreDbContext db, TimeProvider clock, ILogger logger)
    {
        if (!db.Database.IsRelational())
            await db.Database.EnsureCreatedAsync();

        if (db.Database.IsRelational() && (await db.Database.GetPendingMigrationsAsync()).Any())
        {
            logger.LogWarning("Database has pending migrations; skipping order history seeding. Run `dotnet ef database update`, then restart.");
            return;
        }

        if (await db.Orders.AnyAsync(o => o.ContactEmail.EndsWith(SeedEmailDomain)))
            return;

        var products = await db.Products.OrderBy(p => p.Id).ToListAsync();
        if (products.Count == 0)
        {
            logger.LogWarning("No Products found; skipping order history seeding.");
            return;
        }

        // Deterministic, so every developer gets the same-shaped history. Codes still come from the real
        // cryptographic generator, so they look and behave exactly like Checkout's.
        var random = new Random(RandomSeed);
        var today = clock.GetUtcNow().UtcDateTime.Date;
        var usedCodes = (await db.Orders.Select(o => o.ConfirmationCode).ToListAsync()).ToHashSet();
        var orderNumber = 0;

        for (var daysAgo = DaysOfHistory; daysAgo >= 1; daysAgo--)
        {
            var day = today.AddDays(-daysAgo);

            // Weekends are busier, matching a craft store's real rhythm and giving the charts some shape.
            var weekend = day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;
            var ordersToday = random.Next(weekend ? 5 : 2, weekend ? 10 : 7);

            for (var i = 0; i < ordersToday; i++)
            {
                orderNumber++;
                var placedAt = day.AddHours(9 + random.Next(11)).AddMinutes(random.Next(60));
                db.Orders.Add(BuildOrder(random, products, placedAt, orderNumber, NewUniqueCode(usedCodes)));
            }
        }

        await db.SaveChangesAsync();
        logger.LogInformation("Seeded {Count} historical Orders over the last {Days} days.", orderNumber, DaysOfHistory);
    }

    private static Order BuildOrder(Random random, IReadOnlyList<Product> products, DateTime placedAt, int number, string code)
    {
        var channel = random.NextDouble() < InStoreShare ? OrderChannel.InStore : OrderChannel.Online;
        var name = $"{FirstNames[random.Next(FirstNames.Length)]} {LastNames[random.Next(LastNames.Length)]}";
        var place = Places[random.Next(Places.Length)];

        var items = new List<OrderItem>();
        foreach (var product in PickDistinct(random, products, random.Next(1, 5)))
        {
            var quantity = random.Next(1, 4);
            items.Add(new OrderItem
            {
                ProductId = product.Id,
                ProductName = product.Name,
                UnitPrice = product.Price,
                Quantity = quantity,
                LineTotal = product.Price * quantity
            });
        }

        var subtotal = items.Sum(i => i.LineTotal);
        var totals = OrderPricing.For(subtotal);

        // In-store sales are carried out of the shop, so no shipping fee; tax rules are the same.
        var shipping = channel == OrderChannel.InStore ? 0m : totals.Shipping;

        return new Order
        {
            ConfirmationCode = code,
            Channel = channel,
            Status = random.NextDouble() < ReturnedShare ? OrderStatus.Returned : OrderStatus.Placed,
            PlacedAtUtc = placedAt,
            ContactEmail = $"shopper{number}{SeedEmailDomain}",
            ShipName = name,
            ShipAddressLine1 = channel == OrderChannel.InStore ? "In-store purchase" : $"{100 + random.Next(9800)} Main St",
            ShipCity = place.City,
            ShipState = place.State,
            ShipPostalCode = place.Postal,
            PaymentCardLast4 = random.Next(10000).ToString("D4"),
            Subtotal = totals.Subtotal,
            ShippingFee = shipping,
            Tax = totals.Tax,
            Total = totals.Subtotal + shipping + totals.Tax,
            Items = items
        };
    }

    private static IEnumerable<Product> PickDistinct(Random random, IReadOnlyList<Product> products, int count) =>
        products.OrderBy(_ => random.Next()).Take(Math.Min(count, products.Count));

    private static string NewUniqueCode(HashSet<string> usedCodes)
    {
        string code;
        do code = OrderConfirmationCode.New();
        while (!usedCodes.Add(code));
        return code;
    }
}
