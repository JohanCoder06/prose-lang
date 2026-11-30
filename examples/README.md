# Prose examples

These scripts use syntax and built-ins supported by the Prose interpreter in this repository. From the repository root, run them with an installed `prose` command:

```powershell
prose check .\examples\hello_world.prose
prose run .\examples\hello_world.prose
prose run .\examples\hello_world.prose Ada
```

If Prose is not on `PATH`, use the executable produced by `dotnet build`:

```powershell
dotnet .\src\prose\bin\Release\net8.0-windows\prose.dll check .\examples\collections.prose
dotnet .\src\prose\bin\Release\net8.0-windows\prose.dll run .\examples\collections.prose
```

## Scripts

- [`hello_world.prose`](hello_world.prose) — output, functions, the current time, and script arguments.
- [`collections.prose`](collections.prose) — lists, maps, loops, functions, `filter`, `map`, `reduce`, and `match`.
- [`file_automation.prose`](file_automation.prose) — reads and writes files, copies a report, and cleans up its unique temporary workspace.
- [`process_demo.prose`](process_demo.prose) — starts a Windows child process and checks its exit code.
- [`first_run.prose`](first_run.prose) — a broader tour of the language and built-ins.

`file_automation.prose` deletes only the unique temporary directory it creates. `process_demo.prose` uses `cmd.exe` and is specific to the current Windows target. Review scripts before running them, especially examples that write files or launch processes.
