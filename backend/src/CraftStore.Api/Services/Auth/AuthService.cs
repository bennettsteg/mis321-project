using CraftStore.Api.Contracts.Auth;
using CraftStore.Api.Data;
using CraftStore.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace CraftStore.Api.Services.Auth;

public class AuthService(CraftStoreDbContext context, IPasswordHasher passwordHasher, IJwtTokenService jwtTokenService) : IAuthService
{
    public async Task<AuthResult> RegisterCustomerAsync(string email, string password)
    {
        var normalizedEmail = email.Trim().ToLowerInvariant();

        var emailTaken = await context.Customers.AnyAsync(c => c.Email == normalizedEmail);
        if (emailTaken)
            return AuthResult.Fail("An account with that email already exists.");

        var customer = new Customer
        {
            Email = normalizedEmail,
            PasswordHash = passwordHasher.Hash(password)
        };

        context.Customers.Add(customer);
        await context.SaveChangesAsync();

        var token = jwtTokenService.CreateCustomerToken(customer);
        return AuthResult.Ok(new AuthResponseDto(token, customer.Email));
    }

    public async Task<AuthResult> LoginCustomerAsync(string email, string password)
    {
        var normalizedEmail = email.Trim().ToLowerInvariant();
        var customer = await context.Customers.FirstOrDefaultAsync(c => c.Email == normalizedEmail);

        if (customer is null || !passwordHasher.Verify(password, customer.PasswordHash))
            return AuthResult.Fail("Invalid email or password.");

        var token = jwtTokenService.CreateCustomerToken(customer);
        return AuthResult.Ok(new AuthResponseDto(token, customer.Email));
    }

    public async Task<AuthResult> LoginStaffAsync(string email, string password)
    {
        var normalizedEmail = email.Trim().ToLowerInvariant();
        var staff = await context.Staff.FirstOrDefaultAsync(s => s.Email == normalizedEmail);

        if (staff is null || !passwordHasher.Verify(password, staff.PasswordHash))
            return AuthResult.Fail("Invalid email or password.");

        var token = jwtTokenService.CreateStaffToken(staff);
        return AuthResult.Ok(new AuthResponseDto(token, staff.Email));
    }
}
