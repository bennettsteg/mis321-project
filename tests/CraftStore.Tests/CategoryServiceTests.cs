using CraftStore.Web.Data;
using CraftStore.Web.Models;
using CraftStore.Web.Services;
using Microsoft.EntityFrameworkCore;

namespace CraftStore.Tests;

public class CategoryServiceTests
{
    [Fact]
    public async Task GetCategories_ReturnsAllCategoriesOrderedByName()
    {
        var options = new DbContextOptionsBuilder<CraftStoreDbContext>()
            .UseInMemoryDatabase(nameof(GetCategories_ReturnsAllCategoriesOrderedByName))
            .Options;
        await using var context = new CraftStoreDbContext(options);
        context.Categories.AddRange(
            new Category { Id = 1, Name = "Yarn" },
            new Category { Id = 2, Name = "Beads" }
        );
        await context.SaveChangesAsync();

        var service = new ProductCatalogService(context, new FakeProductImageStore());
        var result = await service.GetCategoriesAsync();

        Assert.Equal(new[] { "Beads", "Yarn" }, result.Select(c => c.Name));
    }
}
