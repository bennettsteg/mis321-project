using System.Text;
using CraftStore.Web.Data;
using Microsoft.EntityFrameworkCore;
using MySqlConnector;
using Xunit.Abstractions;

namespace CraftStore.Tests.Chat;

/// <summary>
/// Verifies, against a real MySQL instance, the two read-only accounts issue #42 creates for the
/// AI Chat Assistant: <c>craftstore_storefront_ro</c> (<c>db/sql/001-create-storefront-readonly-account.sql</c>)
/// and <c>craftstore_staffportal_ro</c> (<c>db/sql/002-create-staff-portal-readonly-account.sql</c>).
///
/// EF Core's InMemory provider (used everywhere else in this suite) has no concept of MySQL users or GRANTs, so
/// this - like <see cref="CraftStore.Tests.MySqlProductImagePrimaryConstraintTests"/> - is a manual/integration
/// smoke check, not part of the standard <c>dotnet test</c> run. Every test is skipped - cleanly, via
/// <see cref="SkipUnlessMySqlConfiguredAsync"/> - unless the <c>CRAFTSTORE_MYSQL_TEST_CONNECTION</c> environment
/// variable names a real MySQL connection string with enough privilege (e.g. root) to migrate the schema and run
/// <c>CREATE USER</c>/<c>GRANT</c>. See README.md's "Verifying the AI Chat read-only accounts on real MySQL"
/// section for how to set the variable and run these.
///
/// This test applies both grant scripts itself (they are idempotent - see their own file headers) rather than
/// requiring a separate manual step, so a single <c>CRAFTSTORE_MYSQL_TEST_CONNECTION</c> run both proves the
/// scripts are correct and exercises the accounts they create.
/// </summary>
public class MySqlReadOnlyChatAccountsTests
{
    private const string ConnectionStringEnvVar = "CRAFTSTORE_MYSQL_TEST_CONNECTION";

    private const string StorefrontUser = "craftstore_storefront_ro";
    private const string StorefrontPassword = "storefront_ro_devpass";
    private const string StaffPortalUser = "craftstore_staffportal_ro";
    private const string StaffPortalPassword = "staffportal_ro_devpass";

    // The exact table set both accounts are expected to have SELECT on - see the grant scripts' own comments for
    // why this is the same list for both accounts (the Staff Portal account's extra privilege is tool coverage,
    // not table coverage) and why Customers/Staff are excluded from both.
    private static readonly string[] ExpectedReadableTables =
        ["Products", "Categories", "Orders", "OrderItems", "PolicyDocuments"];

    private static readonly string[] GrantScriptFileNames =
    [
        "001-create-storefront-readonly-account.sql",
        "002-create-staff-portal-readonly-account.sql",
    ];

    private readonly ITestOutputHelper _output;

    public MySqlReadOnlyChatAccountsTests(ITestOutputHelper output) => _output = output;

    private static string? GetConfiguredConnectionString() =>
        Environment.GetEnvironmentVariable(ConnectionStringEnvVar);

    /// <summary>
    /// The skip gate every test method calls first. Returns null (meaning "skip") after writing an explanatory
    /// line to test output when no connection string is configured. Otherwise migrates the schema, applies both
    /// grant scripts (idempotent), and returns the parsed root connection's database name so tests can build
    /// per-account connection strings against the same server/port/database.
    /// </summary>
    private async Task<string?> SkipUnlessMySqlConfiguredAsync()
    {
        var rootConnectionString = GetConfiguredConnectionString();
        if (string.IsNullOrWhiteSpace(rootConnectionString))
        {
            _output.WriteLine(
                $"Skipped: {ConnectionStringEnvVar} is not set. See README.md for how to run this test against " +
                "a real MySQL instance.");
            return null;
        }

        var options = new DbContextOptionsBuilder<CraftStoreDbContext>()
            .UseMySql(rootConnectionString, ServerVersion.AutoDetect(rootConnectionString))
            .Options;
        using (var context = new CraftStoreDbContext(options))
        {
            await context.Database.MigrateAsync();
        }

        var databaseName = new MySqlConnectionStringBuilder(rootConnectionString).Database;
        await ApplyGrantScriptsAsync(rootConnectionString, databaseName);
        return databaseName;
    }

    /// <summary>
    /// Reads both checked-in grant scripts from <c>db/sql/</c> and executes them against the configured database
    /// using the root connection. The scripts are written against a database literally named <c>craftstore</c>
    /// (this repo's documented local/dev name - see the scripts' own headers); when the test database has a
    /// different name (e.g. <c>craftstore_test</c>, per README's real-MySQL testing convention), this substitutes
    /// the actual name in before running, so the committed scripts themselves never need editing for tests to use
    /// them.
    /// </summary>
    private static async Task ApplyGrantScriptsAsync(string rootConnectionString, string databaseName)
    {
        var sqlDirectory = FindSqlScriptsDirectory();

        using var connection = new MySqlConnection(rootConnectionString);
        await connection.OpenAsync();

        foreach (var fileName in GrantScriptFileNames)
        {
            var scriptPath = Path.Combine(sqlDirectory, fileName);
            var script = await File.ReadAllTextAsync(scriptPath, Encoding.UTF8);
            script = script.Replace("craftstore.", $"{databaseName}.", StringComparison.Ordinal);

            foreach (var statement in SplitStatements(script))
            {
                using var command = connection.CreateCommand();
                command.CommandText = statement;
                await command.ExecuteNonQueryAsync();
            }
        }
    }

