namespace CraftStore.Web.Models;

/// <summary>
/// One picture of a Product (see GLOSSARY.md "Product Image"). Picture bytes live behind
/// <see cref="Services.Media.IProductImageStore"/>; this row only carries the storage key and display metadata.
/// Cascade-deleted with its Product. At most one row per Product may have <see cref="IsPrimary"/> set - enforced at
/// the database layer by a virtual generated column with a unique index (see ADR 0006 and
/// <see cref="Data.CraftStoreDbContext"/>), not by anything in this class. The column is VIRTUAL rather than STORED
/// because MySQL rejects a STORED generated column that reads a cascade-deleted FK's own column (ticket #15).
/// </summary>
public class ProductImage
{
    public int Id { get; set; }

    public int ProductId { get; set; }
    public Product? Product { get; set; }

    /// <summary>Names the file in the image store, e.g. a content hash plus extension. Never a URL - see ADR 0006.</summary>
    public required string StorageKey { get; set; }

    /// <summary>Whether this is the Product's Primary Image (see GLOSSARY.md). Every Product is expected to have exactly one.</summary>
    public bool IsPrimary { get; set; }

    /// <summary>Gallery position among a Product's non-primary pictures; see <see cref="Services.ProductImageGallery"/> for the full ordering rule.</summary>
    public int SortOrder { get; set; }

    public required string AltText { get; set; }

    public int Width { get; set; }
    public int Height { get; set; }
}
