# Hybrid architecture: server-rendered Razor Pages storefront and a plain-JS SPA Staff Portal in one ASP.NET Core host

Supersedes the earlier decoupled-API decision (a static JS frontend calling a separate JSON API), which was an initial choice we are reverting. The site is now one ASP.NET Core app (`CraftStore.Web`). The customer-facing Storefront is server-rendered Razor Pages, so catalog pages work without JS and Razor pages call services directly. The Staff Portal is a single-page app written in plain JS with no build step, served from a non-public `AdminApp/` folder under `/admin` only to authenticated Staff. JSON endpoints remain only where a client needs them: `/api/chat` and `/api/admin/*`.

## Decisions

- **One host, one origin.** No CORS, one deployable. A Core/Data project split was rejected for now: services query the `DbContext` directly, so a split would only add churn. Revisit if a second host appears.
- **Cookie authentication replaces the JWT.** Two schemes, Customer and Staff, each with its own cookie, so a Customer cookie can never authenticate Staff endpoints. Staff cookie: `SameSite=Strict`, 60 min sliding, 10 h absolute. Customer cookie: `SameSite=Lax`, 14 days sliding. All HttpOnly and Secure. Policies `StaffOnly` (Cashier or Manager) and `ManagerOnly` are enforced on the server. The chat endpoint authenticates both schemes to resolve its identity tier server-side, never from client input.
- **Staff Portal gating.** `AdminApp/` sits outside `wwwroot` and is served through a dedicated file provider behind `StaffOnly`, with `no-store` caching. Staff sign in via a Razor page at `/admin/login`, outside the gate. This gate hides the UI but is not the security boundary: every `/api/admin/*` endpoint enforces its own policy, and API paths return 401/403 rather than redirecting to the login page. Manager-only screens are not gated per file; their data is protected by `ManagerOnly` on the API.
- **CSRF.** Razor forms use built-in antiforgery. Unsafe `/api/admin/*` calls require an antiforgery token header, issued by `GET /api/admin/me`. `/api/chat` is exempt: it changes no server state and guests hold no auth cookie.
- **Cart is stored in the database.** Guests are keyed by an HttpOnly cart-token cookie (30-day expiry, cleaned lazily); Customers by account. On login the Guest cart merges into the Customer cart, quantities added and capped at stock. Only product and quantity are stored; prices and stock are read fresh. Session-only and `localStorage` carts were rejected: they lose carts on restart or fight server rendering, and server-side persistence is the standard for server-rendered stores.
- **Storefront interactivity.** Filters are a GET form and add-to-cart/checkout are POST forms. JS is used only for the chat widget, whose transcript persists in `sessionStorage` across page loads.
- **Staff Portal SPA shape.** Plain JS, hash routing, one stored copy of data per screen, render functions that only write to the DOM, a single `refresh()`, and fetch code isolated in `api.js`, so individual screens can later move to a framework one at a time.
- **Tests.** `WebApplicationFactory` integration tests: a guard test with an explicit expected-policy map for every `/api/admin/*` endpoint (a plain `[Authorize]` or an unlisted endpoint fails), scheme-isolation tests using real logins against the production schemes, a `/admin` gate test, and a storefront smoke test.

## Consequences

- The JWT, `JwtBearer`, CORS configuration, and the JSON `AuthController`/`ProductsController` are removed. `ProductDto`, `ProductFilter`, and `IProductCatalogService` stay, now called by Razor pages.
- Shared layout is a single `_Layout.cshtml` instead of duplicated HTML.
- Cart adds `Cart` and `CartItem` entities and a migration.
