# Windows installation

Prose releases are self-contained Windows x64 packages. They include the compiled interpreter, installer, file icon, documentation, sample script, and a packaged VS Code extension. The .NET runtime is not required on the target computer.

## Install

1. Download and extract `Prose-<version>-windows-x64.zip` to a folder you can write to.
2. Run `install.bat`.
3. Keep the default `%ProgramFiles%\Prose-lang` location for a machine-wide install, or enter another folder. A location under Program Files requires administrator approval; other locations default to the current user's scope.
4. If the VS Code `code` command is available, choose whether to install the extension when prompted. VS Code is optional.

Open a new terminal to refresh its `PATH`. Restart Windows Explorer if the `.prose` icon or double-click action does not update immediately.

To confirm the CLI is available:

```powershell
prose --version
prose --help
```

The included `examples\first_run.prose` demonstrates the language and common automation tasks. It creates a unique temporary folder and cleans it up after a successful run.

## Install for the current user

To install without administrator rights, choose a directory outside Program Files in the installer, for example `%LOCALAPPDATA%\Programs\Prose-lang`. From PowerShell, an unattended user-scope install can be run with:

```powershell
.\installer\install.ps1 -InstallDir "$env:LOCALAPPDATA\Programs\Prose-lang" -Scope User -NonInteractive
```

The script is part of the project checkout and release package. If running it from a source checkout, first build the runtime payload with `.\installer\build-release.ps1`.

## Upgrade

Run the new release's `install.bat` and select the same installation directory. The installer checks its ownership metadata and stages the new runtime before replacing the old one. It preserves unrelated files in the installation directory and runtime folder, refuses to overwrite an unowned file, and keeps the existing install scope.

If the directory is not an existing Prose installation, it must be empty. Choose another directory rather than allowing an unrelated directory to be modified.

## Uninstall

Run `uninstall.bat` from the installation's release folder, or run the uninstaller included with the project:

```powershell
.\installer\install.ps1 -Uninstall -InstallDir "$env:ProgramFiles\Prose-lang"
```

The uninstaller removes only files recorded as Prose-owned. It removes its PATH entry and restores the previous `.prose` association only if Prose's registered file type is still the active association. Unrelated files and a newer association made by another application are preserved. For a machine-wide installation, Windows requests administrator approval. The VS Code extension is offered for removal separately when the VS Code CLI is available.

If unowned files remain in the installation directory, the directory is kept; remove those files yourself if you no longer need them.

## File associations and Windows behavior

The installer registers the friendly `Prose script` file type, a Prose icon, and an open command that passes the selected script path to `prose.exe`. It snapshots the previous `.prose` default for safe uninstall.

Windows protects some per-user default-app choices with a `UserChoice` setting. An existing protected choice may take precedence over a newly registered association; choose Prose for `.prose` files in Windows **Default apps** if double-clicking still opens another program. The installer does not modify or delete the protected `UserChoice` registry data.

Windows Explorer and already-open terminals cache file associations and environment variables. Restart Explorer or open a fresh terminal if changes are not visible immediately.

## Build a release package

From the repository root, run:

```powershell
.\installer\build-release.ps1
```

The build requires the .NET 8 SDK, Node.js/npm, and the VS Code Extension CLI (`vsce`). It publishes the actual `src\prose\Prose.csproj` as a self-contained Windows x64 single-file executable, packages the extension, and assembles the release ZIP in `dist\`. Building the release does not install Prose or change PATH or registry settings.

## Troubleshooting

- **A permission prompt appears:** the selected path is under Program Files and needs machine-wide permissions. Cancel and choose a user-writable folder for a per-user install.
- **The installer reports an occupied directory:** select an empty directory or the exact directory of an existing Prose installation. It will not adopt arbitrary files.
- **`prose` is not found after install:** open a new terminal. Check that the selected runtime directory is in the matching user or machine `PATH`.
- **Double-click still opens a different application:** check Windows Default apps for `.prose`; a protected per-user choice can override the registered association.
- **The icon looks old:** restart Explorer or sign out and back in to refresh the icon cache.
- **VS Code cannot find Prose:** restart VS Code after installing or configure `prose.executablePath` as described in the [VS Code extension guide](vscode-extension.md).
- **Extension auto-install was unavailable:** use the packaged VSIX from the release ZIP with **Extensions → ... → Install from VSIX...**, or run `code --install-extension .\dist\Prose-<version>.vsix`.
- **Elevation was cancelled:** no privileged operation was performed. Re-run the installer if you want to proceed.

