# Built-in function reference

Built-ins are available globally. Unless noted otherwise, they require exactly the shown arguments. A wrong argument count or type raises an error.

## General values and errors

| Function | Behavior |
| --- | --- |
| `length(value)` | Number of characters, list items, map keys, or range items. |
| `type(value)` | Type name: `number`, `string`, `boolean`, `nothing`, `list`, `map`, `range`, `function`, or `builtin`. |
| `string(value)` | Convert a value to its display text. |
| `number(value)` | Return a number unchanged or parse a numeric string. Invalid and non-finite values are errors. |
| `boolean(value)` | Return the value's truthiness as a boolean. |
| `assert(condition[, message])` | Stop with an assertion error when `condition` is false. |
| `read_line()` | Read one line from standard input; end-of-input returns an empty string. |
| `error(message)` | Stop execution with a Prose error containing the message. |
| `exit()` / `exit(code)` | Stop the script and return the optional integer code to the operating system. |

## Strings

| Function | Behavior |
| --- | --- |
| `upper(text)` / `lower(text)` | Convert case invariantly. |
| `trim(text)` | Remove leading and trailing whitespace. |
| `split(text, separator)` | Split a string into a list. |
| `join(list, separator)` | Join list values using a separator. |
| `replace(text, old, new)` | Replace occurrences of `old` with `new`. |
| `starts_with(text, prefix)` | Case-sensitive, ordinal prefix test. |
| `ends_with(text, suffix)` | Case-sensitive, ordinal suffix test. |
| `contains(container, item)` | Search a string, list, map keys, or range. |

## Lists and maps

| Function | Behavior |
| --- | --- |
| `push(list, value)` | Append and return the list. |
| `pop(list)` | Remove and return the last item; an empty list returns `nothing`. |
| `first(list)` / `last(list)` | Return the first/last item, or `nothing` for an empty list. |
| `keys(map)` / `values(map)` | Return map keys or values as a list. |
| `map(list, function)` | Call `function(item)` for each item and return the result list. |
| `filter(list, function)` | Keep items where `function(item)` is truthy. |
| `reduce(list, initial, function)` | Fold items using `function(accumulator, item)`. |
| `any(list, function)` | True if any `function(item)` result is truthy. |
| `all(list, function)` | True if every `function(item)` result is truthy. |

Collection callbacks can be named Prose functions:

```prose
function is_even(number):
    return number % 2 is 0

say filter([1, 2, 3, 4], is_even)
```

`any` is false for an empty list; `all` is true for an empty list. `reduce` returns its initial value for an empty list.

## Math and time

| Function | Behavior |
| --- | --- |
| `abs(number)` | Absolute value. |
| `sqrt(number)` | Square root. |
| `pow(base, exponent)` | Exponentiation. |
| `min(a, b)` / `max(a, b)` | Smaller/larger of two numbers. |
| `floor(number)` / `ceil(number)` | Round down/up to an integer value. |
| `round(number)` | Round to the nearest integer; midpoint behavior follows .NET's `Math.Round`. |
| `random()` | Random floating-point value in `[0, 1)`. |
| `random(max)` | Random integer in `[0, max)`; `max` must be positive. |
| `random(min, max)` | Random integer in `[min, max)`; `min` must be less than `max`. |
| `now()` | Local time formatted as `yyyy-MM-dd HH:mm:ss`. |
| `sleep(seconds)` | Block the current script for the given non-negative duration. |

## Files and directories

Paths are interpreted relative to the process working directory unless they are absolute.

