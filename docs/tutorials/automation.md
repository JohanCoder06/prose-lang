# Tutorial: file and task automation

This tutorial creates a uniquely named workspace, writes a report, starts a child process, and removes only the workspace it created. The subprocess example uses `cmd.exe`, matching the current Windows target.

## Create and populate a workspace

```prose
let temp_root = get_env("TEMP")
if temp_root is nothing or temp_root is "":
    temp_root = current_directory()

let workspace = path_join(temp_root, "prose-task-" + string(random(10000, 99999)))
while directory_exists(workspace):
    workspace = path_join(temp_root, "prose-task-" + string(random(10000, 99999)))

let report_path = path_join(workspace, "report.txt")
create_directory(workspace)
write_lines(report_path, [
    "Task started",
    "Created by Prose"
])
```

`create_directory` also creates missing parent directories. `write_lines` replaces the file and writes one value per line.

## Inspect and copy files

```prose
if file_exists(report_path):
    say "Report contents:"
    for each line in read_lines(report_path):
        say "- {line}"

let backup_path = path_join(workspace, "report.backup.txt")
copy_file(report_path, backup_path)
say "Workspace files: {list_files(workspace)}"
```

Use `copy_file(source, destination, true)` only when replacing an existing destination is intentional. The default is not to overwrite.

## Start an external program

Arguments are passed as a list, not as one shell command string:

```prose
let result = run_process("cmd.exe", ["/c", "echo", "automation complete"], workspace)
say "Exit code: {result.exit_code}"
say "Output: {trim(result.stdout)}"
if result.exit_code is not 0:
    say result.stderr
```

This direct process invocation avoids shell parsing unless the executable you choose is itself a shell. The process runs synchronously. Inspect `exit_code` and `stderr` when handling failures.

## Clean up

```prose
delete_directory(workspace, true)
say "Removed the temporary workspace."
```

Recursive deletion is powerful. Only pass a path your script created and verified. Do not replace `workspace` with a broad path such as a home directory or project root.

## Complete example

Save the snippets as `automation.prose` in this order and run it with:

```powershell
dotnet .\src\prose\bin\Release\net8.0-windows\prose.dll run .\automation.prose
```

For more operations and exact argument forms, see the [built-in function reference](../built-ins.md).

