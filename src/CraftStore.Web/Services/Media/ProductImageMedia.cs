using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.FileProviders;

namespace CraftStore.Web.Services.Media;

/// <summary>
/// Serves Product Images from <c>ProductImages:Root</c> (outside <c>wwwroot</c>) at <c>/media/product-images/</c>.
/// Like <see cref="Auth.StaffPortal"/>'s <c>MapStaffPortal</c> but public and cached <c>immutable</c> for a year,
/// relying on content-hashed names (<see cref="FileProductImageStore"/>, ADR 0006) for cache-busting.
/// </summary>
public static class ProductImageMedia
{
    public const string RoutePrefix = "/media/product-images";
    private const string ConfigKey = "ProductImages:Root";

    /// <summary>The configured root as an absolute path (relative paths are from the content root).</summary>
    public static string ResolveRoot(IConfiguration configuration, IHostEnvironment environment)
    {
        var configured = configuration[ConfigKey]
            ?? throw new InvalidOperationException($"Missing {ConfigKey} configuration.");

        return Path.IsPathRooted(configured) ? configured : Path.Combine(environment.ContentRootPath, configured);
    }

    public static IEndpointRouteBuilder MapProductImages(this WebApplication app)
    {
        var root = ResolveRoot(app.Configuration, app.Environment);

        // PhysicalFileProvider needs the folder to exist, but the store only creates it on first save, which may not
        // have happened (fresh clone, non-seeding Production host).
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
