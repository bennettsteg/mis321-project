using CraftStore.Web.Data;
using CraftStore.Web.Services.Chat.Tools;
using CraftStore.Web.Services.Chat.Tools.Sql;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace CraftStore.Tests.Chat;

/// <summary>
/// Policy tool execution (issue #37, first <see cref="IChatTool"/>) against SQLite in memory, since only a
/// relational provider runs the model-authored parameterized SQL (as in
/// <see cref="CraftStore.Tests.CheckoutAtomicityTests"/>). EnsureCreated() applies
/// <see cref="CraftStore.Web.Data.SeedData"/>, including the "returns" and "exchanges" PolicyDocuments.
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

    /// <summary>
    /// `Key` is reserved in MySQL, so unquoted it fails there, which <see cref="SqlToolCallValidator"/> (structure
    /// only) can't catch and lenient SQLite hides - how this shipped broken. The guardrail is the tool's
    /// instructions: pin that the example backtick-quotes `Key` and never mentions a nonexistent "Topic" column.
    /// </summary>
    [Fact]
    public void GetDefinition_BacktickQuotesTheReservedKeyColumn()
    {
        var tool = new PolicyTool(NewContext());
        var definition = tool.GetDefinition();

        // The default JSON encoder escapes backticks, hiding them from a plain string search; the real payload is
        // decoded for the model.
        var jsonOptions = new System.Text.Json.JsonSerializerOptions
        {
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        };
        var schemaText = definition.Description +
            System.Text.Json.JsonSerializer.Serialize(definition.ParametersSchema, jsonOptions);

        Assert.Contains("`Key`", schemaText);
        Assert.DoesNotContain("Topic =", schemaText);
        Assert.DoesNotContain("Topic LIKE", schemaText);
    }
}
