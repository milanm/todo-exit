---
name: verify
description: "Check a change to todo-exit by building it, running the tests and the app, and trying to break what changed. Use before shipping any change to what the tool or the web app does, but not for docs or tests alone."
user-invocable: true
---

Run everything from the repo root.

1. Build and test: `dotnet build TodoExit.slnx -nologo --no-incremental -warnaserror`, then `dotnet test TodoExit.slnx --no-build` with no test skipped.
2. Packages: `dotnet list TodoExit.slnx package --vulnerable --include-transitive` reports nothing.
3. Run what you changed and try to break it.
   - Web app: `dotnet run --project src/TodoExit.Web --launch-profile https`, open `https://localhost:7298` in a headless browser and choose **Try with sample data** (4 lists, 26 tasks). If the browser refuses the development certificate, use `--launch-profile http` and `http://localhost:5290`. Do not use the Microsoft sign-in button. Then the odd cases: the same action twice, a reload halfway, both "Include completed tasks" checkboxes (the Todoist CSV one and the transfer one) switched back and forth, a narrow window.
   - Command line: start every command with `env -u TODOEXIT_TOKEN -u TODOIST_TOKEN dotnet run --project src/TodoExit.Cli --` and always pass `--from-archive`. With `src/TodoExit.Web/wwwroot/sample/sample-archive.json` as the file, run `inventory --from-archive <file>`, `export --from-archive <file> --out <a temp folder outside the repo>` and `transfer --from-archive <file>`, which only prints the plan. Then a missing file, an empty archive and a very large one.
4. Say what you ran and what it showed. If it didn't build or start, give the error.

Never enter credentials or use a real Microsoft or Todoist token, and never pass a token option, `--yes` or `--resume`: with a token, `transfer --yes` writes to a real Todoist account. A real sign-in, the Microsoft Graph read and a Todoist transfer are not run against the real services here. The tests cover them with fakes only: say so. Stop the dev server when you finish.
