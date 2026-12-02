# CLAUDE.md

## What Is Being Built

A full-stack website for a retail craft store, with three parts:

- **Storefront** (public): customers browse and filter the product catalog (by category, price range, in-stock only), add to a cart, and check out as a guest — no accounts, no real payment processing yet (demo checkout).
- **POS + inventory** (staff-only, behind login): Staff have a Role — Cashier can run POS (in-person sales, manual tender entry, no real payment gateway) and look up Customers and Orders; Manager can also view Reporting and maintain Products.
- **AI Chat Assistant** (headline feature): a small icon on the edge of the screen that opens a chat panel. It answers real questions against store data via tool-calling — "where's the paint," "what aisle is X in," "what's my order status" (by order confirmation code), and return-policy questions. Backed by a local Ollama instance for now; built to swap to a hosted API-key model later without changing the tool-calling shape.

Online and in-person sales are the same `Order` entity, distinguished by a `Channel` (Online / In-Store) — see [ADR 0002](docs/adr/0002-unified-order-entity.md).

See `GLOSSARY.md` for the domain glossary (Order, Channel, Cart, Checkout, Staff, Role, Aisle, Order Confirmation Code, etc.) and `docs/adr/` for why key architectural decisions were made.

### Deliberately out of scope for now
Real payment gateway integration and low-stock alert notifications are deferred — don't build these unless asked. Customer accounts/login shipped (see [issue #1](https://github.com/bennettsteg/mis321-project/issues/1)). The Staff Portal now has Reporting (sales and inventory charts with date-range, Channel and Category filters, plus an Inventory report export as Excel, PDF or CSV; Manager only), Products (edit details and Reorder, Manager only) and Users (Customer and Order Lookup) — see [issue #24](https://github.com/bennettsteg/mis321-project/issues/24); the POS screen itself remains deferred.

## Tech Stack

- **Backend**: C# / ASP.NET Core, one host (`CraftStore.Web`) serving both areas — see [ADR 0005](docs/adr/0005-hybrid-razor-storefront-and-spa-staff-portal.md)
- **Storefront (customer-facing)**: server-rendered Razor Pages, calling services directly; JS only for the chat widget
- **Staff Portal (staff-only)**: plain-JS single-page app in `AdminApp/` (no build step, no framework), served under `/admin` only to authenticated Staff; JSON endpoints under `/api/admin/*`, each enforcing its own policy
- **Auth**: cookie authentication with separate Customer and Staff schemes (no JWT)
- **Styling**: CSS, driven by `DESIGN.md` (see below)
- **Database**: MySQL, via EF Core
- **AI**: Backend proxies chat requests to a local Ollama instance; tool-calling architecture so the provider can later swap to a hosted API-key model (see [ADR 0003](docs/adr/0003-ai-assistant-tool-calling.md))

## Design & Styling

`DESIGN.md` is the single source of truth for all visual styling — colors, typography, spacing, component specs, and responsive breakpoints. Use its tokens directly (e.g. `{colors.primary}`, `{typography.body}`); never hardcode a hex value, font size, or spacing value that `DESIGN.md` already defines. When a component isn't yet documented there, follow its stated Do's/Don'ts and token grammar rather than improvising a new visual pattern.

## Agent skills

### Issue tracker

Issues and specs are tracked as GitHub issues in `bennettsteg/mis321-project`, via the `gh` CLI. See `docs/agents/issue-tracker.md`.

### Domain docs

Single-context: `GLOSSARY.md` and `docs/adr/` at the repo root. See `docs/agents/domain.md`.