using CraftStore.Web.Controllers.Admin;
using CraftStore.Web.Data;
using CraftStore.Web.Services;
using CraftStore.Web.Services.Auth;
using CraftStore.Web.Services.Carts;
using CraftStore.Web.Services.Chat;
using CraftStore.Web.Services.Media;
using CraftStore.Web.Services.Orders;
using CraftStore.Web.Services.Policies;
using Microsoft.EntityFrameworkCore;
using CraftStore.Web.Services.Chat.Providers;
using CraftStore.Web.Services.Chat.Tools;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddRazorPages();
builder.Services.AddOpenApi();

var connectionString = builder.Configuration.GetConnectionString("CraftStoreDb")
    ?? throw new InvalidOperationException("Missing ConnectionStrings:CraftStoreDb configuration.");

builder.Services.AddDbContext<CraftStoreDbContext>(options =>
    options.UseMySql(connectionString, ServerVersion.AutoDetect(connectionString)));

builder.Services.AddScoped<IProductCatalogService, ProductCatalogService>();
builder.Services.AddScoped<IPolicyService, PolicyService>();

// Picture bytes behind IProductImageStore live outside wwwroot in a configured, gitignored folder - see ADR 0006 and README.
builder.Services.AddSingleton<IProductImageStore>(_ =>
    new FileProductImageStore(ProductImageMedia.ResolveRoot(builder.Configuration, builder.Environment)));

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<ICartService, CartService>();
builder.Services.AddScoped<ICheckoutService, CheckoutService>();
builder.Services.AddScoped<IOrderLookupService, OrderLookupService>();

builder.Services.AddScoped<IPasswordHasher, BCryptPasswordHasher>();
builder.Services.AddScoped<IAuthService, AuthService>();

// Self-registering chat tools (issue #37): each implementation of IChatTool adds itself here. New tools (the
// Orders tool from issue #40/#41) are added with another line like this one, never by editing a shared
// dictionary. The pre-#37 hand-written ChatToolService is gone - PolicyTool, ProductsTool, and InventoryTool
// cover every question it used to answer.
builder.Services.AddScoped<IChatTool, PolicyTool>();
builder.Services.AddScoped<IChatTool, ProductsTool>();
builder.Services.AddScoped<IChatTool, InventoryTool>();
builder.Services.AddScoped<IChatTool, OrdersGuestLookupTool>();
builder.Services.AddScoped<IChatTool, OrdersCustomerTool>();

builder.Services.AddScoped<IChatOrchestrationService, ChatOrchestrationService>();
builder.Services.AddHttpClient<IChatModelClient, OllamaChatModelClient>(client =>
{
    var ollamaBaseUrl = builder.Configuration["Ollama:BaseUrl"] ?? "http://localhost:11434";
    client.BaseAddress = new Uri(ollamaBaseUrl);
    client.Timeout = TimeSpan.FromSeconds(60);
});

// Two cookie schemes, one per audience. Customer is the default (storefront pages); Staff is selected explicitly
// by the Staff policies, so a Customer cookie can never satisfy them and vice versa.
builder.Services.AddAuthentication(CustomerAuth.Scheme)
    .AddCookie(CustomerAuth.Scheme, CustomerAuth.ConfigureCookie)
    .AddCookie(StaffAuth.Scheme, StaffAuth.ConfigureCookie);
builder.Services.AddAuthorization(StaffAuth.ConfigureAuthorization);

// Unsafe Staff API calls carry the antiforgery token in this header (form posts still use the form field).
builder.Services.AddAntiforgery(options =>
{
    options.HeaderName = AdminApiController.AntiforgeryHeaderName;
    options.Cookie.HttpOnly = true;
    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
});

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();

    // The published dev Manager and Cashier exist only in Development; they are never in a migration.
    using var scope = app.Services.CreateScope();
    await DevStaffSeeder.EnsureSeededAsync(
        scope.ServiceProvider.GetRequiredService<CraftStoreDbContext>(),
        scope.ServiceProvider.GetRequiredService<IPasswordHasher>(),
        scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger(nameof(DevStaffSeeder)));

    // The standard 100-Product test/dev catalog exists only in Development; it is never in a migration (see SeedData).
    await ProductCatalogSeeder.EnsureSeededAsync(
        scope.ServiceProvider.GetRequiredService<CraftStoreDbContext>(),
        scope.ServiceProvider.GetRequiredService<IProductImageStore>(),
        scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger(nameof(ProductCatalogSeeder)));
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapRazorPages();
app.MapStaffPortal();
app.MapProductImages();

app.Run();

// Exposed for WebApplicationFactory<Program> in integration tests.
public partial class Program;
