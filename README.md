# IMPORTANT FOR ALL PROJECT DEVELOPERS

Please read through the Contributing.md file, this contains information on how to work on this repository including
1. Git workflow
2. AI workflow

# Running the app locally

(ALL CREDENTIALS ARE FOR LOCAL TESTING PURPOSES ONLY, NO SECRETS EXPOSED, DO NOT USE CREDENTIALS FOR PROD)

The whole site is one ASP.NET Core project, `backend/src/CraftStore.Web`. It serves the Storefront (Razor Pages), the Staff Portal (a plain-JS single-page app under `/admin`) and the JSON endpoints from a single host and a single origin. There is no separate frontend to serve and no CORS configuration. See [ADR 0005](docs/adr/0005-hybrid-razor-storefront-and-spa-staff-portal.md).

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

4. Set the DB connection string (the only required secret)

        cd backend/src/CraftStore.Web (Assumes you start at the root of the repo)

        dotnet user-secrets set "ConnectionStrings:CraftStoreDb" "server=localhost;port=3307;database=craftstore;user=root;password=devpassword"

    The app refuses to start if `ConnectionStrings:CraftStoreDb` is missing. There are no other secrets to configure; login uses cookies, so there is no signing key.

5. Create the database tables

    **The MySQL container from step 3 must be created and running first**, and the connection string from step 4 must be set. Migrations are not applied automatically by `dotnet run`, so without this the app fails with `Table 'craftstore.Products' doesn't exist`. If you just created the container, wait about 20 seconds for MySQL to finish starting.

        cd backend/src/CraftStore.Web (Assumes you start at the root of the repo)

        dotnet ef database update

    (Also re-run this after pulling new migrations, see General Testing step 2)

6. Optional, AI Chat feature: install Ollama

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

        cd backend/src/CraftStore.Web (Assumes you start at the root of the repo)

        dotnet ef database update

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

## Automated tests

Run from the `backend` directory. No MySQL, Docker or Ollama is needed: the integration tests boot the real app in-process on an in-memory database with a fake chat model.

        cd backend

        dotnet test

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

# AI Feature

Currently has an AI chatbot feature 

For local testing purposes runs 

    Location: http://localhost:11434
    Model: qwen2.5:7b-instruct
    Found at: /backend/src/CraftStore.Web/appsettings.json

User never directly interacts with AI only ever the backend

Flow goes - 

1. User types question 
2. Prompt is sent to backend  
3. ChatController resolves the user's identity tier from their login cookie (Guest, Customer, or Manager). Cashiers are treated as Customer for chat
4. ChatOrchestrationService builds the prompt the AI will get (limitations, available tools, user message/question)
5. OllamaChatModelClient sends first call to the model which should respond with plain text answer or one or more tool calls
6. If a tool was called, tool permissions are checked again via ChatOrchestrationService
    If user is authorized to use requested tool calls ChatToolService which queries CraftStoreDbContext (Data) and returns a JSON 
    Goes back to step 5 sending a call to ollama again, can do this up to 3 times before it throws an error to prevent infinite tool calling loops
7. ChatController sends final response back to user/browser 

# Map of project backend directory

```
/backend
├── src/CraftStore.Web
│   ├── AdminApp           (Staff Portal single-page app: plain JS, no build step; served only to Staff under /admin)
│   ├── Contracts          (Shape of service and API requests and responses)
│   │   └── Chat           (AI chat API requests and responses)
│   ├── Controllers        (JSON endpoints: /api/chat, and /api/admin/* under Admin)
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
│   │   └── Chat           (Handles prompt building, AI tools, etc.)
│   └── wwwroot            (Public static files: CSS and the chat widget script)
└── tests                  (Integration tests boot the app in-process; unit tests for the services)
```

# How Authentication is handled

The website uses authentication to decide what a user may see and access.

There are three kinds of user:
- Guest: not logged in
- Customer: has a customer account
- Staff: has a role of Cashier or Manager

Customers register, log in and log out through the Razor pages `/Account/Register`, `/Account/Login` and `/Account/Logout`. A successful login sets the `CraftStore.Customer` cookie (HttpOnly, Secure, `SameSite=Lax`, 14 days sliding).

Staff log in at `/admin/login`, which sets the separate `CraftStore.Staff` cookie (HttpOnly, Secure, `SameSite=Strict`, 60 minutes sliding, 10 hours absolute). The `/admin` Staff Portal and the `/api/admin/*` endpoints each enforce their own policy on the server (`StaffOnly` for Cashier or Manager, `ManagerOnly` for Manager), and a Customer cookie can never satisfy them.

Unauthenticated requests to `/api/*` get a 401/403 instead of a redirect. There is no JWT.
