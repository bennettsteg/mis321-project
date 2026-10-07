using System.Text;
using CraftStore.Web.Data;
using CraftStore.Web.Services;
using CraftStore.Web.Services.Auth;
using CraftStore.Web.Services.Chat;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddRazorPages();
builder.Services.AddOpenApi();

var connectionString = builder.Configuration.GetConnectionString("CraftStoreDb")
    ?? throw new InvalidOperationException("Missing ConnectionStrings:CraftStoreDb configuration.");

builder.Services.AddDbContext<CraftStoreDbContext>(options =>
    options.UseMySql(connectionString, ServerVersion.AutoDetect(connectionString)));

builder.Services.AddScoped<IProductCatalogService, ProductCatalogService>();

builder.Services.AddScoped<IPasswordHasher, BCryptPasswordHasher>();
builder.Services.AddSingleton<IJwtTokenService, JwtTokenService>();
builder.Services.AddScoped<IAuthService, AuthService>();

builder.Services.AddScoped<IChatToolService, ChatToolService>();
builder.Services.AddScoped<IChatOrchestrationService, ChatOrchestrationService>();
builder.Services.AddHttpClient<IChatModelClient, OllamaChatModelClient>(client =>
{
    var ollamaBaseUrl = builder.Configuration["Ollama:BaseUrl"] ?? "http://localhost:11434";
    client.BaseAddress = new Uri(ollamaBaseUrl);
    client.Timeout = TimeSpan.FromSeconds(60);
});

var jwtSecret = builder.Configuration["Jwt:Secret"]
    ?? throw new InvalidOperationException("Missing Jwt:Secret configuration.");
var jwtIssuer = builder.Configuration["Jwt:Issuer"] ?? "CraftStore.Web";
var jwtAudience = builder.Configuration["Jwt:Audience"] ?? "CraftStore.Frontend";

// Customers authenticate with the cookie scheme (the default, used by the storefront). The JWT bearer scheme
// remains only for the staff login JSON endpoint until the Staff cookie scheme replaces it.
builder.Services.AddAuthentication(CustomerAuth.Scheme)
    .AddCookie(CustomerAuth.Scheme, CustomerAuth.ConfigureCookie)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtIssuer,
            ValidateAudience = true,
            ValidAudience = jwtAudience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSecret)),
            ValidateLifetime = true
        };
    });
builder.Services.AddAuthorization();

var frontendOrigin = builder.Configuration["Frontend:Origin"] ?? "http://localhost:5500";
builder.Services.AddCors(options =>
{
    options.AddPolicy("Frontend", policy =>
        policy.WithOrigins(frontendOrigin).AllowAnyHeader().AllowAnyMethod());
});

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseCors("Frontend");
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapRazorPages();

app.Run();

// Exposed for WebApplicationFactory<Program> in integration tests.
public partial class Program;
