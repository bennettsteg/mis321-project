namespace CraftStore.Web.Models;

/// <summary>Where an Order originated. See GLOSSARY.md (Channel) and docs/adr/0002-unified-order-entity.md.</summary>
public enum OrderChannel
{
    /// <summary>Placed through storefront Checkout.</summary>
    Online,

    /// <summary>Recorded by Staff at the Point of Sale (not built yet).</summary>
    InStore
}
