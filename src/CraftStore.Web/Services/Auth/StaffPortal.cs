using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.FileProviders;

namespace CraftStore.Web.Services.Auth;

/// <summary>
/// Serves the Staff Portal SPA (<c>AdminApp</c>, outside <c>wwwroot</c> so static files can't reach it) under
/// <c>/admin</c>, behind <c>StaffOnly</c> and never cached. The <c>/admin/login</c> and <c>/admin/logout</c> Razor
/// pages have literal routes that beat this catch-all, so are ungated. Unknown paths 404: hash routing needs no
/// index fallback.
/// </summary>
public static class StaffPortal
{
    public const string FolderName = "AdminApp";
    private const string IndexFile = "index.html";

    public static IEndpointRouteBuilder MapStaffPortal(this WebApplication app)
    {
        var files = new PhysicalFileProvider(Path.Combine(app.Environment.ContentRootPath, FolderName));
        var contentTypes = new FileExtensionContentTypeProvider();

        IResult Serve(HttpContext context, string? path)
        {
            // The provider rejects rooted and ".." paths (they resolve to a non-existent file).
            var file = files.GetFileInfo(string.IsNullOrEmpty(path) ? IndexFile : path);
            if (!file.Exists || file.IsDirectory || !contentTypes.TryGetContentType(file.Name, out var contentType))
                return Results.NotFound();

            context.Response.Headers.CacheControl = "no-store";
            return Results.File(file.CreateReadStream(), contentType);
        }

        app.MapGet("/admin", (HttpContext context) => Serve(context, null))
            .RequireAuthorization(StaffAuth.StaffOnlyPolicy);
        app.MapGet("/admin/{**path}", (HttpContext context, string? path) => Serve(context, path))
            .RequireAuthorization(StaffAuth.StaffOnlyPolicy);

        return app;
    }
}
