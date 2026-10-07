# IMPORTANT FOR ALL PROJECT DEVELOPERS

Please read through the Contributing.md file, this contains information on how to work on this repository including
1. Git workflow
2. AI workflow

# Testing Codebase

(ALL CREDENTIALS ARE FOR LOCAL TESTING PURPOSES ONLY, NO SECRETS EXPOSED, DO NOT USE CREDENTIALS FOR PROD)

PREREQUISITES: Docker Desktop, .NET, EF Core CLI

Docker Desktop can be installed online

## One-Time Setup

Only needs to be done once per machine. Secrets are stored outside the repo and persist after stopping the API.

1. Install EF Core CLI

        dotnet tool install --global dotnet-ef

2. Create the MySQL container

        docker run --name craftstore-mysql -e MYSQL_ROOT_PASSWORD=devpassword -e MYSQL_DATABASE=craftstore -p 3307:3306 -d mysql:8

3. Set DB connection and JWT signing secret

        cd backend/src/CraftStore.Web (Assumes you start at the root of the repo)

        dotnet user-secrets set "ConnectionStrings:CraftStoreDb" "server=localhost;port=3307;database=craftstore;user=root;password=devpassword" && dotnet user-secrets set "Jwt:Secret" "$(openssl rand -base64 48)"

    (Re-running this generates a new JWT secret, which logs everyone out. Don't repeat it unless needed)

4. Create the database tables

    **The MySQL container from step 2 must be created and running first**, and the connection string from step 3 must be set. Migrations are not applied automatically by `dotnet run`, so without this the API fails with `Table 'craftstore.Products' doesn't exist`. If you just created the container, wait about 20 seconds for MySQL to finish starting.

        cd backend/src/CraftStore.Web (Assumes you start at the root of the repo)

        dotnet ef database update

    (Also re-run this after pulling new migrations, see General Testing step 2)

5. Optional, AI Chat feature: install Ollama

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

3. Run API

        dotnet run

    (Serves at http://localhost:5215)

4. Serve frontend (separate terminal)

    (REMEMBER TO RUN THIS AT ROOT OF REPO)

        npx live-server frontend --port=5500 --host=localhost

    (Application will be viewable at http://localhost:5500)

5. Shutdown docker container when finished

        docker stop craftstore-mysql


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
    Found at: /backend/src/appsettings.Development.json

User never directly interacts with AI only ever the backend

Flow goes - 

1. User types question 
2. Prompt is sent to backend  
3. ChatController resolves the user's identity tier from their login token (Guest, Customer, or Manager). Cashiers are treated as Customer for chat
4. ChatOrchestrationService builds the prompt the AI will get (limitations, available tools, user message/question)
5. OllamaChatModelClient sends first call to the model which should respond with plain text answer or one or more tool calls
6. If a tool was called, tool permissions are checked again via ChatOrchestrationService
    If user is authorized to use requested tool calls ChatToolService which queries CraftStoreDbContext (Data) and returns a JSON 
    Goes back to step 5 sending a call to ollama again, can do this up to 3 times before it throws an error to prevent infinite tool calling loops
7. ChatController sends final response back to user/browser 

# Map of project backend directory

```
/backend
├── src
│   ├── Contracts          (Shape of API requests and responses)
│   │   ├── Auth           (Login, register, auth API responses)
│   │   └── Chat           (AI chat API responses)
│   ├── Controllers        (API endpoints: receive and send back data)
│   ├── Data               (Provides database context)
│   │   └── Migrations     (Record of database schema changes)
│   ├── Models             (Defines the actual database tables)
│   ├── Properties         (Launch settings for the ASP.NET server)
│   └── Services           (Business/website logic)
│       ├── Auth           (Handles logins, hashing, etc.)
│       └── Chat           (Handles prompt building, AI tools, etc.)
└── tests                  (Test service connections without a running instance)
```

# How Authentication is handled

The website uses authentication to decide what a user may see and access.

There are three kinds of user:
- Guest: not logged in
- Customer: has a customer account
- Staff: has a role of Cashier or Manager

Customers register, log in and log out through the Razor pages `/Account/Register`, `/Account/Login` and `/Account/Logout`. A successful login sets the `CraftStore.Customer` cookie (HttpOnly, Secure, `SameSite=Lax`, 14 days sliding). Unauthenticated requests to `/api/*` get a 401/403 instead of a redirect.

Staff still log in with `POST /api/auth/staff/login`, which returns a JWT containing the user's ID, email, tier and role. The backend signs it with `Jwt:Secret`, so it can't be forged. The client sends this token with each request. (This is temporary: staff move to a cookie scheme in a later step.)
