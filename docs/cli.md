# Command-line guide

The executable is named `prose`. If it is not on `PATH`, run the built executable by its full path or invoke the application DLL with `dotnet`.

## Commands

| Command | Purpose |
| --- | --- |
| `prose` | Print usage help. It does not start the REPL. |
| `prose --help` or `prose help` | Print usage help. |
| `prose --version` or `prose version` | Print the application version. |
| `prose <script.prose> [args...]` | Run a script and pass remaining arguments to it. |
| `prose run <script.prose> [args...]` | Run a script explicitly. |
| `prose check <script.prose>` | Lex and parse the script without executing it. |
| `prose repl` | Start the interactive prompt. |

Examples from the repository root:

```powershell
dotnet .\src\prose\bin\Release\net8.0-windows\prose.dll --help
dotnet .\src\prose\bin\Release\net8.0-windows\prose.dll check .\src\prose\stand-alone\first_run.prose
dotnet .\src\prose\bin\Release\net8.0-windows\prose.dll run .\src\prose\stand-alone\first_run.prose hello
```

Remaining command-line values are available inside a script as strings in `args`. `script_path` contains the absolute path to the running script.

```prose
say "Script: {script_path}"
say "Arguments: {args}"
if length(args) > 0:
    say "First argument: {args[0]}"
```

The process working directory is not automatically changed to the script's directory. Relative file paths are resolved against the process working directory; use `script_path`, `path_parent`, and `path_join` when a script needs paths relative to itself.

## Exit codes

- Help, version, and successful script execution return `0`.
- A Prose or runtime error returns `1`.
- An invalid CLI option or missing `run`/`check` path returns `2`.
- `exit(code)` in a script returns the specified code to the operating system.
- `run_process` does not throw just because the child exits unsuccessfully; check its `exit_code` field.

## REPL

Start it explicitly with `prose repl`. Enter an expression to see its value. To enter a block, type its header ending in `:`, enter indented lines, then submit a blank line to run the block. Type `exit` at the primary prompt or call `exit(code)` to leave.

The REPL keeps variables and functions between submissions for the lifetime of that REPL process.

## Syntax-checking limitation

`check` verifies lexical and grammatical syntax. It does not execute the program, validate runtime types, confirm files exist, or check whether external programs are installed.

