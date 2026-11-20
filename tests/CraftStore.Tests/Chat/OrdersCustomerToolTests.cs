using CraftStore.Web.Data;
using CraftStore.Web.Models;
using CraftStore.Web.Services.Chat.Tools;
using CraftStore.Web.Services.Chat.Tools.Sql;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace CraftStore.Tests.Chat;

/// <summary>
/// Tool-execution tests for the Customer-scoped Orders tool (issue #40): no model or orchestration involved,
/// just the tool's own contract/execution against a real database. Uses SQLite in memory rather than the EF
/// Core InMemory provider, same rationale as <see cref="PolicyToolTests"/> - the model-authored SQL is run
/// through raw ADO.NET, which only a real relational provider can execute.
///
/// <see cref="OrdersCustomerTool.ExecuteAsync"/> never reads the HttpContext itself; in production,
/// <see cref="CraftStore.Web.Services.Chat.ChatOrchestrationService"/> substitutes the real, authenticated
/// Customer's id into the "customerId" bound parameter before calling it. These tests simulate that
/// substitution directly by supplying the value in <c>boundParameters</c>, exactly as the orchestration layer
/// would. The orchestration-level guarantee that this substituted value can never be influenced by the model is
/// covered separately in <see cref="OrdersCustomerToolOrchestrationTests"/>.
/// </summary>
public sealed class OrdersCustomerToolTests : IDisposable
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private int _customerAId;
    private int _customerBId;

    public OrdersCustomerToolTests()
    {
        _connection.Open();
        using var db = NewContext();
        db.Database.EnsureCreated();
        SeedOrders(db);
    }

    public void Dispose() => _connection.Dispose();

    private CraftStoreDbContext NewContext() =>
        new(new DbContextOptionsBuilder<CraftStoreDbContext>().UseSqlite(_connection).Options);

    private void SeedOrders(CraftStoreDbContext db)
    {
        var category = new Category { Name = "Paint" };
        db.Categories.Add(category);
        var productA = new Product
        {
            Name = "Acrylic Paint Set", Price = 20m, CategoryId = category.Id, Category = category,
            Aisle = "Aisle 5", StockQuantity = 10, Description = "Paint set", Brand = "CraftCo"
        };
        var productB = new Product
        {
            Name = "Yarn Bundle", Price = 40m, CategoryId = category.Id, Category = category,
            Aisle = "Aisle 3", StockQuantity = 10, Description = "Yarn bundle", Brand = "CraftCo"
        };
        db.Products.AddRange(productA, productB);

        var customerA = new Customer { Name = "Customer A", Email = "customer-a@example.com", PasswordHash = "hash-a" };
        var customerB = new Customer { Name = "Customer B", Email = "customer-b@example.com", PasswordHash = "hash-b" };
        db.Customers.AddRange(customerA, customerB);
        db.SaveChanges();

        _customerAId = customerA.Id;
        _customerBId = customerB.Id;

        db.Orders.Add(new Order
        {
            ConfirmationCode = "ORD-AAA111",
            Channel = OrderChannel.Online,
            Status = OrderStatus.Placed,
            PlacedAtUtc = DateTime.UtcNow,
            CustomerId = customerA.Id,
            ContactEmail = customerA.Email,
            ShipName = "Customer A",
            ShipAddressLine1 = "1 Main St",
            ShipCity = "Tuscaloosa",
            ShipState = "AL",
            ShipPostalCode = "35401",
            PaymentCardLast4 = "1111",
            Subtotal = 20m,
            ShippingFee = 5m,
            Tax = 1.5m,
            Total = 26.5m,
            Items = [new OrderItem { ProductId = productA.Id, ProductName = "Acrylic Paint Set", UnitPrice = 20m, Quantity = 1, LineTotal = 20m }]
        });

        db.Orders.Add(new Order
        {
            ConfirmationCode = "ORD-BBB222",
            Channel = OrderChannel.Online,
            Status = OrderStatus.Returned,
            PlacedAtUtc = DateTime.UtcNow,
            CustomerId = customerB.Id,
            ContactEmail = customerB.Email,
            ShipName = "Customer B",
            ShipAddressLine1 = "2 Main St",
            ShipCity = "Tuscaloosa",
            ShipState = "AL",
            ShipPostalCode = "35401",
            PaymentCardLast4 = "2222",
            Subtotal = 40m,
            ShippingFee = 5m,
            Tax = 2.7m,
            Total = 47.7m,
            Items = [new OrderItem { ProductId = productB.Id, ProductName = "Yarn Bundle", UnitPrice = 40m, Quantity = 1, LineTotal = 40m }]
        });

        db.SaveChanges();
    }

    [Fact]
    public async Task ExecuteAsync_ScopedToOwnCustomerId_ReturnsOnlyThatCustomersOrders()
    {
        await using var context = NewContext();
        var tool = new OrdersCustomerTool(context);

        var result = await tool.ExecuteAsync(
            "SELECT ConfirmationCode, Status, Total FROM Orders WHERE CustomerId = @customerId",
            new Dictionary<string, object?> { ["customerId"] = _customerAId });

        Assert.True(result.Success);
        Assert.Contains("ORD-AAA111", result.Content);
        Assert.DoesNotContain("ORD-BBB222", result.Content);
    }

    [Fact]
    public async Task ExecuteAsync_JoinsOrderItems_IncludesLineItemDetail()
    {
        await using var context = NewContext();
        var tool = new OrdersCustomerTool(context);

        var result = await tool.ExecuteAsync(
            "SELECT o.ConfirmationCode, o.Status, o.Total, oi.ProductName, oi.Quantity FROM Orders o " +
            "JOIN OrderItems oi ON oi.OrderId = o.Id WHERE o.CustomerId = @customerId",
            new Dictionary<string, object?> { ["customerId"] = _customerBId });

        Assert.True(result.Success);
        Assert.Contains("Yarn Bundle", result.Content);
        Assert.Contains("ORD-BBB222", result.Content);
    }

    [Fact]
    public async Task ExecuteAsync_NoMatchingOrdersForThatCustomer_ReturnsNotFound()
    {
        await using var context = NewContext();
        var tool = new OrdersCustomerTool(context);

        var result = await tool.ExecuteAsync(
            "SELECT ConfirmationCode FROM Orders WHERE CustomerId = @customerId",
            new Dictionary<string, object?> { ["customerId"] = 999999 });

        Assert.False(result.Success);
    }

    [Fact]
    public async Task ExecuteAsync_QueryOmitsCustomerIdPlaceholder_IsRejectedBeforeExecution()
    {
        await using var context = NewContext();
        var tool = new OrdersCustomerTool(context);

        // No @customerId anywhere in the query - would otherwise return every Customer's Orders.
        var result = await tool.ExecuteAsync(
            "SELECT ConfirmationCode, Status FROM Orders",
            new Dictionary<string, object?>());

        Assert.False(result.Success);
        Assert.DoesNotContain("ORD-AAA111", result.Content);
        Assert.DoesNotContain("ORD-BBB222", result.Content);
    }

    [Fact]
    public void Validate_ModelSuppliedCustomerIdValue_IsRejectedBeforeExecution()
    {
        var tool = new OrdersCustomerTool(NewContext());
        var call = new SqlToolCallArguments(
            "SELECT ConfirmationCode FROM Orders WHERE CustomerId = @customerId",
            new Dictionary<string, object?> { ["customerId"] = 999999 });

        var result = SqlToolCallValidator.Validate(call, tool.Contract);

        Assert.False(result.IsValid);
        Assert.Contains("system-reserved", result.FailureReason);
    }

    [Fact]
    public void Validate_DisallowedStatementType_RejectsBeforeExecution()
    {
        var tool = new OrdersCustomerTool(NewContext());
        var call = new SqlToolCallArguments(
            "DELETE FROM Orders WHERE CustomerId = @customerId",
            new Dictionary<string, object?>());

        var result = SqlToolCallValidator.Validate(call, tool.Contract);

        Assert.False(result.IsValid);
        Assert.Contains("not allowed", result.FailureReason);
    }

    [Fact]
    public void GetDefinition_SchemaIsCuratedToOrdersAndOrderItems_NeverARawSchemaDump()
    {
        var tool = new OrdersCustomerTool(NewContext());

        var definition = tool.GetDefinition();
        var schemaText = System.Text.Json.JsonSerializer.Serialize(definition.ParametersSchema) + definition.Description;

        Assert.Contains("Orders", schemaText);
        Assert.Contains("OrderItems", schemaText);
        Assert.DoesNotContain("Customers", schemaText);
        Assert.DoesNotContain("Staff", schemaText);
        Assert.DoesNotContain("PasswordHash", schemaText);
        Assert.DoesNotContain("PolicyDocuments", schemaText);
        Assert.DoesNotContain("PaymentCardLast4", schemaText);
        Assert.DoesNotContain("ContactEmail", schemaText);
    }
}
