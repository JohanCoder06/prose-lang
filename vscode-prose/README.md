# Prose Language Support for VS Code

Language support for the Prose scripting language in this repository. It registers `.prose` files, highlights the implemented syntax, provides snippets and built-in suggestions, documents keywords and built-ins on hover, and can call the Prose CLI for syntax diagnostics and script execution.

## Install

### From a packaged VSIX

Install the included/released `Prose-0.1.0.vsix` from a terminal:

```powershell
code --install-extension .\dist\Prose-0.1.0.vsix
```

Or in VS Code, open **Extensions** → **...** → **Install from VSIX...** and select the package.

### From this source folder

```powershell
Set-Location .\vscode-prose
npm install
npm run package -- --out ..\dist\Prose-0.1.0.vsix
code --install-extension ..\dist\Prose-0.1.0.vsix
```

Restart or reload VS Code after installing or updating the extension.

## Features

- `.prose` language registration, `#` line comments, bracket matching, indentation, and string-pair handling.
- TextMate scopes for Prose keywords, values, strings/interpolation, numbers, operators, function names, comments, and built-ins.
- Snippets for variables, output, branches, functions, loops, matches, and file/process operations.
- Completion for implemented language keywords and built-in functions; hover text gives short usage details.
- **Prose: Check Current File** runs `prose.exe check` on the in-memory document and displays parser errors in the Problems panel.
- **Prose: Run Current File** saves and executes the current script, showing its output in the Prose output channel.

Diagnostics require the Prose CLI. The extension writes a temporary `.prose` file for checking unsaved editor contents and removes it after the check.

## CLI configuration

The extension defaults to `prose.exe`, which works when the installer has added Prose to `PATH`. If Prose is installed elsewhere, configure:

```json
{
  "prose.executablePath": "C:\\Program Files\\Prose-lang\\runtime\\prose.exe"
}
```

The setting accepts an executable path with spaces. The extension invokes the CLI directly without shell command concatenation.

Settings:

| Setting | Default | Description |
| --- | --- | --- |
| `prose.executablePath` | `prose.exe` | Prose CLI path or command. |
| `prose.enableDiagnostics` | `true` | Enable syntax diagnostics. |
| `prose.checkOnSave` | `true` | Recheck after a file is saved. |

If Prose was just installed and the CLI cannot be found, restart VS Code so it receives the updated `PATH`, or set `prose.executablePath`.

## Development

Open this directory in VS Code and press **F5** to launch an Extension Development Host. The extension is plain JavaScript and has no runtime npm dependencies.

Package the extension with:

```powershell
npm install
npm run package -- --out ..\dist\Prose-0.1.0.vsix
```

The TextMate grammar and completion/hover tables intentionally follow the interpreter in `src/prose/Program.cs`. Update them alongside language changes; do not add keywords or built-ins that the CLI does not implement.

