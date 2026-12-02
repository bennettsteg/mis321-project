using CraftStore.Web.Controllers.Admin;
using CraftStore.Web.Data;
using CraftStore.Web.Services;
using CraftStore.Web.Services.Admin;
using CraftStore.Web.Services.Auth;
using CraftStore.Web.Services.Carts;
using CraftStore.Web.Services.Chat;
using CraftStore.Web.Services.Inventory;
using CraftStore.Web.Services.Customers;
using CraftStore.Web.Services.Media;
using CraftStore.Web.Services.Orders;
using CraftStore.Web.Services.Policies;
using CraftStore.Web.Services.Products;
using CraftStore.Web.Services.Reporting;
using CraftStore.Web.Services.Reporting.Export;
using Microsoft.EntityFrameworkCore;
using CraftStore.Web.Services.Chat.Providers;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddRazorPages();
builder.Services.AddOpenApi();

var connectionString = builder.Configuration.GetConnectionString("CraftStoreDb")
    ?? throw new InvalidOperationException("Missing ConnectionStrings:CraftStoreDb configuration.");

builder.Services.AddDbContext<CraftStoreDbContext>(options =>
    options.UseMySql(connectionString, ServerVersion.AutoDetect(connectionString)));

// Issue #42/#43: each chat endpoint runs tools under its own read-only MySQL account, never the privileged
// CraftStoreDb one above. The two CraftStoreDbContext subclasses exist only to take separate connection strings (see
// db/sql/001 and 002 for the accounts).
var storefrontChatConnectionString = builder.Configuration.GetConnectionString("CraftStoreChatStorefrontRo")
    ?? throw new InvalidOperationException("Missing ConnectionStrings:CraftStoreChatStorefrontRo configuration.");
var staffPortalChatConnectionString = builder.Configuration.GetConnectionString("CraftStoreChatStaffPortalRo")
    ?? throw new InvalidOperationException("Missing ConnectionStrings:CraftStoreChatStaffPortalRo configuration.");

builder.Services.AddDbContext<ChatStorefrontDbContext>(options =>
    options.UseMySql(storefrontChatConnectionString, ServerVersion.AutoDetect(storefrontChatConnectionString)));
builder.Services.AddDbContext<ChatStaffPortalDbContext>(options =>
    options.UseMySql(staffPortalChatConnectionString, ServerVersion.AutoDetect(staffPortalChatConnectionString)));

builder.Services.AddScoped<IProductCatalogService, ProductCatalogService>();
builder.Services.AddScoped<IPolicyService, PolicyService>();

// Product picture bytes live outside wwwroot in a configured, gitignored folder - ADR 0006, README.
builder.Services.AddSingleton<IProductImageStore>(_ =>
    new FileProductImageStore(ProductImageMedia.ResolveRoot(builder.Configuration, builder.Environment)));

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<ICartService, CartService>();
builder.Services.AddScoped<ICheckoutService, CheckoutService>();
builder.Services.AddScoped<IOrderLookupService, OrderLookupService>();
builder.Services.AddScoped<ICustomerLookupService, CustomerLookupService>();
builder.Services.AddScoped<IProductAdminService, ProductAdminService>();
builder.Services.AddScoped<IReorderService, ReorderService>();
builder.Services.AddSingleton<StoreCalendar>();
builder.Services.AddScoped<IReportingService, ReportingService>();
// Report exports: one writer per file format, all stateless; the export service picks one by ReportFormat.
builder.Services.AddSingleton<IReportWriter, CsvReportWriter>();
builder.Services.AddSingleton<IReportWriter, XlsxReportWriter>();
builder.Services.AddSingleton<IReportWriter, PdfReportWriter>();
builder.Services.AddScoped<IInventoryExportService, InventoryExportService>();

builder.Services.AddScoped<IPasswordHasher, BCryptPasswordHasher>();
builder.Services.AddScoped<IAuthService, AuthService>();

// Issue #43: each chat endpoint has its own orchestration instance, with tool sets decided solely by ChatToolSets.
// This replaces flat IChatTool registrations (issue #37), since one IEnumerable<IChatTool> can't give two instances
// of a tool different DbContexts. ChatOrchestrationService still does per-tool tier gating (IChatTool.AllowedTiers).
builder.Services.AddHttpClient<IChatModelClient, OllamaChatModelClient>(client =>
{
    var ollamaBaseUrl = builder.Configuration["Ollama:BaseUrl"] ?? "http://localhost:11434";
    client.BaseAddress = new Uri(ollamaBaseUrl);
    client.Timeout = TimeSpan.FromSeconds(60);
});

builder.Services.AddScoped<IStorefrontChatOrchestrationService>(sp => new StorefrontChatOrchestrationService(
    sp.GetRequiredService<IChatModelClient>(),
    ChatToolSets.ForStorefront(sp.GetRequiredService<ChatStorefrontDbContext>()),
    sp.GetRequiredService<ILogger<ChatOrchestrationService>>()));

builder.Services.AddScoped<IStaffPortalChatOrchestrationService>(sp => new StaffPortalChatOrchestrationService(
    sp.GetRequiredService<IChatModelClient>(),
    ChatToolSets.ForStaffPortal(sp.GetRequiredService<ChatStaffPortalDbContext>()),
    sp.GetRequiredService<ILogger<ChatOrchestrationService>>()));

// Two cookie schemes, one per audience: Customer is default, Staff policies select Staff explicitly, so neither
// cookie satisfies the other.
builder.Services.AddAuthentication(CustomerAuth.Scheme)
    .AddCookie(CustomerAuth.Scheme, CustomerAuth.ConfigureCookie)
    .AddCookie(StaffAuth.Scheme, StaffAuth.ConfigureCookie);
builder.Services.AddAuthorization(StaffAuth.ConfigureAuthorization);

// Users page lookups are rate-limited per Staff member (see StaffLookupRateLimit).
builder.Services.AddRateLimiter(StaffLookupRateLimit.Configure);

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

    // Months of past Orders across both Channels so Reporting has data; Development only, after the catalog exists.
    if (app.Configuration.GetValue(OrderHistorySeeder.EnabledSetting, defaultValue: true))
    {
        await OrderHistorySeeder.EnsureSeededAsync(
            scope.ServiceProvider.GetRequiredService<CraftStoreDbContext>(),
            scope.ServiceProvider.GetRequiredService<TimeProvider>(),
            scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger(nameof(OrderHistorySeeder)));
    }
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();   // after authorization: limits are per signed-in Staff member
app.MapControllers();
app.MapRazorPages();
app.MapStaffPortal();
app.MapProductImages();

app.Run();

// Exposed for WebApplicationFactory<Program> in integration tests.
public partial class Program;
