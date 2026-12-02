using CraftStore.Web.Data;
using CraftStore.Web.Models;
using CraftStore.Web.Services.Auth;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace CraftStore.Tests;

/// <summary>
/// Boots the real host in-process with MySQL swapped for InMemory (one database per factory), required config
/// supplied and Seed* user helpers.
/// </summary>
public class CraftStoreWebApplicationFactory : WebApplicationFactory<Program>
{
    private static readonly IPasswordHasher Hasher = new BCryptPasswordHasher();
    private readonly string _databaseName;
    private readonly string _productImagesRoot = Path.Combine(Path.GetTempPath(), $"craftstore-tests-images-{Guid.NewGuid():N}");

    public CraftStoreWebApplicationFactory() : this($"CraftStoreTests-{Guid.NewGuid():N}")
    {
    }

    /// <summary>Lets a second host attach to the same in-memory database, as a restarted server would.</summary>
    protected CraftStoreWebApplicationFactory(string databaseName) => _databaseName = databaseName;

    public string DatabaseName => _databaseName;

    /// <summary>
    /// "ProductImages:Root" for this host (<c>ProductImageMedia.ResolveRoot</c>): a fresh temp folder per factory,
    /// so tests never write into the repo. Tests may write files here to exercise the media endpoint directly.
    /// </summary>
    public string ProductImagesRoot => _productImagesRoot;

    /// <summary>The hosting environment the app boots in; Development unless a derived factory says otherwise.</summary>
    protected virtual string EnvironmentName => "Development";

    /// <summary>Whether the host seeds the dev order history (see <c>OrderHistorySeeder</c>); off by default in tests.</summary>
    protected virtual bool SeedOrderHistory => false;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(EnvironmentName);

        // Program.cs requires this at startup; the value only needs to be well-formed.
        builder.UseSetting("ConnectionStrings:CraftStoreDb", "Server=unused;Database=unused;Uid=unused;Pwd=unused");

        // Program.cs also requires the two chat connection strings (issue #43). No real MySQL is used: both chat
        // contexts share the main context's InMemory database, so seeded data is visible to them.
        builder.UseSetting("ConnectionStrings:CraftStoreChatStorefrontRo", "Server=unused;Database=unused;Uid=unused;Pwd=unused");
        builder.UseSetting("ConnectionStrings:CraftStoreChatStaffPortalRo", "Server=unused;Database=unused;Uid=unused;Pwd=unused");

        // Overrides appsettings.Development.json's "ProductImageStorage" so tests never write real files into the repo.
        builder.UseSetting("ProductImages:Root", _productImagesRoot);

        // Tests count Orders exactly, so the dev order history is off unless a derived factory turns it on.
        builder.UseSetting(OrderHistorySeeder.EnabledSetting, SeedOrderHistory ? "true" : "false");

        builder.ConfigureServices(services =>
        {
            RemoveMySqlRegistration<CraftStoreDbContext>(services);
            RemoveMySqlRegistration<ChatStorefrontDbContext>(services);
            RemoveMySqlRegistration<ChatStaffPortalDbContext>(services);

            services.AddDbContext<CraftStoreDbContext>(options => options.UseInMemoryDatabase(_databaseName));
            services.AddDbContext<ChatStorefrontDbContext>(options => options.UseInMemoryDatabase(_databaseName));
            services.AddDbContext<ChatStaffPortalDbContext>(options => options.UseInMemoryDatabase(_databaseName));

            // Exposes the test-only controllers in this assembly (e.g. an authenticated /api endpoint).
            services.AddControllers().AddApplicationPart(typeof(CraftStoreWebApplicationFactory).Assembly);

            ConfigureTestServices(services);
        });
    }

    // Drops the MySQL registration for the given DbContext type (EF Core 9 keeps it in several descriptors).
    private static void RemoveMySqlRegistration<TContext>(IServiceCollection services) where TContext : DbContext
    {
        var efDescriptors = services
            .Where(d => d.ServiceType == typeof(DbContextOptions<TContext>)
                || d.ServiceType == typeof(DbContextOptions)
                || IsOptionsConfigurationFor<TContext>(d.ServiceType))
            .ToList();
        foreach (var descriptor in efDescriptors)
        {
            services.Remove(descriptor);
        }
    }

    /// <summary>Hook for derived factories to swap services (e.g. a recording chat orchestrator).</summary>
    protected virtual void ConfigureTestServices(IServiceCollection services)
    {
    }

    // EF Core 9 registers providers via IDbContextOptionsConfiguration<TContext>, which isn't publicly nameable, so
    // match by generic shape.
    private static bool IsOptionsConfigurationFor<TContext>(Type serviceType) =>
        serviceType.IsGenericType
        && serviceType.Name.StartsWith("IDbContextOptionsConfiguration", StringComparison.Ordinal)
        && serviceType.GenericTypeArguments.Contains(typeof(TContext));

    protected override IHost CreateHost(IHostBuilder builder)
    {
        var host = base.CreateHost(builder);

        // Creates schema and HasData seed (categories, products, policies); the host seeds dev Staff itself.
        using var scope = host.Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<CraftStoreDbContext>().Database.EnsureCreated();

        return host;
    }

    /// <summary>Runs arbitrary arrange logic against the test database.</summary>
    public async Task SeedAsync(Func<CraftStoreDbContext, Task> seed)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CraftStoreDbContext>();
        await seed(db);
        await db.SaveChangesAsync();
    }

    public Task SeedCustomerAsync(string email, string password, string name = "Test Shopper") =>
        SeedAsync(db =>
        {
            db.Customers.Add(new Customer { Name = name, Email = email, PasswordHash = Hasher.Hash(password) });
            return Task.CompletedTask;
        });

    public Task SeedStaffAsync(string email, string password, StaffRole role) =>
        SeedAsync(db =>
        {
            db.Staff.Add(new Staff { Email = email, PasswordHash = Hasher.Hash(password), Role = role });
            return Task.CompletedTask;
        });
}
