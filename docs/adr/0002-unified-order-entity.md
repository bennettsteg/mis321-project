# Single Order entity with a Channel field, not separate Order/POS-Transaction tables

The site has two paths to a sale: online storefront Checkout and in-person POS. We could have modeled these as separate entities. Instead, both produce one `Order` carrying a `Channel` (Online / In-Store). Inventory Reporting and stock-decrement logic need to reflect all sales regardless of origin; a single entity avoids duplicating that logic and the risk of the two paths drifting out of sync.
