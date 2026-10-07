# Contributing

Nobody pushes directly to `main`. Every change goes on a branch, gets a pull request (PR), and is reviewed by the Git lead before merging.

## Workflow

**1. Start from an up-to-date `main`**

```bash
git switch main
git pull
git switch -c add-login-page
```

Name the branch after the task (`fix-date-format`, `update-readme`). One branch per feature or fix.

**2. Work and commit**

```bash
git status          # check you're only committing what you meant to
git add .
git commit -m "Add login form"
```

**3. Push your branch**

```bash
git push -u origin add-login-page
```

**4. Open a pull request on GitHub**

Pushing does not create a PR. After you push, go to the repo on GitHub, open the **Pull requests** tab, and click **New pull request**. Set base to `main` and compare to your branch, write a short description of what changed and how you tested it, add the Git lead as Reviewer, and click **Create pull request**.

**5. Respond to review**

Fix issues on the same branch with `git add .`, `git commit`, and `git push`. The PR updates automatically. Don't open a new one.

**6. After it's merged**

```bash
git switch main
git pull
git branch -D add-login-page
```

> `-D` force-deletes the local branch. Only run it after GitHub shows the PR as **Merged**.

## If the PR has conflicts

```bash
git fetch
git merge origin/main
```

Edit any files with `<<<<<<<` markers to keep the correct code, then `git add .`, `git commit`, and `git push`. If it gets confusing, run `git merge --abort` and ask for help.

## Rules

- Pull `main` before creating every new branch.
- Keep PRs small and test locally before opening one.
- Never commit passwords, API keys, or `.env` files.
- Don't use `git push --force` unless the Git lead says to.


# Agent workflow for Developers working on this project

DESIGN.md - A markdown file that contains design elements to use for this project

GLOSSARY.md - Is a glossary claude keeps of project definitions (Important when using grill-with-docs etc.)

CLAUDE.md - Contains what is being built, tech stack, design etc.

.claude - contains actual skills, can read through markdown files here to understand skills better

docs/adr - contains architecture decision records (ADR) which are important design choices

Issue Tracker: Tracks work in progress on GitHub  

### IMPORTANT - MUST INSTALL GITHUB CLI FOR to-spec SKILL TO WORK
Install via: 

    winget install --id GitHub.cli

User claude workflow using skills

When working with claude, skills should be run in the following order for best results

1. grill-with-docs: This will be used to gather needed clarification and documenting vocabulary, it will also store information in a glossary (GLOSSARY.md) for future reference.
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

