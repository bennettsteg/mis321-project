using System.Text;
using CraftStore.Web.Services.Media;

namespace CraftStore.Tests;

/// <summary>
/// Exercises <see cref="FileProductImageStore"/> directly against a temporary folder - the small, non-HTTP seam the
/// ticket calls for (save returns a content-hashed key, same bytes give the same key, open/URL round-trip).
/// </summary>
public class FileProductImageStoreTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "craftstore-image-store-tests-" + Guid.NewGuid().ToString("N"));
    private readonly FileProductImageStore _store;

    public FileProductImageStoreTests() => _store = new FileProductImageStore(_root);

    public void Dispose()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    private static Stream StreamOf(string content) => new MemoryStream(Encoding.UTF8.GetBytes(content));

    [Fact]
    public async Task SaveAsync_ReturnsAKeyEndingInTheGivenExtension()
    {
        var key = await _store.SaveAsync(StreamOf("<svg>one</svg>"), ".svg");

        Assert.EndsWith(".svg", key);
    }

    [Fact]
    public async Task SaveAsync_IdenticalBytes_ReturnTheSameKey()
    {
        var first = await _store.SaveAsync(StreamOf("<svg>same</svg>"), ".svg");
        var second = await _store.SaveAsync(StreamOf("<svg>same</svg>"), ".svg");

        Assert.Equal(first, second);
    }

    [Fact]
    public async Task SaveAsync_DifferentBytes_ReturnDifferentKeys()
    {
        var first = await _store.SaveAsync(StreamOf("<svg>a</svg>"), ".svg");
        var second = await _store.SaveAsync(StreamOf("<svg>b</svg>"), ".svg");

        Assert.NotEqual(first, second);
    }

    [Fact]
    public async Task OpenAsync_RoundTripsTheExactBytesThatWereSaved()
    {
        var key = await _store.SaveAsync(StreamOf("<svg>round-trip</svg>"), ".svg");

        using var stream = await _store.OpenAsync(key);
        using var reader = new StreamReader(stream);
        var content = await reader.ReadToEndAsync();

        Assert.Equal("<svg>round-trip</svg>", content);
    }

    [Fact]
    public async Task GetUrl_ReturnsAUrlUnderTheMediaProductImagesPrefix()
    {
        var key = await _store.SaveAsync(StreamOf("<svg>url</svg>"), ".svg");

        Assert.Equal($"/media/product-images/{key}", _store.GetUrl(key));
    }

    [Fact]
    public async Task SaveAsync_WritesIntoTheConfiguredRootFolder()
    {
        var key = await _store.SaveAsync(StreamOf("<svg>on-disk</svg>"), ".svg");

        Assert.True(File.Exists(Path.Combine(_root, key)));
    }
}
