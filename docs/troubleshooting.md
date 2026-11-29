# Troubleshooting

## The command starts the REPL or prints help

The REPL is opt-in. Run `prose repl` to start it. Running `prose` with no arguments prints usage help.

## `dotnet` cannot find the project or DLL

Run commands from the repository root and use the project path:

```powershell
dotnet build .\src\prose\Prose.csproj -c Release
```

The framework-dependent DLL is written to `src\prose\bin\Release\net8.0-windows\prose.dll`. The `build.bat` menu is in `src\prose`; run it from that directory.

## .NET runtime is missing

The current target is `net8.0-windows`. Building from source requires the .NET 8 SDK. Running the framework-dependent build requires a compatible .NET 8 runtime. The standalone build option publishes a self-contained Windows x64 executable.

## A script reports an indentation or block error

Blocks require a colon and an indented body:

```prose
if ready:
    say "go"
```

Use consistent indentation within each block. A block body cannot be placed on the same line as its header.

## A script reports an unexpected token or unclosed delimiter

Check that parentheses, list brackets, and map braces match. Strings use double quotes. The `check` command reports lexical and parser errors without running the script:

```powershell
prose check .\path\to\script.prose
```

## A relative path points to the wrong place

Relative file paths use the process working directory, which is not automatically changed to the script's folder. Print `current_directory()` to inspect it. Use `script_path`, `path_parent`, and `path_join` to build script-relative paths.

## File or process operations fail

File-system errors are surfaced as runtime errors. Check that the path exists, the parent directory is writable, and the script has permission to perform the operation. For `run_process`, verify that the executable exists and that the optional working directory exists. Inspect the returned `stdout`, `stderr`, and `exit_code`.

## A script stops with a Prose error

`error(message)` deliberately stops execution. `exit(code)` stops normally and returns its integer code to the operating system. An uncaught Prose or runtime error returns status `1`.

