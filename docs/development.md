# Development and builds

## Requirements

- Windows
- .NET 8 SDK

The project is `src/prose/Prose.csproj` and targets `net8.0-windows`. No external NuGet packages are required by the current interpreter.

## Build

From the repository root:

```powershell
dotnet build .\src\prose\Prose.csproj -c Release
```

To build the self-contained Windows x64 single-file executable, run the menu script from its project directory:

```powershell
Set-Location .\src\prose
.\build.bat
```

Choose option **1** for standalone publishing or **2** for a normal Release build. The standalone publish writes into `src\prose\stand-alone`; the `.gitignore` excludes generated binaries there but keeps `.prose` scripts.

## Interpreter structure

The implementation currently lives in `src/prose/Program.cs`:

1. `Lexer` turns source into tokens, handles indentation, strings, and comments.
2. `Parser` builds statement and expression nodes.
3. `Interpreter` evaluates the nodes against nested `Environment` scopes.
4. `Builtins.Install` registers standard functions in the global environment.
5. `Program` handles command-line dispatch, script execution, and the REPL.

`backups/` contains archived C# source and is excluded from compilation in the project file to avoid duplicate type definitions.

## Validation

There is no separate automated test project in this checkout. For a documentation or example change, check the script and run it when it is safe to do so:

```powershell
dotnet .\src\prose\bin\Release\net8.0-windows\prose.dll check .\src\prose\stand-alone\first_run.prose
dotnet .\src\prose\bin\Release\net8.0-windows\prose.dll run .\src\prose\stand-alone\first_run.prose
```

For interpreter changes, build the Release project and exercise both normal execution and error cases. Avoid running automation examples against valuable files; use a temporary workspace.

## Adding a built-in

Register new functions in `Builtins.Install` using the existing arity and argument validators (`Arity`, `AtLeast`, `Str`, `Lst`, `Mp`, and `Num`). Return a Prose `Value`, validate optional arguments explicitly, and allow file/process errors to reach the CLI's error reporting rather than silently pretending the operation succeeded. Update [built-ins](built-ins.md) and add a safe usage example when behavior changes.

