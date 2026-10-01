# IMPORTANT FOR ALL PROJECT DEVELOPERS

Please read through the Contributing.md file, this contains information on how to work on this repository including
1. Git workflow
2. AI workflow

# Testing Codebase

(ALL CREDENTIALS ARE FOR LOCAL TESTING PURPOSES ONLY, NO SECRETS EXPOSED, DO NOT USE CREDENTIALS FOR PROD)

PREREQUISITES: Docker Desktop, .NET, EF Core CLI

Docker Desktop can be installed online

Install EF Core CLI via command below: 

    dotnet tool install --global dotnet-ef

1. Using docker desktop start up a MySQL container to use as a test database

    If container has already been created, use this instead:

        docker run craftstore-mysql

    Run following command when setting up for the first time:
        
        docker run --name craftstore-mysql -e MYSQL_ROOT_PASSWORD=devpassword -e MYSQL_DATABASE=craftstore -p 3306:3306 -d mysql:8
        
2. Set DB connection (Only needs to be done once per machine)

       cd backend/src/CraftStore.Api (Assumes you start at the root of the repo)

        dotnet user-secrets set "ConnectionStrings:CraftStoreDb" "server=localhost;port=3306;database=craftstore;user=root;password=devpassword"

3. Apply existing migrations

        cd backend/src/CraftStore.Api (Can skip if still in same directory as step 2)

        dotnet ef database update

4. Run API

        cd backend/src/CraftStore.Api (Can skip if still in same directory as step 2)

        dotnet run 

    (Serves at http://localhost:5215)

5. Serve frontend (seperate terminal)

    (REMEMBER TO RUN THIS AT ROOT OF REPO)
    
        npx live-server frontend --port=5500 --host=localhost 

    (Application will be viewable at http://localhost:5000)

6. Shutdown docker container

        docker stop craftstore-mysql

Optional AI Chat feature: 
In order to test the AI Chat you currently need to have a running instance of qwen 2.5:7b with ollama (see AI feature section for more info)

In order to set this up
1. Download ollama online
2. Go to cmd and run
   
        ollama pull qwen2.5:7b-instruct
   
5. After this qwen should be installed and running everytime ollama is running/open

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
3. ChatController resolves the role of the user via AuthHeader (guest,customer,admin)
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

Website uses authentican to decide what a user may see and access

The way it does this is when a user logs, it is checked what permission level the user has (admin/customer)

After this initial sign in the frontend session is given a token which clarifies its role and that token is signed by the backend in order to avoid forgeries 

This token can then be used for that session to authenticate rather than having to check user credentials everytime
