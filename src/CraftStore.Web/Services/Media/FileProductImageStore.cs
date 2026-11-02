using System.Security.Cryptography;

namespace CraftStore.Web.Services.Media;

/// <summary>
/// First implementation of <see cref="IProductImageStore"/> (see ADR 0006): writes picture bytes as files under a
/// configured root folder, outside <c>wwwroot</c> and gitignored (see README). Keys are the SHA-256 hash of the
/// bytes plus the given extension, so identical bytes always resolve to the same file and a changed picture always
/// gets a new name - the cache-busting <see cref="ProductImageMedia"/> relies on for its one-year immutable header.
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