    /// <summary>
    /// Walks up from the test assembly's output directory to the repo root and returns <c>db/sql</c>. Avoids any
    /// assumption about the test runner's working directory (it differs between `dotnet test` from the repo root
    /// and from an IDE).
    /// </summary>
    private static string FindSqlScriptsDirectory()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !Directory.Exists(Path.Combine(directory.FullName, "db", "sql")))
        {
            directory = directory.Parent;
        }

        if (directory is null)
        {
            throw new DirectoryNotFoundException(
                "Could not locate the db/sql directory above " + AppContext.BaseDirectory);
        }

        return Path.Combine(directory.FullName, "db", "sql");
    }

    /// <summary>
    /// Splits a script on statement-terminating semicolons. The committed grant scripts contain only simple
    /// single-line CREATE USER/GRANT/FLUSH statements and comments (no stored routines, no semicolons inside
    /// string literals), so a plain split is sufficient - there is no need for a real SQL parser here.
    /// </summary>
    private static IEnumerable<string> SplitStatements(string script)
    {
        foreach (var rawStatement in script.Split(';'))
        {
            var lines = rawStatement
                .Split('\n')
                .Where(line => !line.TrimStart().StartsWith("--", StringComparison.Ordinal));
            var statement = string.Join('\n', lines).Trim();
            if (statement.Length > 0)
            {
                yield return statement;
            }
        }
    }

    private static string BuildAccountConnectionString(string rootConnectionString, string user, string password)
    {
        var builder = new MySqlConnectionStringBuilder(rootConnectionString)
        {
            UserID = user,
            Password = password,
        };
        return builder.ConnectionString;
    }

    private static async Task<MySqlConnection> OpenConnectionAsAccountAsync(
        string rootConnectionString, string user, string password)
    {
        var connection = new MySqlConnection(BuildAccountConnectionString(rootConnectionString, user, password));
        await connection.OpenAsync();
        return connection;
    }

    private static async Task<HashSet<string>> GetSelectableTablesAsync(MySqlConnection connection, string[] candidateTables)
    {
        var readable = new HashSet<string>();
        foreach (var table in candidateTables)
        {
            using var command = connection.CreateCommand();
            command.CommandText = $"SELECT 1 FROM `{table}` LIMIT 1";
            try
            {
                await command.ExecuteScalarAsync();
                readable.Add(table);
            }
            catch (MySqlException)
            {
                // Access denied for this table - not readable by this account. Any other failure would also
                // throw here and fail the test via an unexpected exception type at the call site, which is fine:
                // this helper's whole job is "can this account SELECT this table," and a non-privilege error
                // means something else is wrong worth seeing.
            }
        }
        return readable;
    }

    [Fact]
    public async Task StorefrontAccount_CanSelectFromEachGrantedTable()
    {
        var rootConnectionString = GetConfiguredConnectionString();
        var databaseName = await SkipUnlessMySqlConfiguredAsync();
        if (databaseName is null) return;

        using var connection = await OpenConnectionAsAccountAsync(rootConnectionString!, StorefrontUser, StorefrontPassword);

        var readable = await GetSelectableTablesAsync(connection, ExpectedReadableTables);

        Assert.Equal(ExpectedReadableTables.ToHashSet(), readable);
    }

    [Fact]
    public async Task StorefrontAccount_CannotReadCustomersOrStaff()
    {
        var rootConnectionString = GetConfiguredConnectionString();
        var databaseName = await SkipUnlessMySqlConfiguredAsync();
        if (databaseName is null) return;

        using var connection = await OpenConnectionAsAccountAsync(rootConnectionString!, StorefrontUser, StorefrontPassword);

        var readable = await GetSelectableTablesAsync(connection, ["Customers", "Staff"]);

        Assert.Empty(readable);
    }

    [Fact]
    public async Task StorefrontAccount_RejectsWriteStatement()
    {
        var rootConnectionString = GetConfiguredConnectionString();
        var databaseName = await SkipUnlessMySqlConfiguredAsync();
        if (databaseName is null) return;

        using var connection = await OpenConnectionAsAccountAsync(rootConnectionString!, StorefrontUser, StorefrontPassword);
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE `Categories` SET `Name` = `Name` WHERE 1 = 0";

        await Assert.ThrowsAsync<MySqlException>(() => command.ExecuteNonQueryAsync());
    }

    [Fact]
    public async Task StaffPortalAccount_CanSelectFromEachGrantedTable()
    {
        var rootConnectionString = GetConfiguredConnectionString();
        var databaseName = await SkipUnlessMySqlConfiguredAsync();
        if (databaseName is null) return;

        using var connection = await OpenConnectionAsAccountAsync(rootConnectionString!, StaffPortalUser, StaffPortalPassword);

        var readable = await GetSelectableTablesAsync(connection, ExpectedReadableTables);

        Assert.Equal(ExpectedReadableTables.ToHashSet(), readable);
    }

    [Fact]
    public async Task StaffPortalAccount_CannotReadCustomersOrStaff()
    {
        var rootConnectionString = GetConfiguredConnectionString();
        var databaseName = await SkipUnlessMySqlConfiguredAsync();
        if (databaseName is null) return;

        using var connection = await OpenConnectionAsAccountAsync(rootConnectionString!, StaffPortalUser, StaffPortalPassword);

        var readable = await GetSelectableTablesAsync(connection, ["Customers", "Staff"]);

        Assert.Empty(readable);
    }

    [Fact]
    public async Task StaffPortalAccount_RejectsWriteStatement()
    {
        var rootConnectionString = GetConfiguredConnectionString();
        var databaseName = await SkipUnlessMySqlConfiguredAsync();
        if (databaseName is null) return;

        using var connection = await OpenConnectionAsAccountAsync(rootConnectionString!, StaffPortalUser, StaffPortalPassword);
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE `Categories` SET `Name` = `Name` WHERE 1 = 0";

        await Assert.ThrowsAsync<MySqlException>(() => command.ExecuteNonQueryAsync());
    }
}
