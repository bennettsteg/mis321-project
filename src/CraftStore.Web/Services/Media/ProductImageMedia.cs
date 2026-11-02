using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.FileProviders;

namespace CraftStore.Web.Services.Media;

/// <summary>
/// Serves Product Image files from the configured <c>ProductImages:Root</c> folder (outside <c>wwwroot</c>, so the
/// public static-file middleware never reaches it) under <c>/media/product-images/</c>. Modeled on
/// <see cref="Auth.StaffPortal"/>'s <c>MapStaffPortal</c>, with the opposite caching intent: these files are public
/// (no auth) and cached hard for a year as <c>immutable</c>, relying on <see cref="FileProductImageStore"/>'s
/// content-hashed filenames (see ADR 0006) to bust the cache whenever a picture actually changes.
/// </summary>
public static class ProductImageMedia
{
    public const string RoutePrefix = "/media/product-images";
    private const string ConfigKey = "ProductImages:Root";

    /// <summary>Resolves the configured root to an absolute path, relative to the content root if it isn't already rooted.</summary>
    public static string ResolveRoot(IConfiguration configuration, IHostEnvironment environment)
    {
        var configured = configuration[ConfigKey]
            ?? throw new InvalidOperationException($"Missing {ConfigKey} configuration.");

        return Path.IsPathRooted(configured) ? configured : Path.Combine(environment.ContentRootPath, configured);
    }

    public static IEndpointRouteBuilder MapProductImages(this WebApplication app)
    {
        var root = ResolveRoot(app.Configuration, app.Environment);

        // PhysicalFileProvider requires the folder to exist at construction time; FileProductImageStore otherwise
        // only creates it lazily on first save, which may not have happened yet (e.g. a fresh clone, or a Production
        // host that never seeds pictures).
        Directory.CreateDirectory(root);

        var files = new PhysicalFileProvider(root);
        var contentTypes = new FileExtensionContentTypeProvider();

        app.MapGet(RoutePrefix + "/{**path}", (HttpContext context, string? path) =>
        {
            // The provider rejects rooted and ".." paths (they resolve to a non-existent file).
            var file = files.GetFileInfo(path ?? string.Empty);
            if (!file.Exists || file.IsDirectory || !contentTypes.TryGetContentType(file.Name, out var contentType))
                return Results.NotFound();

            context.Response.Headers.CacheControl = "public, max-age=31536000, immutable";
            return Results.File(file.CreateReadStream(), contentType);
        });

        return app;
    }
}
