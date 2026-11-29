# Tutorial: your first Prose script

This tutorial builds a small command-line greeting and report. It assumes Prose has been built; see the [CLI guide](../cli.md) for commands.

## 1. Create a script

Create `greeting.prose`:

```prose
let name = "Ada"
say "Hello, {name}!"
```

Run it from the repository root:

```powershell
dotnet .\src\prose\bin\Release\net8.0-windows\prose.dll .\greeting.prose
```

You can also use the explicit `run` command. Add values after the script path to pass arguments into `args`.

## 2. Add a function

Functions use indented blocks and return values with `return`:

```prose
function greet(person):
    return "Hello, {person}!"

say greet(name)
```

## 3. Work with lists and loops

Ranges include their endpoints. Use `for each` to iterate a list or range:

```prose
let guests = ["Ada", "Grace", "Katherine"]
for each guest in guests:
    say greet(guest)

for number in 1 to 3:
    say "Count: {number}"
```

## 4. Filter and transform values

Collection helpers accept a named function:

```prose
function long_name(person):
    return length(person) > 4

say "Long names: {filter(guests, long_name)}"
```

## 5. Use conditions

```prose
if length(guests) > 0:
    say "There are {length(guests)} guests."
else:
    say "The guest list is empty."
```

## Full example

```prose
let guests = ["Ada", "Grace", "Katherine"]

function greet(person):
    return "Hello, {person}!"

function long_name(person):
    return length(person) > 4

for each guest in guests:
    say greet(guest)

say "Names with more than four letters: {filter(guests, long_name)}"
```

Save it as `greeting.prose`, then run:

```powershell
dotnet .\src\prose\bin\Release\net8.0-windows\prose.dll check .\greeting.prose
dotnet .\src\prose\bin\Release\net8.0-windows\prose.dll run .\greeting.prose
```

Continue with the [language reference](../language-reference.md) or the [automation tutorial](automation.md).

