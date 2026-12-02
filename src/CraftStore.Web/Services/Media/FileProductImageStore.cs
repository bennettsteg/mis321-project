using System.Security.Cryptography;

namespace CraftStore.Web.Services.Media;

/// <summary>
/// File-based <see cref="IProductImageStore"/> (ADR 0006) under a configured, gitignored root outside <c>wwwroot</c>
/// (README). Keys are SHA-256 of the bytes plus extension, so identical bytes share a file and changes get a new
/// name, which <see cref="ProductImageMedia"/>'s immutable caching relies on.
/// </summary>
public class FileProductImageStore(string root) : IProductImageStore
{
    public async Task<string> SaveAsync(Stream content, string fileExtension, CancellationToken cancellationToken = default)
    {
        using var buffer = new MemoryStream();
        await content.CopyToAsync(buffer, cancellationToken);
        var bytes = buffer.ToArray();

        var hash = Convert.ToHexStringLower(SHA256.HashData(bytes));
        var key = hash + fileExtension;
        var path = Path.Combine(root, key);

        if (!File.Exists(path))
        {
            Directory.CreateDirectory(root);
            await File.WriteAllBytesAsync(path, bytes, cancellationToken);
        }

        return key;
    }

    public Task<Stream> OpenAsync(string storageKey, CancellationToken cancellationToken = default) =>
        Task.FromResult<Stream>(File.OpenRead(Path.Combine(root, storageKey)));

    public string GetUrl(string storageKey) => $"{ProductImageMedia.RoutePrefix}/{storageKey}";
}
