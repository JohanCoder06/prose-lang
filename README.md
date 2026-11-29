# Prose

Prose is a small, beginner-friendly scripting language with readable, indentation-based syntax. It includes variables, functions, lists and maps, control flow, string interpolation, and built-ins for common automation tasks such as editing files, working with directories, reading environment variables, and starting processes.

> **Project status:** early-stage interpreter (version 0.1.0). The language and built-in APIs may change.

## Quick start

This checkout currently targets **Windows and .NET 8**.

1. Install the .NET 8 SDK.
2. From the repository root, build Prose:

   ```powershell
   dotnet build .\src\prose\Prose.csproj -c Release
   ```

3. Check and run the included tour:

   ```powershell
   dotnet .\src\prose\bin\Release\net8.0-windows\prose.dll check .\src\prose\stand-alone\first_run.prose
   dotnet .\src\prose\bin\Release\net8.0-windows\prose.dll run .\src\prose\stand-alone\first_run.prose
   ```

The tour accepts script arguments and demonstrates the language and automation APIs. It creates a uniquely named temporary directory and removes it when the run completes successfully.

To start the interactive prompt, request it explicitly:

```powershell
dotnet .\src\prose\bin\Release\net8.0-windows\prose.dll repl
```

Running `prose` with no arguments prints usage help. See [CLI guide](docs/cli.md) for all commands.

## Build a standalone executable

The interactive build script is in `src\prose`:

```powershell
Set-Location .\src\prose
.\build.bat
```

Choose **1** to publish a self-contained, single-file Windows x64 executable, or **2** to build the framework-dependent Release version. The standalone executable is written to `src\prose\stand-alone\prose.exe`.

## A taste of Prose

```prose
let name = "world"
say "Hello, {name}!"

function square(number):
    return number * number

for each value in 1 to 5:
    say "{value} squared is {square(value)}"
```

Blocks are introduced with `:` and indented. `to` ranges include both endpoints.

## Documentation

- [Documentation index](docs/README.md)
- [Language reference](docs/language-reference.md)
- [Built-in functions](docs/built-ins.md)
- [Command-line guide](docs/cli.md)
- [Tutorial: your first script](docs/tutorials/first-script.md)
- [Tutorial: file and task automation](docs/tutorials/automation.md)
- [Troubleshooting](docs/troubleshooting.md)
- [Development and builds](docs/development.md)

## Project layout

```text
README.md
.gitignore
docs/
  tutorials/
src/
  prose/
    Program.cs
    Prose.csproj
    build.bat
    stand-alone/
      first_run.prose
      test.prose
```

## Safety and platform notes

Prose scripts run with the permissions of the user who starts them. File and directory built-ins can modify or delete data, and `run_process` can launch programs. Review scripts before running them, especially calls to `delete_file`, `delete_directory`, `change_directory`, `set_env`, or `run_process`.

The current project targets `net8.0-windows`; the included subprocess example uses `cmd.exe`. Prose does not currently provide a package manager or module/import system.

## Contributing

Read [development and builds](docs/development.md) before changing the interpreter. Keep examples and documentation aligned with the actual syntax and built-ins. The repository currently has no separate automated test project; at minimum, build the project and run `prose check` on changed examples.
