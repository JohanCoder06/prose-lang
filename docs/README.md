# Prose documentation

Use this documentation as a guide to the current Prose interpreter in `src/prose`. Prose is an early-stage language: descriptions here are intended to match this checkout, not a promise of long-term compatibility.

## Start here

1. Follow [Your first Prose script](tutorials/first-script.md) for variables, functions, and loops.
2. Read the [language reference](language-reference.md) when you need syntax details.
3. Use the [built-in function reference](built-ins.md) for file, path, process, watcher, JSON, collection, and math APIs.
4. See the [CLI guide](cli.md) to run scripts, check syntax, or use the REPL.
5. Follow [Windows installation](installation.md) to install, upgrade, or remove Prose.

## Guides

- [File and task automation](tutorials/automation.md)
- [VS Code extension](vscode-extension.md)
- [Runnable Prose examples](../examples/README.md)
- [Troubleshooting](troubleshooting.md)
- [Development and builds](development.md)

## Current boundaries

- The project targets Windows with .NET 8 (`net8.0-windows`).
- Script files use the `.prose` extension by convention.
- Local `.prose` modules can be imported with optional namespaces; there is no package manager yet.
- Scripts can access the filesystem and start child processes as the current user.

