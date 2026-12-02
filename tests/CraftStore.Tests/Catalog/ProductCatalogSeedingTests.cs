using Microsoft.EntityFrameworkCore;

namespace CraftStore.Tests;

/// <summary>
/// The Development host seeds the standard catalog itself (Program.cs), like dev Staff accounts, never via
/// migrations.
/// </summary>
public class ProductCatalogSeedingTests
{
    private sealed class ProductionFactory : CraftStoreWebApplicationFactory
    {
        protected override string EnvironmentName => "Production";
    }

    private sealed class RestartedHostFactory(string databaseName) : CraftStoreWebApplicationFactory(databaseName);

    [Fact]
    public async Task Production_HasNoStandardCatalogProducts()
    {
        using var factory = new ProductionFactory();

        await factory.SeedAsync(async db => Assert.Empty(await db.Products.ToListAsync()));
    }

    [Fact]
    public async Task Development_SeedsTheFullHundredProductCatalogAtStartup()
    {
        using var factory = new CraftStoreWebApplicationFactory();

        await factory.SeedAsync(async db =>
        {
            var ids = await db.Products.Select(p => p.Id).OrderBy(id => id).ToListAsync();
            Assert.Equal(Enumerable.Range(1, 100), ids);
        });
    }

    [Fact]
    public async Task Development_SeedingIsIdempotentAcrossHostRestarts()
    {
        using var first = new CraftStoreWebApplicationFactory();
        await first.SeedAsync(_ => Task.CompletedTask); // forces the first host to boot

        using var restarted = new RestartedHostFactory(first.DatabaseName);
        await restarted.SeedAsync(async db => Assert.Equal(100, await db.Products.CountAsync()));
    }
}
