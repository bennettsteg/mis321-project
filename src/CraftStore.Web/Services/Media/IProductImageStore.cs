namespace CraftStore.Web.Services.Media;

/// <summary>
/// The only code that knows where Product Image bytes live (ADR 0006). <see cref="Models.ProductImage"/> stores a
/// key from <see cref="SaveAsync"/>, never a URL; <see cref="GetUrl"/> turns it into one and <see cref="OpenAsync"/>
/// reads the bytes. A cloud store (S3, Azure Blob) would only implement this interface.
/// </summary>
public interface IProductImageStore
{
    /// <summary>
    /// Saves under a content-hashed key and returns it: identical bytes give the same key (no duplicates), changed
    /// ones a new key (cache-busting). <paramref name="fileExtension"/> (e.g. ".svg") stays in the key so
    /// <see cref="GetUrl"/> and static serving can infer content type.
    /// </summary>
    Task<string> SaveAsync(Stream content, string fileExtension, CancellationToken cancellationToken = default);

    /// <summary>Opens the bytes behind a previously saved key for reading.</summary>
    Task<Stream> OpenAsync(string storageKey, CancellationToken cancellationToken = default);

    /// <summary>The public URL a page can use to render the picture behind this key.</summary>
    string GetUrl(string storageKey);
}
