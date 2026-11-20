namespace CraftStore.Web.Models;

/// <summary>Where a Reorder stands. See GLOSSARY.md (Reorder).</summary>
public enum ReorderStatus
{
    /// <summary>Requested and not yet arrived. A Product has at most one Pending Reorder.</summary>
    Pending,

    /// <summary>The goods arrived; the quantity was added to the Product's stock.</summary>
    Received,

    /// <summary>Withdrawn before arriving; stock was not touched.</summary>
    Cancelled
}

/// <summary>
/// A Manager's request to restock a Product by a quantity. There are no suppliers or purchase orders: a Reorder only
/// records that more is on the way, and adds the quantity to stock when marked Received. See GLOSSARY.md (Reorder).
/// </summary>
public class Reorder
{
    public int Id { get; set; }

    public int ProductId { get; set; }
    public Product? Product { get; set; }

    public int Quantity { get; set; }
    public ReorderStatus Status { get; set; }

    public DateTime CreatedAtUtc { get; set; }
    public required string CreatedByEmail { get; set; }

    /// <summary>When it was marked Received or Cancelled; null while Pending.</summary>
    public DateTime? ResolvedAtUtc { get; set; }
    public string? ResolvedByEmail { get; set; }
}
