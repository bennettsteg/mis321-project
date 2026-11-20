using CraftStore.Web.Data;
using CraftStore.Web.Models;
using CraftStore.Web.Services.Chat.Tools;
using CraftStore.Web.Services.Chat.Tools.Sql;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace CraftStore.Tests.Chat;

/// <summary>
/// Tool-execution tests for the Guest confirmation-code Orders tool (issue #41): no model involved, just the
/// tool's own contract/execution against a real database. Uses SQLite in memory rather than the EF Core InMemory
/// provider, because only a real relational provider can run the literal, ADO.NET-parameter-bound SQL a model
/// authors - see <see cref="PolicyToolTests"/> for the same rationale.
/// </summary>
public sealed class OrdersGuestLookupToolTests : IDisposable
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");

    public OrdersGuestLookupToolTests()
    {
        _connection.Open();
        using var db = NewContext();
        db.Database.EnsureCreated();
    }

    public void Dispose() => _connection.Dispose();

    private CraftStoreDbContext NewContext() =>
        new(new DbContextOptionsBuilder<CraftStoreDbContext>().UseSqlite(_connection).Options);

    private static async Task SeedProductAsync(CraftStoreDbContext context)
    {
        if (await context.Products.AnyAsync(p => p.Id == 1))
            return;

        context.Products.Add(new Product
        {
            Id = 1,
            Name = "Acrylic Paint Set",
            Price = 19.99m,
            CategoryId = 1,
            Aisle = "Aisle 5",
            StockQuantity = 10,
            Description = "A starter set of acrylic paints.",
            Brand = "Prismatic"
        });
        await context.SaveChangesAsync();
    }

    private static Order NewGuestOrder(string confirmationCode) => new()
    {
        ConfirmationCode = confirmationCode,
        Channel = OrderChannel.Online,
        Status = OrderStatus.Placed,
        PlacedAtUtc = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
        CustomerId = null,
        ContactEmail = "guest@example.com",
        ShipName = "Guest Shopper",
        ShipAddressLine1 = "1 Main St",
        ShipCity = "Mobile",
        ShipState = "AL",
        ShipPostalCode = "36601",
        PaymentCardLast4 = "4242",
        Subtotal = 19.99m,
        ShippingFee = 4.99m,
        Tax = 1.50m,
        Total = 26.48m,
        Items =
        [
            new OrderItem { ProductId = 1, ProductName = "Acrylic Paint Set", UnitPrice = 19.99m, Quantity = 1, LineTotal = 19.99m }
        ]
    };

    private const string LookupQuery =
        "SELECT o.ConfirmationCode, o.Status, oi.ProductName, oi.Quantity " +
        "FROM Orders o JOIN OrderItems oi ON oi.OrderId = o.Id " +
        "WHERE o.ConfirmationCode = @confirmationCode";

    [Fact]
    public async Task ExecuteAsync_KnownConfirmationCode_ReturnsOrderAndItems()
    {
        await using var seedContext = NewContext();
        await SeedProductAsync(seedContext);
        seedContext.Orders.Add(NewGuestOrder("GUEST1234"));
        await seedContext.SaveChangesAsync();

        await using var context = NewContext();
        var tool = new OrdersGuestLookupTool(context);

        var result = await tool.ExecuteAsync(
            LookupQuery,
            new Dictionary<string, object?> { ["confirmationCode"] = "GUEST1234" });

        Assert.True(result.Success);
        Assert.Contains("Acrylic Paint Set", result.Content);
        Assert.Contains("GUEST1234", result.Content);
    }

    [Fact]
    public async Task ExecuteAsync_UnmatchedConfirmationCode_ReturnsNotFoundWithoutExposingInternals()
    {
        await using var context = NewContext();
        var tool = new OrdersGuestLookupTool(context);

        var result = await tool.ExecuteAsync(
            LookupQuery,
            new Dictionary<string, object?> { ["confirmationCode"] = "NOPE0000" });

        Assert.False(result.Success);
        Assert.DoesNotContain("Exception", result.Content);
        Assert.DoesNotContain("SELECT", result.Content);
    }

    [Fact]
    public void Validate_DisallowedStatementType_RejectsBeforeExecution()
    {
        var tool = new OrdersGuestLookupTool(NewContext());
        var call = new SqlToolCallArguments(
            "DELETE FROM Orders WHERE ConfirmationCode = @confirmationCode",
            new Dictionary<string, object?> { ["confirmationCode"] = "GUEST1234" });

        var result = SqlToolCallValidator.Validate(call, tool.Contract);

        Assert.False(result.IsValid);
        Assert.Contains("not allowed", result.FailureReason);
    }

    [Fact]
    public void Validate_UndeclaredParameter_Rejects()
    {
        var tool = new OrdersGuestLookupTool(NewContext());
        var call = new SqlToolCallArguments(
            "SELECT ConfirmationCode FROM Orders WHERE CustomerId = @customerId",
            new Dictionary<string, object?> { ["customerId"] = 1 });

        var result = SqlToolCallValidator.Validate(call, tool.Contract);

        Assert.False(result.IsValid);
        Assert.Contains("not declared", result.FailureReason);
    }

    [Fact]
    public void GetDefinition_SchemaIsCuratedToOrderStatus_NeverExposesPiiOrRawSchemaDump()
    {
        var tool = new OrdersGuestLookupTool(NewContext());

        var definition = tool.GetDefinition();
        var schemaText = System.Text.Json.JsonSerializer.Serialize(definition.ParametersSchema) + definition.Description;

        Assert.Contains("Orders", schemaText);
        Assert.DoesNotContain("Customers", schemaText);
        Assert.DoesNotContain("PaymentCardLast4", schemaText);
        Assert.DoesNotContain("ContactEmail", schemaText);
        Assert.DoesNotContain("ShipAddress", schemaText);
        Assert.DoesNotContain("Staff", schemaText);
    }

    [Fact]
    public async Task ExecuteAsync_OrderBelongsToARegisteredCustomer_StillLookupableByCode()
    {
        // This tool's own SQL has no CustomerId filter - Guest/Customer isolation is enforced entirely at the
        // orchestration tier-gating layer (AllowedTiers), never baked into the tool's query shape. See
        // IChatTool.AllowedTiers's doc comment.
        await using var seedContext = NewContext();
        await SeedProductAsync(seedContext);
        var customer = new Customer { Name = "Jane Customer", Email = "jane@example.com", PasswordHash = "hash" };
        seedContext.Customers.Add(customer);
        await seedContext.SaveChangesAsync();

        var order = NewGuestOrder("CUSTOMER1");
        order.CustomerId = customer.Id;
        seedContext.Orders.Add(order);
        await seedContext.SaveChangesAsync();

        await using var context = NewContext();
        var tool = new OrdersGuestLookupTool(context);

        var result = await tool.ExecuteAsync(
            LookupQuery,
            new Dictionary<string, object?> { ["confirmationCode"] = "CUSTOMER1" });

        Assert.True(result.Success);
        Assert.Contains("Acrylic Paint Set", result.Content);
    }
}
