using CraftStore.Web.Data;
using CraftStore.Web.Models;
using CraftStore.Web.Services.Auth;
using Microsoft.EntityFrameworkCore;

namespace CraftStore.Tests;

public class AuthServiceTests
{
    private static CraftStoreDbContext CreateContext(string dbName)
    {
        var options = new DbContextOptionsBuilder<CraftStoreDbContext>()
            .UseInMemoryDatabase(dbName)
            .Options;
        return new CraftStoreDbContext(options);
    }

    private static AuthService CreateService(CraftStoreDbContext context) =>
        new(context, new BCryptPasswordHasher());

    [Fact]
    public async Task RegisterCustomer_StoresHashedPasswordNotPlaintext()
    {
        await using var context = CreateContext(nameof(RegisterCustomer_StoresHashedPasswordNotPlaintext));
        var service = CreateService(context);

        var result = await service.RegisterCustomerAsync("Sam Shopper", "shopper@example.com", "correct horse battery staple");

        Assert.True(result.Success);
        var customer = await context.Customers.SingleAsync();
        Assert.NotEqual("correct horse battery staple", customer.PasswordHash);
        Assert.True(BCrypt.Net.BCrypt.Verify("correct horse battery staple", customer.PasswordHash));
    }

    [Fact]
    public async Task RegisterCustomer_StoresTheTrimmedName()
    {
        await using var context = CreateContext(nameof(RegisterCustomer_StoresTheTrimmedName));
        var service = CreateService(context);

        var result = await service.RegisterCustomerAsync("  Sam Shopper ", "shopper@example.com", "password1");

        Assert.Equal("Sam Shopper", result.Customer?.Name);
        Assert.Equal("Sam Shopper", (await context.Customers.SingleAsync()).Name);
    }

    [Fact]
    public async Task RegisterCustomer_DuplicateEmail_IsRejected()
    {
        await using var context = CreateContext(nameof(RegisterCustomer_DuplicateEmail_IsRejected));
        var service = CreateService(context);
        await service.RegisterCustomerAsync("Sam Shopper", "shopper@example.com", "password1");

        var result = await service.RegisterCustomerAsync("Sam Shopper", "shopper@example.com", "password2");

        Assert.False(result.Success);
        Assert.Single(context.Customers);
    }

    [Fact]
    public async Task LoginCustomer_WithCorrectPassword_Succeeds()
    {
        await using var context = CreateContext(nameof(LoginCustomer_WithCorrectPassword_Succeeds));
        var service = CreateService(context);
        await service.RegisterCustomerAsync("Sam Shopper", "shopper@example.com", "correct-password");

        var result = await service.LoginCustomerAsync("shopper@example.com", "correct-password");

        Assert.True(result.Success);
        Assert.Equal("shopper@example.com", result.Customer?.Email);
    }

    [Fact]
    public async Task LoginCustomer_WithWrongPassword_Fails()
    {
        await using var context = CreateContext(nameof(LoginCustomer_WithWrongPassword_Fails));
        var service = CreateService(context);
        await service.RegisterCustomerAsync("Sam Shopper", "shopper@example.com", "correct-password");

        var result = await service.LoginCustomerAsync("shopper@example.com", "wrong-password");

        Assert.False(result.Success);
    }

    [Fact]
    public async Task LoginStaff_WithCorrectPassword_Succeeds()
    {
        await using var context = CreateContext(nameof(LoginStaff_WithCorrectPassword_Succeeds));
        var hasher = new BCryptPasswordHasher();
        context.Staff.Add(new Staff { Email = "manager@craftstore.test", PasswordHash = hasher.Hash("Manager123!"), Role = StaffRole.Manager });
        await context.SaveChangesAsync();
        var service = new AuthService(context, hasher);

        var result = await service.LoginStaffAsync("manager@craftstore.test", "Manager123!");

        Assert.True(result.Success);
        Assert.Equal(StaffRole.Manager, result.Staff?.Role);
    }

    [Fact]
    public async Task LoginStaff_WithWrongPassword_Fails()
    {
        await using var context = CreateContext(nameof(LoginStaff_WithWrongPassword_Fails));
        var hasher = new BCryptPasswordHasher();
        context.Staff.Add(new Staff { Email = "manager@craftstore.test", PasswordHash = hasher.Hash("Manager123!"), Role = StaffRole.Manager });
        await context.SaveChangesAsync();
        var service = new AuthService(context, hasher);

        var result = await service.LoginStaffAsync("manager@craftstore.test", "wrong-password");

        Assert.False(result.Success);
    }
}
