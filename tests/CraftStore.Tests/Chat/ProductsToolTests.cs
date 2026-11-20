using CraftStore.Web.Data;
using CraftStore.Web.Models;
using CraftStore.Web.Services.Chat.Tools;
using CraftStore.Web.Services.Chat.Tools.Sql;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace CraftStore.Tests.Chat;

/// <summary>
/// Tool-execution tests for the Products tool (issue #38): no model involved, just the tool's own
/// contract/execution against a real database. Uses SQLite in memory rather than the EF Core InMemory provider,
/// because only a real relational provider can run the literal, ADO.NET-parameter-bound SQL a model authors -
/// see <see cref="PolicyToolTests"/> for the same rationale. Products aren't part of migration HasData/SeedData
/// (see <see cref="SeedData"/>), so each test seeds its own Product/Category rows after EnsureCreated().
/// </summary>
public sealed class ProductsToolTests : IDisposable
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");

    public ProductsToolTests()
    {
        _connection.Open();
        using var db = NewContext();
        db.Database.EnsureCreated();

        db.Products.Add(new Product
        {
            Name = "Acrylic Paint Set",
            Price = 12.99m,
            CategoryId = 1, // "Paint", seeded by SeedData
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
    public async Task ExecuteAsync_ContainsSearchMatchesProductName_ResolvesAisle()
    {
        await using var context = NewContext();
        var tool = new ProductsTool(context);

        var result = await tool.ExecuteAsync(
            "SELECT Name, Price, Aisle, StockQuantity FROM Products WHERE Name LIKE @name",
            new Dictionary<string, object?> { ["name"] = "%paint%" });

        Assert.True(result.Success);
        Assert.Contains("Aisle 5", result.Content);
    }

    [Fact]
    public async Task ExecuteAsync_SelectedStockQuantity_IsRedactedToInStockBooleanNeverExactCount()
    {
        await using var context = NewContext();
        var tool = new ProductsTool(context);

        var result = await tool.ExecuteAsync(
            "SELECT Name, Price, Aisle, StockQuantity FROM Products WHERE Name LIKE @name",
            new Dictionary<string, object?> { ["name"] = "%paint%" });

        Assert.True(result.Success);
        Assert.DoesNotContain("StockQuantity", result.Content);
        Assert.DoesNotContain("24", result.Content);
        Assert.Contains("\"InStock\":true", result.Content);
    }

    [Fact]
    public async Task ExecuteAsync_NoMatchingProduct_ReturnsNotFoundNotError()
    {
        await using var context = NewContext();
        var tool = new ProductsTool(context);

        var result = await tool.ExecuteAsync(
            "SELECT Name, Price, Aisle, StockQuantity FROM Products WHERE Name LIKE @name",
            new Dictionary<string, object?> { ["name"] = "%nonexistent-widget%" });

        Assert.False(result.Success);
    }

    [Fact]
    public void Validate_ContainsSearchNameParameter_WildcardsValueBeforeBinding()
    {
        var tool = new ProductsTool(NewContext());
        var call = new SqlToolCallArguments(
            "SELECT Name, Price, Aisle, StockQuantity FROM Products WHERE Name LIKE @name",
            new Dictionary<string, object?> { ["name"] = "paint" });

        var result = SqlToolCallValidator.Validate(call, tool.Contract);

        Assert.True(result.IsValid);
        Assert.Equal("%paint%", result.BoundParameters!["name"]);
    }

    [Fact]
    public void Validate_DisallowedStatementType_RejectsBeforeExecution()
    {
        var tool = new ProductsTool(NewContext());
        var call = new SqlToolCallArguments(
            "DELETE FROM Products WHERE Name LIKE @name",
            new Dictionary<string, object?> { ["name"] = "paint" });

        var result = SqlToolCallValidator.Validate(call, tool.Contract);

        Assert.False(result.IsValid);
        Assert.Contains("not allowed", result.FailureReason);
    }

    [Fact]
    public void Validate_StockQuantityAliasedToDodgeRedaction_RejectsBeforeExecution()
    {
        var tool = new ProductsTool(NewContext());
        var call = new SqlToolCallArguments(
            "SELECT Name, StockQuantity AS qty FROM Products WHERE Name LIKE @name",
            new Dictionary<string, object?> { ["name"] = "paint" });

        var result = SqlToolCallValidator.Validate(call, tool.Contract);

        Assert.False(result.IsValid);
        Assert.Contains("alias", result.FailureReason);
    }

    [Fact]
    public void GetDefinition_SchemaIsCuratedToProducts_NeverARawSchemaDump()
    {
        var tool = new ProductsTool(NewContext());

        var definition = tool.GetDefinition();
        var schemaText = System.Text.Json.JsonSerializer.Serialize(definition.ParametersSchema) + definition.Description;

        Assert.Contains("Products", schemaText);
        Assert.DoesNotContain("Customers", schemaText);
        Assert.DoesNotContain("Staff", schemaText);
        Assert.DoesNotContain("Orders", schemaText);
        Assert.DoesNotContain("PolicyDocuments", schemaText);
    }
}
