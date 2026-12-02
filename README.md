# IMPORTANT FOR ALL PROJECT DEVELOPERS

Please read through the Contributing.md file, this contains information on how to work on this repository including
1. Git workflow
2. AI workflow

# Running the app locally

(ALL CREDENTIALS ARE FOR LOCAL TESTING PURPOSES ONLY, NO SECRETS EXPOSED, DO NOT USE CREDENTIALS FOR PROD)

The whole site is one ASP.NET Core project, `src/CraftStore.Web`. It serves the Storefront (Razor Pages), the Staff Portal (a plain-JS single-page app under `/admin`) and the JSON endpoints from a single host and a single origin. There is no separate frontend to serve and no CORS configuration. See [ADR 0005](docs/adr/0005-hybrid-razor-storefront-and-spa-staff-portal.md).

PREREQUISITES: Docker Desktop, the .NET 10 SDK, EF Core CLI

Docker Desktop can be installed online

## One-Time Setup

Only needs to be done once per machine. Secrets are stored outside the repo and persist after stopping the app.

1. Install EF Core CLI

        dotnet tool install --global dotnet-ef

2. Trust the ASP.NET Core development HTTPS certificate

        dotnet dev-certs https --trust

The site must be served over HTTPS in development. The login cookies are `Secure` (and the Staff cookie is `SameSite=Strict`), so a browser will not keep them over plain `http://`, and logging in would appear to do nothing. Accept the certificate prompt if your OS shows one.

3. Create the MySQL container

        docker run --name craftstore-mysql -e MYSQL_ROOT_PASSWORD=devpassword -e MYSQL_DATABASE=craftstore -p 3307:3306 -d mysql:8

4. Set the DB connection strings

        cd src/CraftStore.Web (Assumes you start at the root of the repo)

        dotnet user-secrets set "ConnectionStrings:CraftStoreDb" "server=localhost;port=3307;database=craftstore;user=root;password=devpassword"
        dotnet user-secrets set "ConnectionStrings:CraftStoreChatStorefrontRo" "server=localhost;port=3307;database=craftstore;user=craftstore_storefront_ro;password=storefront_ro_devpass"
        dotnet user-secrets set "ConnectionStrings:CraftStoreChatStaffPortalRo" "server=localhost;port=3307;database=craftstore;user=craftstore_staffportal_ro;password=staffportal_ro_devpass"

The app refuses to start if any of these three are missing. `CraftStoreDb` is the app's normal, full-privilege connection; the other two are what each chat endpoint's tools execute SQL under (see "Read-only accounts" further down) - the `craftstore_storefront_ro`/`craftstore_staffportal_ro` accounts and passwords they point at only exist once you've run the grant scripts in [`db/sql/`](db/sql/) against this same MySQL server. There are no other secrets to configure; login uses cookies, so there is no signing key.

