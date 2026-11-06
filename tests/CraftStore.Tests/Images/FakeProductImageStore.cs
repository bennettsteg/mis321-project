using CraftStore.Web.Services.Media;

namespace CraftStore.Tests;

/// <summary>In-memory IProductImageStore stand-in for unit tests that don't need real file I/O (ticket #14).</summary>
public class FakeProductImageStore : IProductImageStore
{
    private readonly Dictionary<string, byte[]> _filesByKey = [];
    private int _nextKey;

    public Task<string> SaveAsync(Stream content, string fileExtension, CancellationToken cancellationToken = default)
    {
        using var buffer = new MemoryStream();
        content.CopyTo(buffer);
        var key = $"fake-{++_nextKey}{fileExtension}";
        _filesByKey[key] = buffer.ToArray();
        return Task.FromResult(key);
    }

    public Task<Stream> OpenAsync(string storageKey, CancellationToken cancellationToken = default) =>
        Task.FromResult<Stream>(new MemoryStream(_filesByKey[storageKey]));

    public string GetUrl(string storageKey) => $"/media/product-images/{storageKey}";
}
