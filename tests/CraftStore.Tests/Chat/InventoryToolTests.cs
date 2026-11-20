using CraftStore.Web.Data;
using CraftStore.Web.Models;
using CraftStore.Web.Services.Chat;
using CraftStore.Web.Services.Chat.Tools;
using CraftStore.Web.Services.Chat.Tools.Sql;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace CraftStore.Tests.Chat;

/// <summary>
/// Tool-execution tests for the Inventory tool (issue #39): no model involved, just the tool's own
/// contract/execution against a real database. Uses SQLite in memory rather than the EF Core InMemory
/// provider, because only a real relational provider can run the literal, ADO.NET-parameter-bound SQL a model
/// authors - see <see cref="PolicyToolTests"/> and <see cref="CraftStore.Tests.CheckoutAtomicityTests"/> for the
/// same rationale elsewhere in this suite. Products aren't part of <see cref="SeedData"/> (the standard catalog
/// is dev-time generated data via ProductCatalogSeeder), so each test seeds its own Category/Product rows.
/// </summary>
public sealed class InventoryToolTests : IDisposable
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");

    public InventoryToolTests()
    {
        _connection.Open();
        using var db = NewContext();
        db.Database.EnsureCreated();

        db.Products.Add(new Product
        {
            Id = 1,
            Name = "Acrylic Paint Set",
            Price = 12.99m,
            CategoryId = 1, // "Paint" - already seeded by SeedData's fixed-id Categories.
            Aisle = "Aisle 5",
            StockQuantity = 24,
            Description = "Test product.",
            Brand = "Test Brand"
        });
        db.SaveChanges();
    }

    public void Dispose() => _connection.Dispose();

    private CraftStoreDbContext NewContext() =>
        new(new DbContextOptionsBuilder<CraftStoreDbContext>().UseSqlite(_connection).Options);

    [Fact]
    public async Task ExecuteAsync_WellFormedLookupByName_ReturnsExactStockQuantity()
    {
        await using var context = NewContext();
        var tool = new InventoryTool(context);

        var result = await tool.ExecuteAsync(
            "SELECT Name, Aisle, StockQuantity FROM Products WHERE Name LIKE @name",
            new Dictionary<string, object?> { ["name"] = "%Acrylic Paint%" });

        Assert.True(result.Success);
        Assert.Contains("\"StockQuantity\":24", result.Content);
        Assert.Contains("Aisle 5", result.Content);
    }

    [Fact]
    public async Task ExecuteAsync_NoMatchingRows_ReturnsNotFound()
    {
        await using var context = NewContext();
        var tool = new InventoryTool(context);

        var result = await tool.ExecuteAsync(
            "SELECT Name, Aisle, StockQuantity FROM Products WHERE Name LIKE @name",
            new Dictionary<string, object?> { ["name"] = "%Nonexistent Widget%" });

        Assert.False(result.Success);
    }

    [Fact]
    public void Validate_DisallowedStatementType_RejectsBeforeExecution()
    {
        var tool = new InventoryTool(NewContext());
        var call = new SqlToolCallArguments(
            "UPDATE Products SET StockQuantity = 0 WHERE Name LIKE @name",
            new Dictionary<string, object?> { ["name"] = "%Acrylic%" });

        var result = SqlToolCallValidator.Validate(call, tool.Contract);

        Assert.False(result.IsValid);
        Assert.Contains("not allowed", result.FailureReason);
    }

    [Fact]
    public void Validate_UndeclaredParameter_Rejects()
    {
        var tool = new InventoryTool(NewContext());
        var call = new SqlToolCallArguments(
            "SELECT Name, Aisle, StockQuantity FROM Products WHERE Id = @id",
            new Dictionary<string, object?> { ["id"] = 1 });

        var result = SqlToolCallValidator.Validate(call, tool.Contract);

        Assert.False(result.IsValid);
        Assert.Contains("not declared", result.FailureReason);
    }

    [Fact]
    public void GetDefinition_SchemaIsCuratedToProductStock_NeverARawSchemaDump()
    {
        var tool = new InventoryTool(NewContext());

        var definition = tool.GetDefinition();
        var schemaText = System.Text.Json.JsonSerializer.Serialize(definition.ParametersSchema) + definition.Description;

        Assert.Contains("Products", schemaText);
        Assert.Contains("StockQuantity", schemaText);
        Assert.DoesNotContain("Customers", schemaText);
        Assert.DoesNotContain("Staff", schemaText);
        Assert.DoesNotContain("Orders", schemaText);
        Assert.DoesNotContain("Price", schemaText);
    }

    [Fact]
    public void AllowedTiers_IsManagerOnly()
    {
        var tool = new InventoryTool(NewContext());

        Assert.Equal([IdentityTier.Manager], tool.AllowedTiers);
    }
}
