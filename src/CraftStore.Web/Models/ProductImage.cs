namespace CraftStore.Web.Models;

/// <summary>
/// A Product's picture (GLOSSARY.md "Product Image"). Bytes live behind
/// <see cref="Services.Media.IProductImageStore"/>; this row holds the storage key and display metadata.
/// Cascade-deleted with its Product. At most one <see cref="IsPrimary"/> per Product, enforced by a virtual
/// generated column with a unique index (ADR 0006, <see cref="Data.CraftStoreDbContext"/>). VIRTUAL because MySQL
/// rejects STORED on a cascade-deleted FK column (ticket #15).
/// </summary>
public class ProductImage
{
    public int Id { get; set; }

    public int ProductId { get; set; }
    public Product? Product { get; set; }

    /// <summary>
    /// Names the file in the image store (e.g. content hash plus extension). Never a URL - ADR 0006.
    /// </summary>
    public required string StorageKey { get; set; }

    /// <summary>Whether this is the Primary Image (GLOSSARY.md). Every Product should have exactly one.</summary>
    public bool IsPrimary { get; set; }

    /// <summary>
    /// Gallery position among non-primary pictures; full ordering in <see cref="Services.ProductImageGallery"/>.
    /// </summary>
    public int SortOrder { get; set; }

    public required string AltText { get; set; }

    public int Width { get; set; }
    public int Height { get; set; }
}
