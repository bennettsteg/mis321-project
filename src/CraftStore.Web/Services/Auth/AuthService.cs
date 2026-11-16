using CraftStore.Web.Data;
using CraftStore.Web.Models;
using Microsoft.EntityFrameworkCore;

namespace CraftStore.Web.Services.Auth;

public class AuthService(CraftStoreDbContext context, IPasswordHasher passwordHasher) : IAuthService
{
    public async Task<CustomerAuthResult> RegisterCustomerAsync(string name, string email, string password)
    {
        var normalizedEmail = email.Trim().ToLowerInvariant();

        var emailTaken = await context.Customers.AnyAsync(c => c.Email == normalizedEmail);
        if (emailTaken)
            return CustomerAuthResult.Fail("An account with that email already exists.");

        var customer = new Customer
        {
            Name = name.Trim(),
            Email = normalizedEmail,
            PasswordHash = passwordHasher.Hash(password)
        };

        context.Customers.Add(customer);
        await context.SaveChangesAsync();

        return CustomerAuthResult.Ok(customer);
    }

    public async Task<CustomerAuthResult> LoginCustomerAsync(string email, string password)
    {
        var normalizedEmail = email.Trim().ToLowerInvariant();
        var customer = await context.Customers.FirstOrDefaultAsync(c => c.Email == normalizedEmail);

        if (customer is null || !passwordHasher.Verify(password, customer.PasswordHash))
            return CustomerAuthResult.Fail("Invalid email or password.");

        return CustomerAuthResult.Ok(customer);
    }

    public async Task<StaffAuthResult> LoginStaffAsync(string email, string password)
    {
        var normalizedEmail = email.Trim().ToLowerInvariant();
        var staff = await context.Staff.FirstOrDefaultAsync(s => s.Email == normalizedEmail);

        if (staff is null || !passwordHasher.Verify(password, staff.PasswordHash))
            return StaffAuthResult.Fail("Invalid email or password.");

        return StaffAuthResult.Ok(staff);
    }
}
