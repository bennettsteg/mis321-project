# Merge notes: add-storefront into main

`add-storefront` (8e3bee3) was merged with `origin/main` (e2c054f). The only thing `main` had gained since the
common ancestor (4ae695a) was the Returns page (PR #23). Everything else below is what `add-storefront`
changed relative to that ancestor, i.e. what a merge of `add-storefront` into `main` removes or replaces.

Rule applied: keep the add-storefront changes; restore a removed `main` feature unless add-storefront
replaced it with a newer one.

## Removed and restored

| Removed from main | Why it matters | Resolution |
|---|---|---|
| `global-nav` header's **Returns** link (added by PR #23) | The `global-nav` header itself was replaced by the `top-bar` (ticket #18), so the link had no home. | **Restored** as a link in the top-right account cluster of the `top-bar` (before Cart), in `_Layout.cshtml`. |
| `ReturnsPageTests` assertions on `global-nav` and `/Catalog` | Both targets no longer exist. | **Updated** to assert `top-bar` and to check the Returns link on `/` and `/SearchResults`. |

## Removed and intentionally not restored (replaced by a newer add-storefront feature)

| Removed from main | Replaced by |
|---|---|
| `global-nav` header (Shop, Cart, Log in/Register) | Two-row `top-bar` with search box, category dropdown, category strip, Cart and Account menu. |
| `Pages/Catalog` (+ `CatalogModel`) and its category/price/in-stock filter form | `Pages/SearchResults`: search text, filter sidebar, sort and server-side pagination (tickets #16, #17). |
| `StorefrontCatalogTests` | `SearchResultsPageTests`, `ProductCatalogServiceTests`. |
| `IProductCatalogService.GetProductsAsync(ProductFilter)` | Search method returning `ProductSearchResult` with paging and sort. |
| Home page "Shop the catalog" button and plain category tiles | Landing Page: shop by category with cover pictures, Featured Products, chat invite (ticket #20). |
| Cart empty-state link to `/Catalog` | Points at the search results page. |
| `HasData` seed of 4 categories and 10 products in `SeedData` | `ProductCatalogSeeder` + `Data/Catalog/standard-catalog.json`, with Product Images (tickets #14, #15). |
| `CategoryDto(Id, Name)` and `ProductDto` without a picture | Both gained image URLs (`CoverImageUrl`, `PrimaryImageUrl`). |
| `Cart` add handler without quantity | Same handler with an optional `quantity` (default 1) for the Product Detail Page. Existing callers are unaffected. |

## Merge conflicts and how they were resolved

- `Program.cs`: both sides added a `using`; both kept (`Services.Media` and `Services.Policies`).
- `_Layout.cshtml`: kept add-storefront's `top-bar` layout and added the Returns link to it. The Returns page loads
  `returns.css` through its own `Head` section, so no extra stylesheet link is needed in the layout.
