namespace CraftStore.Web.Services.Carts;

/// <summary>What happened when a quantity was added or set, so callers can tell the shopper.</summary>
public enum CartChange
{
    /// <summary>Applied exactly as asked.</summary>
    Applied,

    /// <summary>The requested quantity exceeded stock and was limited to what is available.</summary>
    CappedAtStock,

    /// <summary>The Product has no stock; nothing was added (or the existing line was removed).</summary>
    OutOfStock,

    /// <summary>The line was removed (quantity set to zero or below).</summary>
    Removed,

    /// <summary>The Product does not exist.</summary>
    ProductNotFound
}
