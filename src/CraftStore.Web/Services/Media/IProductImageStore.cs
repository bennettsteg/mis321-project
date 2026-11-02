namespace CraftStore.Web.Services.Media;

/// <summary>
/// The only code that knows where Product Image bytes live (see ADR 0006). A <see cref="Models.ProductImage"/> row
/// stores a key returned from <see cref="SaveAsync"/>, never a URL - <see cref="GetUrl"/> turns a key into the URL a
/// page can render, and <see cref="OpenAsync"/> reads the bytes back. A future cloud-backed implementation (S3, Azure
/// Blob behind a CDN) only needs to satisfy this interface; no caller changes.
/// </summary>
public interface IProductImageStore
{
    /// <summary>
    /// Saves the bytes under a content-hashed key and returns that key. Identical bytes always return the same key
    /// (so a changed picture gets a new key for cache-busting, and saving the same picture twice never duplicates a
    /// file). <paramref name="fileExtension"/> is kept as part of the key (e.g. ".svg") so <see cref="GetUrl"/> and
    /// static-file serving can infer a content type.
    /// </summary>
    Task<string> SaveAsync(Stream content, string fileExtension, CancellationToken cancellationToken = default);

    /// <summary>Opens the bytes behind a previously saved key for reading.</summary>
    Task<Stream> OpenAsync(string storageKey, CancellationToken cancellationToken = default);

    /// <summary>The public URL a page can use to render the picture behind this key.</summary>
    string GetUrl(string storageKey);
}
