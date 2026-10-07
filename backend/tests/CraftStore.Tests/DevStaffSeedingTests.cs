using CraftStore.Web.Models;
using Microsoft.EntityFrameworkCore;

namespace CraftStore.Tests;

/// <summary>
/// The published dev Manager and Cashier exist only when the host runs in Development: they are never part of the
/// model's HasData seed (and so never in a migration), because their passwords are public in the README.
/// </summary>
public class DevStaffSeedingTests
{
    private sealed class ProductionFactory : CraftStoreWebApplicationFactory
    {
        protected override string EnvironmentName => "Production";
    }

    private sealed class RestartedHostFactory(string databaseName) : CraftStoreWebApplicationFactory(databaseName);

    [Fact]
    public async Task Production_HasNoStaffAndTheDevCredentialsDoNotSignIn()
    {
        using var factory = new ProductionFactory();

        await factory.SeedAsync(async db => Assert.Empty(await db.Staff.ToListAsync()));

        var response = await factory.CreateBrowser().SubmitFormAsync("/admin/login", new Dictionary<string, string>
        {
            ["Input.Email"] = StaffAuthTests.SeededManagerEmail,
            ["Input.Password"] = StaffAuthTests.SeededManagerPassword
        });
        Assert.Null(StaffAuthTests.StaffSetCookie(response));
    }

    [Fact]
    public async Task Development_SeedsTheDevManagerAndCashierWithTheirRoles()
    {
        using var factory = new CraftStoreWebApplicationFactory();

        await factory.SeedAsync(async db =>
        {
            var staff = await db.Staff.ToListAsync();
            Assert.Equal(StaffRole.Manager, staff.Single(s => s.Email == StaffAuthTests.SeededManagerEmail).Role);
            Assert.Equal(StaffRole.Cashier, staff.Single(s => s.Email == StaffAuthTests.SeededCashierEmail).Role);
        });
    }

    [Fact]
    public async Task Development_SeedingIsIdempotentAcrossHostRestarts()
    {
        using var first = new CraftStoreWebApplicationFactory();
        await first.SeedAsync(_ => Task.CompletedTask); // forces the first host to boot

        using var restarted = new RestartedHostFactory(first.DatabaseName);
        await restarted.SeedAsync(async db => Assert.Equal(2, await db.Staff.CountAsync()));
    }
}
