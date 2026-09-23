using CraftStore.Api.Data;
using CraftStore.Api.Models;
using CraftStore.Api.Services.Auth;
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
        new(context, new BCryptPasswordHasher(), new FakeJwtTokenService());

    [Fact]
    public async Task RegisterCustomer_StoresHashedPasswordNotPlaintext()
    {
        await using var context = CreateContext(nameof(RegisterCustomer_StoresHashedPasswordNotPlaintext));
        var service = CreateService(context);

        var result = await service.RegisterCustomerAsync("shopper@example.com", "correct horse battery staple");

        Assert.True(result.Success);
        var customer = await context.Customers.SingleAsync();
        Assert.NotEqual("correct horse battery staple", customer.PasswordHash);
        Assert.True(BCrypt.Net.BCrypt.Verify("correct horse battery staple", customer.PasswordHash));
    }

    [Fact]
    public async Task RegisterCustomer_DuplicateEmail_IsRejected()
    {
        await using var context = CreateContext(nameof(RegisterCustomer_DuplicateEmail_IsRejected));
        var service = CreateService(context);
        await service.RegisterCustomerAsync("shopper@example.com", "password1");

        var result = await service.RegisterCustomerAsync("shopper@example.com", "password2");

        Assert.False(result.Success);
        Assert.Single(context.Customers);
    }

    [Fact]
    public async Task LoginCustomer_WithCorrectPassword_Succeeds()
    {
        await using var context = CreateContext(nameof(LoginCustomer_WithCorrectPassword_Succeeds));
        var service = CreateService(context);
        await service.RegisterCustomerAsync("shopper@example.com", "correct-password");

        var result = await service.LoginCustomerAsync("shopper@example.com", "correct-password");

        Assert.True(result.Success);
        Assert.NotNull(result.Response);
    }

    [Fact]
    public async Task LoginCustomer_WithWrongPassword_Fails()
    {
        await using var context = CreateContext(nameof(LoginCustomer_WithWrongPassword_Fails));
        var service = CreateService(context);
        await service.RegisterCustomerAsync("shopper@example.com", "correct-password");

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
        var service = new AuthService(context, hasher, new FakeJwtTokenService());

        var result = await service.LoginStaffAsync("manager@craftstore.test", "Manager123!");

        Assert.True(result.Success);
    }

    [Fact]
    public async Task LoginStaff_WithWrongPassword_Fails()
    {
        await using var context = CreateContext(nameof(LoginStaff_WithWrongPassword_Fails));
        var hasher = new BCryptPasswordHasher();
        context.Staff.Add(new Staff { Email = "manager@craftstore.test", PasswordHash = hasher.Hash("Manager123!"), Role = StaffRole.Manager });
        await context.SaveChangesAsync();
        var service = new AuthService(context, hasher, new FakeJwtTokenService());

        var result = await service.LoginStaffAsync("manager@craftstore.test", "wrong-password");

        Assert.False(result.Success);
    }

    private class FakeJwtTokenService : IJwtTokenService
    {
        public string CreateCustomerToken(Customer customer) => $"fake-customer-token:{customer.Email}";
        public string CreateStaffToken(Staff staff) => $"fake-staff-token:{staff.Email}";
    }
}
