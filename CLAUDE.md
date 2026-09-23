# CLAUDE.md

## What Is Being Built

A full-stack website for a retail craft store, with three parts:

- **Storefront** (public): customers browse and filter the product catalog (by category, price range, in-stock only), add to a cart, and check out as a guest — no accounts, no real payment processing yet (demo checkout).
- **POS + inventory** (staff-only, behind login): Staff have a Role — Cashier can run POS (in-person sales, manual tender entry, no real payment gateway), Manager can also view Inventory Reporting.
- **AI Chat Assistant** (headline feature): a small icon on the edge of the screen that opens a chat panel. It answers real questions against store data via tool-calling — "where's the paint," "what aisle is X in," "what's my order status" (by order confirmation code), and return-policy questions. Backed by a local Ollama instance for now; built to swap to a hosted API-key model later without changing the tool-calling shape.

Online and in-person sales are the same `Order` entity, distinguished by a `Channel` (Online / In-Store) — see [ADR 0002](docs/adr/0002-unified-order-entity.md).

See `CONTEXT.md` for the domain glossary (Order, Channel, Cart, Checkout, Staff, Role, Aisle, Order Confirmation Code, etc.) and `docs/adr/` for why key architectural decisions were made.

### Deliberately out of scope for now
Real payment gateway integration and detailed inventory report types (low-stock alerts, sales dashboards, etc.) are deferred — don't build these unless asked. Customer accounts/login shipped (see [issue #1](https://github.com/bennettsteg/mis321-project/issues/1)); the Staff/POS login area and Cashier role remain deferred.

## Tech Stack

- **Backend**: C# / ASP.NET Core Web API — a decoupled JSON API, not server-rendered Razor/MVC (see [ADR 0001](docs/adr/0001-decoupled-web-api-frontend.md))
- **Frontend**: JavaScript + HTML, calling the backend API. No framework mandated — keep it plain unless a real need arises
- **Styling**: CSS, driven by `DESIGN.md` (see below)
- **Database**: MySQL, via EF Core
- **AI**: Backend proxies chat requests to a local Ollama instance; tool-calling architecture so the provider can later swap to a hosted API-key model (see [ADR 0003](docs/adr/0003-ai-assistant-tool-calling.md))

## Design & Styling

`DESIGN.md` is the single source of truth for all visual styling — colors, typography, spacing, component specs, and responsive breakpoints. Use its tokens directly (e.g. `{colors.primary}`, `{typography.body}`); never hardcode a hex value, font size, or spacing value that `DESIGN.md` already defines. When a component isn't yet documented there, follow its stated Do's/Don'ts and token grammar rather than improvising a new visual pattern.

## Agent skills

### Issue tracker

Issues and specs are tracked as GitHub issues in `bennettsteg/mis321-project`, via the `gh` CLI. See `docs/agents/issue-tracker.md`.

### Domain docs

Single-context: `CONTEXT.md` and `docs/adr/` at the repo root. See `docs/agents/domain.md`.