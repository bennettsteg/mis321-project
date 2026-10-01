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
