using CraftStore.Web.Services.Chat.Tools.Sql;

namespace CraftStore.Tests.Chat.Sql;

public class SqlToolCallValidatorTests
{
    private static readonly SqlToolContract ProductLookupContract = new(
    [
        new SqlToolParameter("name", SqlParameterType.String, SqlParameterBindingMode.ContainsSearch),
        new SqlToolParameter("categoryId", SqlParameterType.Integer, SqlParameterBindingMode.ExactMatch),
        new SqlToolParameter("customerId", SqlParameterType.Integer, SqlParameterBindingMode.SystemReserved)
    ]);

    [Fact]
    public void Validate_WellFormedSelectWithDeclaredPlaceholders_Accepts()
    {
        var call = new SqlToolCallArguments(
            "SELECT Name, Price FROM Products WHERE Name LIKE @name AND CategoryId = @categoryId",
            new Dictionary<string, object?> { ["name"] = "paint", ["categoryId"] = 3 });

        var result = SqlToolCallValidator.Validate(call, ProductLookupContract);

        Assert.True(result.IsValid);
        Assert.Equal(call.QueryTemplate, result.Query);
        Assert.Equal("%paint%", result.BoundParameters!["name"]);
        Assert.Equal(3, result.BoundParameters!["categoryId"]);
    }

    [Fact]
    public void Validate_InlineStringLiteral_Rejects()
    {
        var call = new SqlToolCallArguments(
            "SELECT Name, Price FROM Products WHERE Name LIKE 'paint'",
            new Dictionary<string, object?>());

        var result = SqlToolCallValidator.Validate(call, ProductLookupContract);

        Assert.False(result.IsValid);
        Assert.Contains("literal", result.FailureReason);
    }

    [Fact]
    public void Validate_MultipleStatements_Rejects()
    {
        var call = new SqlToolCallArguments(
            "SELECT Name FROM Products WHERE Name LIKE @name; SELECT Name FROM Products WHERE CategoryId = @categoryId",
            new Dictionary<string, object?> { ["name"] = "paint", ["categoryId"] = 3 });

        var result = SqlToolCallValidator.Validate(call, ProductLookupContract);

        Assert.False(result.IsValid);
        Assert.Contains("one SQL statement", result.FailureReason);
    }

    [Fact]
    public void Validate_DisallowedStatementType_Rejects()
    {
        var call = new SqlToolCallArguments(
            "DELETE FROM Products WHERE CategoryId = @categoryId",
            new Dictionary<string, object?> { ["categoryId"] = 3 });

        var result = SqlToolCallValidator.Validate(call, ProductLookupContract);

        Assert.False(result.IsValid);
        Assert.Contains("not allowed", result.FailureReason);
    }

    [Fact]
    public void Validate_UndeclaredParameterName_Rejects()
    {
        var call = new SqlToolCallArguments(
            "SELECT Name FROM Products WHERE Name LIKE @name AND Brand = @brand",
            new Dictionary<string, object?> { ["name"] = "paint", ["brand"] = "Acme" });

        var result = SqlToolCallValidator.Validate(call, ProductLookupContract);

        Assert.False(result.IsValid);
        Assert.Contains("brand", result.FailureReason);
        Assert.Contains("not declared", result.FailureReason);
    }

    [Fact]
    public void Validate_SystemReservedParameterOverrideAttempt_Rejects()
    {
        var call = new SqlToolCallArguments(
            "SELECT Name FROM Products WHERE Name LIKE @name AND CustomerId = @customerId",
            new Dictionary<string, object?> { ["name"] = "paint", ["customerId"] = 42 });

        var result = SqlToolCallValidator.Validate(call, ProductLookupContract);

        Assert.False(result.IsValid);
        Assert.Contains("system-reserved", result.FailureReason);
    }

    [Fact]
    public void Validate_ContainsSearchValueAlreadyHasWildcard_Rejects()
    {
        var call = new SqlToolCallArguments(
            "SELECT Name FROM Products WHERE Name LIKE @name",
            new Dictionary<string, object?> { ["name"] = "%paint%" });

        var result = SqlToolCallValidator.Validate(call, ProductLookupContract);

        Assert.False(result.IsValid);
        Assert.Contains("wildcard", result.FailureReason);
    }

    [Fact]
    public void Validate_ColumnAlias_Rejects()
    {
        var call = new SqlToolCallArguments(
            "SELECT Name, Price AS cost FROM Products WHERE Name LIKE @name",
            new Dictionary<string, object?> { ["name"] = "paint" });

        var result = SqlToolCallValidator.Validate(call, ProductLookupContract);

        Assert.False(result.IsValid);
        Assert.Contains("alias", result.FailureReason);
    }
}
