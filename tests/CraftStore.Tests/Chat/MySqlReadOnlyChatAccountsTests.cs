using System.Text;
using CraftStore.Web.Data;
using Microsoft.EntityFrameworkCore;
using MySqlConnector;
using Xunit.Abstractions;

namespace CraftStore.Tests.Chat;

/// <summary>
/// Verifies on real MySQL the two read-only chat accounts of issue #42: <c>craftstore_storefront_ro</c>
/// (<c>db/sql/001-create-storefront-readonly-account.sql</c>) and <c>craftstore_staffportal_ro</c>
/// (<c>db/sql/002-create-staff-portal-readonly-account.sql</c>).
/// InMemory has no users or GRANTs, so like <see cref="CraftStore.Tests.MySqlProductImagePrimaryConstraintTests"/>
/// this is a manual check. Tests skip (<see cref="SkipUnlessMySqlConfiguredAsync"/>) unless
/// <c>CRAFTSTORE_MYSQL_TEST_CONNECTION</c> names a connection able to migrate, <c>CREATE USER</c> and <c>GRANT</c>
/// (e.g. root); see README.md "Verifying the AI Chat read-only accounts on real MySQL".
/// The test applies both idempotent grant scripts itself, so one run proves both scripts and accounts.
/// </summary>
public class MySqlReadOnlyChatAccountsTests
{
    private const string ConnectionStringEnvVar = "CRAFTSTORE_MYSQL_TEST_CONNECTION";

    private const string StorefrontUser = "craftstore_storefront_ro";
    private const string StorefrontPassword = "storefront_ro_devpass";
    private const string StaffPortalUser = "craftstore_staffportal_ro";
    private const string StaffPortalPassword = "staffportal_ro_devpass";

    // Tables both accounts should have SELECT on. Why both match and exclude Customers/Staff: see the grant scripts.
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
    /// Skip gate: returns null (after logging why) if unconfigured. Else migrates, applies both grant scripts and
    /// returns the root connection's database name for building per-account strings.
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
    /// Runs both <c>db/sql/</c> scripts as root. They target database <c>craftstore</c>, so the test database's name
    /// (e.g. <c>craftstore_test</c>) is substituted first, leaving committed scripts unedited.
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
    /// Walks up from the test output directory to find <c>db/sql</c>, since the working directory varies between CLI
    /// and IDE.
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
    /// A plain semicolon split suffices: the scripts have only simple CREATE USER/GRANT/FLUSH statements and
    /// comments (no routines or semicolons in strings).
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
                // Access denied: this account can't read the table. Other errors still fail the test, which is right
                // since they mean something else is wrong.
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
