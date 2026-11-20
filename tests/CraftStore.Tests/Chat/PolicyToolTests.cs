using CraftStore.Web.Data;
using CraftStore.Web.Services.Chat.Tools;
using CraftStore.Web.Services.Chat.Tools.Sql;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace CraftStore.Tests.Chat;

/// <summary>
/// Tool-execution tests for the Policy tool (issue #37's proof of the new <see cref="IChatTool"/> framework):
/// no model involved, just the tool's own contract/execution against a real database. Uses SQLite in memory
/// rather than the EF Core InMemory provider, because only a real relational provider can run the literal,
/// ADO.NET-parameter-bound SQL a model authors - see <see cref="CraftStore.Tests.CheckoutAtomicityTests"/> for
/// the same rationale elsewhere in this suite. EnsureCreated() also applies <see cref="CraftStore.Web.Data.SeedData"/>,
/// which seeds the "returns" and "exchanges" PolicyDocuments rows this tool answers from.
/// </summary>
public sealed class PolicyToolTests : IDisposable
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");

    public PolicyToolTests()
    {
        _connection.Open();
        using var db = NewContext();
        db.Database.EnsureCreated();
    }

    public void Dispose() => _connection.Dispose();

    private CraftStoreDbContext NewContext() =>
        new(new DbContextOptionsBuilder<CraftStoreDbContext>().UseSqlite(_connection).Options);

    [Fact]
    public async Task ExecuteAsync_WellFormedLookupByKey_Succeeds()
    {
        await using var context = NewContext();
        var tool = new PolicyTool(context);

        var result = await tool.ExecuteAsync(
            "SELECT Key, Title, Content FROM PolicyDocuments WHERE Key = @key",
            new Dictionary<string, object?> { ["key"] = "returns" });

        Assert.True(result.Success);
        Assert.Contains("Return Policy", result.Content);
    }

    [Fact]
    public async Task ExecuteAsync_NoMatchingRows_ReturnsNotFound()
    {
        await using var context = NewContext();
        var tool = new PolicyTool(context);

        var result = await tool.ExecuteAsync(
            "SELECT Key, Title, Content FROM PolicyDocuments WHERE Key = @key",
            new Dictionary<string, object?> { ["key"] = "nonexistent-policy" });

        Assert.False(result.Success);
    }

    [Fact]
    public void Validate_DisallowedStatementType_RejectsBeforeExecution()
    {
        var tool = new PolicyTool(NewContext());
        var call = new SqlToolCallArguments(
            "DELETE FROM PolicyDocuments WHERE Key = @key",
            new Dictionary<string, object?> { ["key"] = "returns" });

        var result = SqlToolCallValidator.Validate(call, tool.Contract);

        Assert.False(result.IsValid);
        Assert.Contains("not allowed", result.FailureReason);
    }

    [Fact]
    public void Validate_UndeclaredParameter_Rejects()
    {
        var tool = new PolicyTool(NewContext());
        var call = new SqlToolCallArguments(
            "SELECT Key, Title, Content FROM PolicyDocuments WHERE Id = @id",
            new Dictionary<string, object?> { ["id"] = 1 });

        var result = SqlToolCallValidator.Validate(call, tool.Contract);

        Assert.False(result.IsValid);
        Assert.Contains("not declared", result.FailureReason);
    }

    [Fact]
    public void GetDefinition_SchemaIsCuratedToPolicyDocuments_NeverARawSchemaDump()
    {
        var tool = new PolicyTool(NewContext());

        var definition = tool.GetDefinition();
        var schemaText = System.Text.Json.JsonSerializer.Serialize(definition.ParametersSchema) + definition.Description;

        Assert.Contains("PolicyDocuments", schemaText);
        Assert.DoesNotContain("Customers", schemaText);
        Assert.DoesNotContain("Staff", schemaText);
        Assert.DoesNotContain("Orders", schemaText);
    }
}
