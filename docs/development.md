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

## Installer and VS Code release

The root `install.bat` launches the PowerShell installer. It expects a published runtime under `dist\prose-win-x64`, the icon in `assets\prose.ico`, and (optionally) the versioned VS Code package in `dist`. Build the complete release artifacts from the repository root with:

```powershell
.\installer\build-release.ps1
```

This publishes the actual project, packages the `vscode-prose` extension, and creates the Windows release ZIP. The release build needs .NET 8, Node.js/npm, and the `vsce` command. It does not install Prose or alter PATH or registry settings. See [Windows installation](installation.md) and the [VS Code extension guide](vscode-extension.md) for user-facing instructions.

## Interpreter structure

The implementation currently lives in `src/prose/Program.cs`:

1. `Lexer` turns source into tokens, handles indentation, strings, and comments.
2. `Parser` builds statement and expression nodes.
3. `Interpreter` evaluates the nodes against nested `Environment` scopes.
4. `Builtins.Install` registers standard functions in the global environment.
5. `Program` handles command-line dispatch, script execution, and the REPL.

`backups/` contains archived C# source and is excluded from compilation in the project file to avoid duplicate type definitions.

## Validation

Run the root test runner to build the interpreter, syntax-check the checked-in Prose scripts, and execute the smoke test:

```powershell
.\test_runner.bat
```

The smoke tests live in `tests\smoke.prose`. For a focused manual check, use:

```powershell
dotnet .\src\prose\bin\Release\net8.0-windows\prose.dll check .\src\prose\stand-alone\first_run.prose
dotnet .\src\prose\bin\Release\net8.0-windows\prose.dll run .\src\prose\stand-alone\first_run.prose
```

For interpreter changes, build the Release project and exercise both normal execution and error cases. Avoid running automation examples against valuable files; use a temporary workspace.

## Adding a built-in

Register new functions in `Builtins.Install` using the existing arity and argument validators (`Arity`, `AtLeast`, `Str`, `Lst`, `Mp`, and `Num`). Return a Prose `Value`, validate optional arguments explicitly, and allow file/process errors to reach the CLI's error reporting rather than silently pretending the operation succeeded. Update [built-ins](built-ins.md) and add a safe usage example when behavior changes.

