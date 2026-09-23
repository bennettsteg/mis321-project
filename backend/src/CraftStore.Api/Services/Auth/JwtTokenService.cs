using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using CraftStore.Api.Models;
using Microsoft.IdentityModel.Tokens;

namespace CraftStore.Api.Services.Auth;

public class JwtTokenService(IConfiguration configuration) : IJwtTokenService
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromHours(12);

    private readonly string _issuer = configuration["Jwt:Issuer"] ?? "CraftStore.Api";
    private readonly string _audience = configuration["Jwt:Audience"] ?? "CraftStore.Frontend";

    private readonly SigningCredentials _signingCredentials = new(
        new SymmetricSecurityKey(Encoding.UTF8.GetBytes(
            configuration["Jwt:Secret"] ?? throw new InvalidOperationException("Missing Jwt:Secret configuration."))),
        SecurityAlgorithms.HmacSha256);

    public string CreateCustomerToken(Customer customer)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, customer.Id.ToString()),
            new(ClaimTypes.Email, customer.Email),
            new(ChatIdentityClaims.Tier, ChatIdentityClaims.TierCustomer)
        };

        return CreateToken(claims);
    }

    public string CreateStaffToken(Staff staff)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, staff.Id.ToString()),
            new(ClaimTypes.Email, staff.Email),
            new(ChatIdentityClaims.Tier, ChatIdentityClaims.TierStaff),
            new(ChatIdentityClaims.Role, staff.Role.ToString())
        };

        return CreateToken(claims);
    }

    private string CreateToken(List<Claim> claims)
    {
        var token = new JwtSecurityToken(
            issuer: _issuer,
            audience: _audience,
            claims: claims,
            expires: DateTime.UtcNow.Add(Lifetime),
            signingCredentials: _signingCredentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