5. Create the database tables

    **The MySQL container from step 3 must be created and running first**, and the connection string from step 4 must be set. Migrations are not applied automatically by `dotnet run`, so without this the app fails with `Table 'craftstore.Products' doesn't exist`. If you just created the container, wait about 20 seconds for MySQL to finish starting.

        cd src/CraftStore.Web (Assumes you start at the root of the repo)

        dotnet ef database update --context CraftStoreDbContext

    (`--context` is required now that `ChatStorefrontDbContext`/`ChatStaffPortalDbContext` also exist - they're schema-identical subclasses with no migrations of their own, see "Read-only accounts" below. Also re-run this after pulling new migrations, see General Testing step 2)

6. Create the two read-only chat accounts the connection strings from step 4 point at

    No local `mysql` client is required - run it through the MySQL container itself (adjust the container name below if yours differs from step 3's `craftstore-mysql`):

        docker exec -i craftstore-mysql mysql -u root -pdevpassword craftstore < db/sql/001-create-storefront-readonly-account.sql
        docker exec -i craftstore-mysql mysql -u root -pdevpassword craftstore < db/sql/002-create-staff-portal-readonly-account.sql

    (PowerShell doesn't support `<` redirection - use `Get-Content <file> | docker exec -i craftstore-mysql mysql -u root -pdevpassword craftstore` instead.)

    (See "Read-only accounts (AI Chat Assistant)" below for what each script grants. Safe to re-run.)

7. Optional, AI Chat feature: install Ollama

In order to test the AI Chat you currently need to have a running instance of qwen 2.5:7b with ollama (see AI feature section for more info)

    1. Download ollama online
    2. Go to cmd and run

            ollama pull qwen2.5:7b-instruct

    3. After this qwen should be installed and running everytime ollama is running/open

## General Testing

Commands to run before every new test run.

1. Start the MySQL container (if not already running)

        docker start craftstore-mysql

2. Apply existing migrations (needed after pulling new migrations, harmless otherwise)

        cd src/CraftStore.Web (Assumes you start at the root of the repo)

        dotnet ef database update --context CraftStoreDbContext

3. Run the app (one host serves everything)

        dotnet run --launch-profile https

    (Serves at https://localhost:7273. http://localhost:5215 only redirects to HTTPS)

4. Shutdown docker container when finished

        docker stop craftstore-mysql

### Where to go

| What | URL |
| --- | --- |
| Storefront (home, catalog, cart) | https://localhost:7273 |
| Customer register | https://localhost:7273/Account/Register |
| Customer login | https://localhost:7273/Account/Login |
| Staff Portal login | https://localhost:7273/admin/login |
| Staff Portal (after login) | https://localhost:7273/admin |

**Customers** create their own account at `/Account/Register`, then log in at `/Account/Login`. Customer accounts are optional: a Guest can browse and fill a Cart without one.

**Staff** have no registration flow. Two dev-only Staff accounts are created at startup, and only when the app runs in the Development environment (`DevStaffSeeder`; run `dotnet ef database update` first, then start the app). They are never part of a migration, so they cannot reach a production database:

| Role | Email | Password |
| --- | --- | --- |
| Manager | `manager@craftstore.test` | `Manager123!` |
| Cashier | `cashier@craftstore.test` | `Cashier123!` |

These credentials are public in this repo and are for local development only. Earlier migrations (`AddAuthAndChatEntities`, `SeedDevCashier`) did insert them; the `RemoveDevStaffSeed` migration deletes those rows, so run `dotnet ef database update` through to it before going to production, and create real Staff accounts directly. Visiting `/admin` while logged out redirects to `/admin/login`. The Staff Portal currently shows role-based placeholder screens (the POS and Inventory Reporting screens are not built yet), so the Cashier and Manager see different menus.

## Standard test catalog

The storefront's catalog is a standard, reproducible test catalog: 10 Categories (fixed ids, seeded via the model's `HasData`, see [`SeedData.cs`](src/CraftStore.Web/Data/SeedData.cs)) and 100 Products with explicit ids 1-100, defined in the checked-in [`standard-catalog.json`](src/CraftStore.Web/Data/Catalog/standard-catalog.json). Unlike the Categories, the 100 Products are **not** part of a migration - [`ProductCatalogSeeder`](src/CraftStore.Web/Data/ProductCatalogSeeder.cs) loads the JSON file and inserts whichever Products are missing (matched by id), the same dev-startup pattern `DevStaffSeeder` uses for the dev Staff accounts. It runs automatically at app startup, and only in the Development environment, so a fresh clone gets the full catalog on first run with no manual steps. It is safe to run repeatedly: existing Products (matched by id) are left alone, so restarts never duplicate them.

Tests load the exact same catalog by calling `ProductCatalogSeeder.EnsureSeededAsync` directly (see [`ProductCatalogSeederTests.cs`](tests/CraftStore.Tests/Catalog/ProductCatalogSeederTests.cs)), or indirectly: `CraftStoreWebApplicationFactory` boots the real host in the Development environment, so the catalog is already seeded before a test's first request (see [`ProductCatalogSeedingTests.cs`](tests/CraftStore.Tests/Catalog/ProductCatalogSeedingTests.cs)).

## Product images

Each Product has one or more Product Images, one of them the Primary Image (see `GLOSSARY.md`). Picture bytes are files, never database BLOBs - see [ADR 0006](docs/adr/0006-product-images-as-files-with-database-metadata.md). All reads and writes go through [`IProductImageStore`](src/CraftStore.Web/Services/Media/IProductImageStore.cs); the only implementation today, [`FileProductImageStore`](src/CraftStore.Web/Services/Media/FileProductImageStore.cs), writes files under the folder configured by **`ProductImages:Root`** (`appsettings.Development.json`, currently `ProductImageStorage`, resolved relative to the app's content root if it isn't already an absolute path). That folder is **gitignored** (see `.gitignore`) and lives outside `wwwroot`, so the public static-file middleware never serves it directly; instead [`ProductImageMedia.MapProductImages`](src/CraftStore.Web/Services/Media/ProductImageMedia.cs) serves it at `/media/product-images/` with a one-year `public, max-age=31536000, immutable` cache header, relying on content-hashed filenames (identical bytes always produce the same key) to bust the cache whenever a picture actually changes.

No picture binaries are committed to this repo. The standard catalog's pictures are small SVG placeholders, generated at seed time by `ProductCatalogSeeder` through `IProductImageStore` (one to four per Product, category-tinted, showing the Product's name, exactly one marked primary) - the same idempotent, Development-only seeding described above, so a fresh clone gets pictures on first run with no manual steps.

## Automated tests

Run from the root of the repo. No MySQL, Docker or Ollama is needed: the integration tests boot the real app in-process on an in-memory database with a fake chat model.

        dotnet test

### Verifying the one-Primary-Image rule on real MySQL

EF Core's InMemory provider (used by `dotnet test` above) does not evaluate generated columns or enforce unique indexes, so it cannot prove the database-level guarantee behind ADR 0006/the `ProductImage` model: at most one Primary Image per Product. [`MySqlProductImagePrimaryConstraintTests`](tests/CraftStore.Tests/Catalog/MySqlProductImagePrimaryConstraintTests.cs) proves it against a real MySQL instance instead - that a second Primary Image for the same Product is rejected, that a different Product can independently have its own primary, that any number of non-primary pictures are allowed, that deleting a Product cascade-deletes its pictures, and that the migration applies cleanly.

These tests are **skipped by default** in CI and in a normal `dotnet test` run: with no MySQL connection configured, each one writes a line to test output explaining why and returns (xUnit 2.9.3, this project's version, has no built-in conditional skip, so this shows up as a quick "Passed" rather than a "Skipped" - the test output line is how you tell the difference). To actually run them against real MySQL:

1. Start a MySQL container (the dev one from One-Time Setup works, or a disposable one so you don't touch dev data):

        docker run --name craftstore-mysql-test -e MYSQL_ROOT_PASSWORD=devpassword -e MYSQL_DATABASE=craftstore_test -p 3307:3306 -d mysql:8

2. Point the tests at it with the `CRAFTSTORE_MYSQL_TEST_CONNECTION` environment variable (not a user-secret - these tests read the environment directly, nothing is committed):

        export CRAFTSTORE_MYSQL_TEST_CONNECTION="server=localhost;port=3307;database=craftstore_test;user=root;password=devpassword"

   (PowerShell: `$env:CRAFTSTORE_MYSQL_TEST_CONNECTION = "..."`)

3. Run just these tests (or omit the filter to run the whole suite with them included):

        dotnet test --filter "FullyQualifiedName~MySqlProductImagePrimaryConstraintTests"

Each test creates and deletes its own throwaway Product/ProductImage rows, so the database is left clean either way. The tests call `Database.MigrateAsync()` themselves, so an empty database is fine - no need to run `dotnet ef database update` first.

### Verifying the AI Chat Assistant's read-only MySQL accounts on real MySQL

The AI Chat Assistant executes SQL against the database through two dedicated, read-only MySQL accounts rather than the app's normal full-privilege connection - see [`db/sql/`](db/sql/) and issue #42. `craftstore_storefront_ro` backs the Storefront chat endpoint (Guest/Customer); `craftstore_staffportal_ro` backs the Staff Portal chat endpoint (Cashier/Manager). Both are SELECT-only on `Products`, `Categories`, `Orders`, `OrderItems`, and `PolicyDocuments`; neither can read `Customers` or `Staff`, and neither can write anything. EF Core's InMemory provider has no concept of MySQL users or GRANTs, so - like the Primary-Image check above - this is a manual/integration smoke check, not part of a normal `dotnet test` run.

[`MySqlReadOnlyChatAccountsTests`](tests/CraftStore.Tests/Chat/MySqlReadOnlyChatAccountsTests.cs) proves it against a real MySQL instance: it applies both scripts in `db/sql/` itself (they're idempotent), then confirms each account can SELECT from exactly its five allowed tables, that both accounts are refused on `Customers` and `Staff`, and that both reject a write statement outright.

These tests are **skipped by default**, the same way and for the same reason as `MySqlProductImagePrimaryConstraintTests` above. To run them against real MySQL:

1. Start a MySQL container (the dev one from One-Time Setup works, or the disposable test one from the section above):

        docker run --name craftstore-mysql-test -e MYSQL_ROOT_PASSWORD=devpassword -e MYSQL_DATABASE=craftstore_test -p 3307:3306 -d mysql:8

2. Point the tests at it with `CRAFTSTORE_MYSQL_TEST_CONNECTION`, using a root/admin connection string (the test needs enough privilege to migrate the schema and run `CREATE USER`/`GRANT`; it does not need to be the same database the app uses day to day):

        export CRAFTSTORE_MYSQL_TEST_CONNECTION="server=localhost;port=3307;database=craftstore_test;user=root;password=devpassword"

   (PowerShell: `$env:CRAFTSTORE_MYSQL_TEST_CONNECTION = "..."`)

3. Run just these tests (or omit the filter to run the whole suite with them included):

        dotnet test --filter "FullyQualifiedName~MySqlReadOnlyChatAccountsTests"

The two read-only accounts are created directly in whichever MySQL server the connection string points at (`CREATE USER IF NOT EXISTS`, so re-running is harmless) and are not torn down afterward - they're meant to persist and be reused, same as the app's own tables.

# Database

Using a MySQL Database 

Schema migration for the DB are done via EF Cli 

Create C# classes under /models which creates a blueprint for the MySQL database schema (Tables, Columns)

To update database schema you will run:

        dotnet ef migrations add <name_of_change> 
        
(stages changes, similar to git commit, creates new files in /data/migrations)

then

        dotnet ef database update 
        
(applies changes, similar to git push)

CraftStoreDbContext.cs is used for migrations as well 

Any files which are added to /models need to be mentioned in CraftStoreDbContext.cs in order for them to be added during migrations add

## Read-only accounts (AI Chat Assistant)

[`db/sql/`](db/sql/) holds a second, separate kind of versioned change: not schema (that's EF migrations, above), but **grants** - `CREATE USER`/`GRANT` scripts for the two read-only MySQL accounts the AI Chat Assistant uses to run its own SQL (see issue #42, and the "Verifying the AI Chat Assistant's read-only MySQL accounts" section above). Each script is one-time setup against a real MySQL server (run it with a MySQL client, e.g. via the container itself: `docker exec -i craftstore-mysql mysql -u root -pdevpassword craftstore < db/sql/001-create-storefront-readonly-account.sql`), but written so re-running is harmless (`CREATE USER IF NOT EXISTS`, and re-granting an already-held privilege is a no-op) - unlike EF migrations, there's no "apply pending ones in order" step; just run the one(s) you need. Widening either account's access later (e.g. adding a table for a new tool) means adding a new, reviewable script here rather than editing an existing one or granting access by hand.

# AI Feature

Currently has an AI chatbot feature 

For local testing purposes runs 

    Location: http://localhost:11434
    Model: qwen2.5:7b-instruct
    Found at: /src/CraftStore.Web/appsettings.json

User never directly interacts with AI only ever the backend

**AI context (system prompt, behavior rules, few-shot examples):** all defined in `BuildSystemPrompt` and the
`ToolCallingGuidance`/`FormattingGuidance` constants in
[`ChatOrchestrationService.cs`](src/CraftStore.Web/Services/Chat/ChatOrchestrationService.cs) - this is the one
place to edit what the model is told (what it can help with, how to format a reply, when it must call a tool
vs. reply in plain text, the few-shot examples it's shown). It is rebuilt fresh per request, varying only by the
caller's identity tier (Guest/Customer/Cashier/Manager).

There are two chat endpoints (issue #43), each reachable only by its own cookie scheme, so tool exposure is
decided entirely by which endpoint authenticated the request - never by anything the client sends:

- `POST /api/chat` (`ChatController`) - the Storefront endpoint. Reachable by Guest and signed-in Customer only;
  it never checks the Staff cookie at all, so a Staff member hitting it resolves as Guest (or Customer, if they
  separately also hold a Customer cookie). Offers Products, Orders (Customer-scoped for a Customer / Guest
  confirmation-code lookup for a Guest), and Policy - never Inventory.
- `POST /api/admin/chat` (`AdminChatController`) - the Staff Portal endpoint, under the same `StaffOnly` policy
  and antiforgery rules as every other `/api/admin/*` endpoint, so only a Staff cookie (Cashier or Manager role)
  can reach it. Offers Products, Orders, Policy, and Inventory - Inventory is Manager-only within that set, the
  others are available to both Cashier and Manager.

Each endpoint's tool calls execute under their own read-only MySQL account (see "Read-only accounts" above):
`ChatController` via `IStorefrontChatOrchestrationService`/`ChatStorefrontDbContext` (`craftstore_storefront_ro`),
`AdminChatController` via `IStaffPortalChatOrchestrationService`/`ChatStaffPortalDbContext`
(`craftstore_staffportal_ro`). `ChatToolSets.ForStorefront`/`ForStaffPortal` is the single place that decides
which `IChatTool` instances each endpoint's orchestration instance is built with.

Flow goes -

1. User types question
2. Prompt is sent to whichever endpoint the page's chat widget talks to
3. The controller resolves the caller's identity tier purely from their verified cookie - `ChatController` from
   the Customer cookie alone (Guest/Customer); `AdminChatController` from the already-authenticated Staff
   principal the `StaffOnly` policy guarantees (Cashier/Manager)
4. The endpoint's own `ChatOrchestrationService` instance builds the prompt the AI will get (limitations, its
   endpoint's available tools, user message/question)
5. OllamaChatModelClient sends first call to the model which should respond with plain text answer or one or more tool calls
6. If a tool was called, tool permissions are checked again (tier against the tool's `AllowedTiers`)
    If authorized, the matching `IChatTool` implementation (e.g. PolicyTool, ProductsTool, InventoryTool, OrdersCustomerTool, OrdersGuestLookupTool) executes a model-authored SQL query against that endpoint's own read-only DbContext and returns a JSON
    Goes back to step 5 sending a call to ollama again, can do this up to 3 times before it throws an error to prevent infinite tool calling loops
7. The controller sends the final response back to user/browser

# Map of project directory

```
/
├── src/CraftStore.Web
│   ├── AdminApp           (Staff Portal single-page app: plain JS, no build step; served only to Staff under /admin)
│   ├── Contracts          (Shape of service and API requests and responses)
│   │   └── Chat           (AI chat API requests and responses)
│   ├── Controllers        (JSON endpoints: /api/chat (Storefront), and /api/admin/* under Admin, incl. /api/admin/chat (Staff Portal))
│   ├── Data               (Provides database context and seed data)
│   │   └── Migrations     (Record of database schema changes)
│   ├── Models             (Defines the actual database tables)
│   ├── Pages              (Storefront Razor Pages)
│   │   ├── Account        (Customer register, login, logout)
│   │   └── Admin          (Staff login and logout)
│   ├── Properties         (Launch settings for the ASP.NET server)
│   ├── Services           (Business/website logic)
│   │   ├── Auth           (Cookie schemes, logins, hashing, etc.)
│   │   ├── Carts          (Guest and Customer Cart)
│   │   ├── Chat           (Handles prompt building, AI tools, etc.)
│   │   └── Media          (Product Image storage: IProductImageStore, FileProductImageStore, /media/product-images/)
│   └── wwwroot            (Public static files: CSS and the chat widget script)
└── tests                  (Integration tests boot the app in-process; unit tests for the services)
```

# How Authentication is handled

Authentication decides what a user may see and access. There are three kinds of user:
- Guest: not logged in
- Customer: has a customer account
- Staff: has a role of Cashier or Manager

There is no JWT. The site uses four cookies:

| Cookie | Purpose | Flags and lifetime | Code |
| --- | --- | --- | --- |
| `CraftStore.Customer` | Customer login | HttpOnly, Secure, `SameSite=Lax`, 14 days sliding | [`CustomerAuth.cs`](src/CraftStore.Web/Services/Auth/CustomerAuth.cs), set by the [Login](src/CraftStore.Web/Pages/Account/Login.cshtml.cs) and [Register](src/CraftStore.Web/Pages/Account/Register.cshtml.cs) pages |
| `CraftStore.Staff` | Staff login (Cashier or Manager) | HttpOnly, Secure, `SameSite=Strict`, 60 minutes sliding, 10 hours absolute | [`StaffAuth.cs`](src/CraftStore.Web/Services/Auth/StaffAuth.cs), set by the [Staff login page](src/CraftStore.Web/Pages/Admin/Login.cshtml.cs) |
| `CraftStore.Cart` | Guest cart token. Not a login. Removed when the Guest logs in and the cart is merged | HttpOnly, Secure, `SameSite=Lax`, 30 days | [`CartCookie.cs`](src/CraftStore.Web/Services/Carts/CartCookie.cs#L49) |
| Antiforgery cookie | CSRF protection for the Staff Portal | HttpOnly, Secure | [`Program.cs`](src/CraftStore.Web/Program.cs#L46) |

Both login schemes share [`CookieRedirects.cs`](src/CraftStore.Web/Services/Auth/CookieRedirects.cs): a page request without a valid cookie is redirected to the login page, while an unauthenticated `/api/*` request gets a 401/403.

### How the identifying cookie is made

The Staff version is described here. The Customer version is the same without the 10-hour limit and the policies.

1. **Startup:** [`Program.cs`](src/CraftStore.Web/Program.cs#L40) registers the cookie scheme using [`StaffAuth.ConfigureCookie`](src/CraftStore.Web/Services/Auth/StaffAuth.cs#L37), which sets its name, flags and lifetime.
2. **Login:** the [Staff login page](src/CraftStore.Web/Pages/Admin/Login.cshtml.cs#L24) checks the password. [`StaffAuth.SignInAsync`](src/CraftStore.Web/Services/Auth/StaffAuth.cs#L67) then puts the staff id, email and role into claims and records the 10-hour expiry.
3. **Encryption:** ASP.NET encrypts and signs the claims with a server-side key and sends them in `Set-Cookie`. The key never leaves the server, and the browser cannot read or change the value.
4. **Every request:** [`UseAuthentication`](src/CraftStore.Web/Program.cs#L69) decrypts the cookie and checks its expiry, including the 10-hour limit in [`EnforceAbsoluteLifetimeAsync`](src/CraftStore.Web/Services/Auth/StaffAuth.cs#L91). A cookie that fails any check makes the request anonymous.
5. **Authorization:** [`UseAuthorization`](src/CraftStore.Web/Program.cs#L70) checks the role claim against the `StaffOnly` (Cashier or Manager) or `ManagerOnly` policy from [`StaffAuth.ConfigureAuthorization`](src/CraftStore.Web/Services/Auth/StaffAuth.cs#L54). A Customer cookie can never satisfy them.

The role is stored inside the cookie, so a role change or deleted account takes effect only when the cookie expires or the user logs in again.

### How the antiforgery cookie is made

This protects unsafe calls (`POST`, `PUT`, `PATCH`, `DELETE`) under `/api/admin/*`. It does not identify the user. It proves the request came from the portal's own page and not from another site. It is a pair: a cookie the browser keeps, and a request token the page sends in the `X-CSRF-TOKEN` header.

1. **Startup:** [`Program.cs`](src/CraftStore.Web/Program.cs#L46) configures the header name and the HttpOnly, Secure cookie.
2. **Issue:** after the SPA loads, [`api.js`](src/CraftStore.Web/AdminApp/js/api.js#L62) calls `GET /api/admin/me`. [`AdminMeController`](src/CraftStore.Web/Controllers/Admin/AdminMeController.cs#L15) calls `GetAndStoreTokens`, which sets the cookie and returns the request token in the JSON. The page keeps the token in memory ([`cachedToken`](src/CraftStore.Web/AdminApp/js/api.js#L11)), tied to the signed-in Staff user.
3. **Send:** for unsafe methods ([`isUnsafe`](src/CraftStore.Web/AdminApp/js/api.js#L13)), `buildRequest` adds the header, and the browser adds the cookie by itself.
4. **Validate:** [`[AutoValidateAntiforgeryToken]`](src/CraftStore.Web/Controllers/Admin/AdminApiController.cs#L16) on the base class of every Staff API controller makes ASP.NET check that the two values match and belong to the current Staff user. If not, the response is 400 and the action never runs.

Razor Page forms (cart, login, logout) use the same cookie with a hidden form field instead of the header, and Razor Pages validates it automatically.

See visualized version here:
https://claude.ai/artifact/4156To2c4FNPCcKNHKRX8C

