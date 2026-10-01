# IMPORTANT FOR PROJECT DEVELOPERS

DESIGN.md - A markdown file that contains design elements to use for this project

CONTEXT.md - Is a glossary claude keeps of project definitions (Important when using grill-with-docs etc.)

CLAUDE.md - Contains what is being built, tech stack, design etc.

.claude - contains actual skills, can read through markdown files here to understand skills better

docs/adr - contains architecture decision records (ADR) which are important design choices

Issue Tracker: Tracks work in progress on GitHub  

### IMPORTANT - MUST INSTALL GITHUB CLI FOR to-spec SKILL TO WORK
Install via: 

    winget install --id GitHub.cli

User claude workflow using skills

When working with claude, skills should be run in the following order for best results

1. grill-with-docs: This will be used to gather needed clarification and documenting vocabulary, it will also store information in a glossary CONTEXT.md for future reference.
    sub-skills: grilling, domain-modeling
2. to-spec: currently configured to create GitHub issues for the context of the conversation you just had with AI. This makes it so conversation decisions are not lost across sessions. Rather you have a trackable trace of what you and the AI decided on and can get these done. 
3. implement: This will be used to implement the changes that have just been agreed upon with you and claude via grill-with-docs. This creates test cases first, runs them and then once it finds a working version implements that. Will also automatically run code-review after it is done with implementation. 
    sub-skills: tdd, code-review

These should be used in the order they are listed so

grill-with-docs -> figure out what you want to build

to-spec -> create a github issue to track what was discussed

implement -> have the AI agent actually implement the changes discussed pulled from issues or current session

When to use these skills:
These skills are meant for bigger changes such as adding a new page, feature or data not making small changes like changing a page layout, widgets or text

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

/backend
    /src
        /Contracts                  (Determines shape of API data requests and responses that will be sent)
            /Auth                       (Login, register, auth API responses)
            /Chat                       (AI chat API responses)
        /Controllers                (Actual API endpoint, where data gets received and sent back)
        /Data                       (Provides database context)
            /Migrations                 (Record of database schema changes)
        /Models                     (Defines the actual database tables)
        /Properties                 (Defines launch settings for ASP.NET server)
        /Services                   (Where the business/website logic happens)
            /Auth                       (Handles logins, hashing etc.)
            /Chat                       (Handles prompt building, AI tools etc.)
    /tests                      (Allows for testing of service connections without a running instance)

# How Authentication is handled

Website uses authentican to decide what a user may see and access

The way it does this is when a user logs, it is checked what permission level the user has (admin/customer)

After this initial sign in the frontend session is given a token which clarifies its role and that token is signed by the backend in order to avoid forgeries 

This token can then be used for that session to authenticate rather than having to check user credentials everytime