| Function | Behavior |
| --- | --- |
| `read_file(path)` | Read the entire text file. |
| `read_lines(path)` | Read a text file as a list of lines. |
| `write_file(path, text)` | Create or replace a text file. |
| `append_file(path, text)` | Append text to a file. |
| `write_lines(path, list)` | Write list values as separate lines. |
| `file_exists(path)` | Test whether a file exists. |
| `directory_exists(path)` | Test whether a directory exists. |
| `create_directory(path)` | Create a directory and any missing parents. |
| `delete_file(path)` | Delete a file if it exists. |
| `delete_directory(path[, recursive])` | Delete a directory; recursive deletion defaults to false. |
| `copy_file(source, destination[, overwrite])` | Copy a file; overwriting defaults to false. |
| `move_file(source, destination)` | Move a file. |
| `move_directory(source, destination)` | Move a directory. |
| `list_files(path[, pattern])` | Return matching files directly inside a directory; default pattern is `*`. |
| `list_directories(path[, pattern])` | Return matching child directories; default pattern is `*`. |
| `list_files(path, pattern, recursive)` / `list_directories(path, pattern, recursive)` | Include descendants when `recursive` is true. |
| `find_files(path[, pattern])` / `find_directories(path[, pattern])` | Search descendants recursively; the pattern defaults to `*`. |
| `file_info(path)` | Return file `name`, `full_path`, `extension`, `size`, UTC timestamps, and `is_read_only`. Missing files are errors. |
| `directory_info(path)` | Return directory `name`, `full_path`, and UTC creation/modification timestamps. Missing directories are errors. |
| `watch_directory(path, seconds)` | Watch the directory and all descendants for the specified duration; return event maps with `type` (`created`, `modified`, or `deleted`) and full `path`. |

File listing patterns use the platform's .NET wildcard pattern syntax. Results are full paths sorted case-insensitively.

## Paths and working directory

| Function | Behavior |
| --- | --- |
| `current_directory()` | Get the process working directory. |
| `change_directory(path)` | Change the process working directory. |
| `path_join(part, ...)` | Join one or more string path components. |
| `path_absolute(path)` | Return an absolute path. |
| `path_parent(path)` | Return the absolute path's parent directory, or an empty string if none. |
| `path_name(path)` | Return the final path component. |
| `path_extension(path)` | Return the file extension, including its leading dot. |

## Environment

| Function | Behavior |
| --- | --- |
| `get_env(name)` | Return the environment variable as a string, or `nothing` if unset. |
| `set_env(name, value)` | Set a process environment variable. Passing `nothing` removes it. |

Changes made with `set_env` affect the running Prose process and child processes; they do not permanently change the user's environment.

## Processes

```prose
let result = run_process("cmd.exe", ["/c", "echo", "hello"])
say result.exit_code
say trim(result.stdout)
```

`run_process(executable, arguments[, working_directory])` launches an executable directly and waits for it to finish. `arguments` must be a list; each item is converted to text and passed as one argument. It does not implicitly start a shell. The returned map contains:

- `stdout`: captured standard output
- `stderr`: captured standard error
- `exit_code`: process exit code

A nonzero child exit code is returned normally and should be checked by the script. Process-launch and working-directory errors are reported as runtime errors. The current build targets Windows, so `cmd.exe` examples are Windows-specific.

| Function | Behavior |
| --- | --- |
| `process_id()` | Return the current Prose process ID. |
| `start_process(executable, arguments[, working_directory])` | Launch a child without waiting and return its process ID. |
| `wait_process(pid)` | Wait for a child started by this interpreter; return its exit code. |
| `terminate_process(pid[, force])` | Terminate a child started by this interpreter. `force` defaults to false and requests termination of its process tree when true. Returns false if the process has already exited. |

Process-control functions only manage child processes started by the current interpreter. Use `wait_process` after termination to collect the exit code and release the process handle.

## Modules

Import a `.prose` file by a path string or string variable. Relative module paths resolve against the importing script's directory. An optional namespace keeps module names grouped:

```prose
import "libraries/math.prose" as math
say math.add(2, 3)

import "libraries/constants.prose"
say answer
```

Module-level variables and functions are imported. Namespaced imports expose them as properties of a map-like namespace; unnamespaced imports add them to the current scope. Circular imports are reported as errors.

## JSON

JSON objects and arrays become mutable Prose maps and lists; JSON null becomes `nothing`. Modify values with normal map/list assignment, then write the updated structure:

```prose
let settings = read_json("settings.json")
settings.theme = "dark"
settings.items[0] = "updated"
write_json("settings.json", settings, true)
```

`parse_json(text)` parses a JSON string, `read_json(path)` reads and parses a file, and `write_json(path, value[, pretty])` writes a JSON-compatible value (pretty printing defaults to false). `to_json(value[, pretty])` returns serialized JSON text. Only finite numbers, strings, booleans, `nothing`, lists, and maps can be serialized.

