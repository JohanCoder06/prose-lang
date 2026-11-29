# VS Code extension

The `vscode-prose` extension adds `.prose` language detection, TextMate syntax highlighting, indentation and bracket behavior, snippets, built-in completions and hover help, CLI syntax diagnostics, and commands for checking and running the current file.

## Install the packaged extension

During installation, the Prose installer offers to install the extension if it finds the VS Code `code` command. VS Code is not required to install or run the Prose CLI.

To install the included VSIX manually:

1. In VS Code, open **Extensions** → **...** → **Install from VSIX...**.
2. Select `Prose-<version>.vsix` from the release ZIP's `dist` folder.
3. Reload VS Code if prompted.

Alternatively, run:

```powershell
code --install-extension .\dist\Prose-<version>.vsix
```

## Use the extension

Open a `.prose` file. The extension activates for Prose documents and provides:

- Syntax colors for the implemented keywords, strings and interpolation, comments, numbers, operators, constants, built-ins, and function names.
- Comment toggling (`#`), bracket matching, auto-closing pairs, indentation, and snippets.
- Completion and hover details for the language keywords and built-ins implemented in this version.
- **Prose: Check Current File** for diagnostics in the Problems panel.
- **Prose: Run Current File** for saved-file execution and output in the Prose output channel.

Diagnostics check the editor buffer by writing it to a temporary file. The check command does not execute the script. Running a script may modify files or start processes, so inspect it before using the Run command.

The extension defaults to `prose.exe` on `PATH`. Configure the executable path if needed:

```json
{
  "prose.executablePath": "C:\\Program Files\\Prose-lang\\runtime\\prose.exe"
}
```

Settings:

| Setting | Default | Description |
| --- | --- | --- |
| `prose.executablePath` | `prose.exe` | Prose CLI path or command name. |
| `prose.enableDiagnostics` | `true` | Enable syntax diagnostics. |
| `prose.checkOnSave` | `true` | Run an additional syntax check when saving. |

If VS Code was open during installation, restart it so it sees the updated `PATH`.

## Develop and package

The source extension is in `vscode-prose`. Open that folder in VS Code and press **F5** to launch an Extension Development Host. The extension has no runtime npm dependencies. Install the development package and create a VSIX with:

```powershell
Set-Location .\vscode-prose
npm install
npm run package -- --out ..\dist\Prose-0.1.0.vsix
```

To build the matching runtime, VSIX, and distributable installer ZIP together, run `.\installer\build-release.ps1` from the repository root. Update the TextMate grammar and completion/hover tables when the interpreter language changes; they should describe only syntax and functions present in `src\prose\Program.cs`.

