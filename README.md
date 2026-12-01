# Prose
<p align="center">
  <img src="assets/prose-icon.png" alt="Prose Logo" width="280">
</p>

Prose is a small, beginner-friendly scripting language with readable, indentation-based syntax. It includes variables, functions, lists and maps, control flow, string interpolation, and built-ins for common automation tasks such as editing files, working with directories, reading environment variables, and starting processes.

> **Project status:** early-stage interpreter (version 0.1.0). The language and built-in APIs may change.

## Quick start

### Install on Windows

Download and extract the latest Windows release, then run `install.bat`. The installer:

- Installs the self-contained Prose runtime under `%ProgramFiles%\Prose-lang` by default (administrator approval is requested only for this machine-wide install).
- Adds Prose to `PATH`, registers `.prose` files and the Prose icon, and offers the VS Code extension if the `code` command is available.
- Preserves unrelated files and existing file associations; use `uninstall.bat` to reverse Prose-owned integration and remove Prose-owned files.

Open a **new terminal** after installation:

```powershell
prose --help
prose .\examples\first_run.prose
```

See the [Windows installation guide](docs/installation.md) for user-scope installs, upgrades, uninstalling, troubleshooting, and VS Code setup.

### Build and run from source

This checkout targets **Windows and .NET 8**. To build:

For Ease-Of-Use a Batch script has been provided at ".\src\prose\build.bat" for Easy Building.
Or you can use the following Methods:

```powershell
dotnet build .\src\prose\Prose.csproj -c Release
```

Check and run the included feature tour:

```powershell
dotnet .\src\prose\bin\Release\net8.0-windows\prose.dll check .\src\prose\stand-alone\first_run.prose
dotnet .\src\prose\bin\Release\net8.0-windows\prose.dll run .\src\prose\stand-alone\first_run.prose
```

The tour accepts script arguments and demonstrates language and automation APIs. It creates a uniquely named temporary directory and removes it when the run completes successfully. To start the interactive prompt, use `prose repl` or the built executable's `repl` command.

Running `prose` with no arguments prints usage help. See the [CLI guide](docs/cli.md) for all commands.

## Build a standalone executable

The interactive build script is in `src\prose`:

```powershell
Set-Location .\src\prose
.\build.bat
```

Choose **1** to publish a self-contained, single-file Windows x64 executable, or **2** to build the framework-dependent Release version. The standalone executable is written to `src\prose\stand-alone\prose.exe`.

To build the installer ZIP and VS Code VSIX, use the release script (requires .NET 8, Node.js/npm, and `vsce`):

```powershell
.\installer\build-release.ps1
```

It creates `dist\Prose-<version>-windows-x64.zip` and `dist\Prose-<version>.vsix`.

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
- [Windows installation and VS Code](docs/installation.md)
- [VS Code extension guide](docs/vscode-extension.md)
- [Runnable Prose examples](examples/README.md)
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
examples/
installer/
assets/
vscode-prose/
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

Prose scripts run with the permissions of the user who starts them. File and directory built-ins can modify or delete data, and process built-ins can launch or terminate programs. Review scripts before running them, especially calls to `delete_file`, `delete_directory`, `change_directory`, `set_env`, `run_process`, `start_process`, or `terminate_process`.

The current project targets `net8.0-windows`; the included subprocess example uses `cmd.exe`. Prose supports importing local `.prose` modules, but does not currently provide a package manager.

## Contributing

Read [development and builds](docs/development.md) before changing the interpreter. Keep examples and documentation aligned with the actual syntax and built-ins. The repository currently has no separate automated test project; at minimum, build the project and run `prose check` on changed examples.
