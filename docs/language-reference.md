# Prose language reference

This reference describes the syntax currently implemented by the interpreter.

## Source layout and comments

Prose uses one statement per line and indentation to mark blocks. Use a colon before a block and indent its body consistently:

```prose
if score >= 70:
    say "passed"
else:
    say "try again"
```

Lines beginning with `#`, or text after `#` on a line, are comments. Blank lines are ignored. Spaces are recommended for indentation; tabs count as four spaces. Inconsistent indentation is an error. CRLF and LF source files are accepted.

Newlines inside parentheses, lists, and maps may be continued without ending the statement:

```prose
let values = [
    10,
    20,
    30
]
```

## Values and literals

| Value kind | Examples |
| --- | --- |
| Number | `0`, `-4`, `3.14` |
| String | `"hello"`, `"hello, {name}"` |
| Boolean | `true`, `false` |
| Empty value | `nothing` |
| List | `[1, "two", false]` |
| Map | `{"name": "Ada", "active": true}` |
| Range | `1 to 5` |

Numbers are finite floating-point values. Strings use double quotes and support `\n`, `\r`, `\t`, `\"`, `\\`, `\{`, and `\}` escapes. Expressions inside `{...}` are evaluated and converted to text:

```prose
let user = "Ada"
say "Welcome, {user.upper}!"
```

Lists and maps can contain mixed value types. Map keys are converted to strings. Access list and string elements by numeric index; negative indexes count from the end. Indexes must be whole numbers. Map keys can be accessed with brackets or dot notation:

```prose
let colors = ["red", "green", "blue"]
say colors[-1]
colors[0] = "crimson"

let person = {"name": "Ada"}
say person.name
person["name"] = "Grace"
```

Reading a missing map key returns `nothing`. String and list values expose a `.length` property; ranges also expose `.length`.

## Variables and assignment

Declare a variable with `let`; assigning to an existing variable does not use `let`:

```prose
let total = 10
total = total + 5
total += 2
total -= 1
total *= 3
total /= 2
```

Compound assignment supports `+=`, `-=`, `*=`, `/=`, and `%=`. `+=` also concatenates strings and lists. Assignments may target a variable, list/map index, or map property.

## Conditions and truthiness

`if`, `otherwise if`, and `else` (also `otherwise`) select branches:

```prose
if temperature > 30:
    say "hot"
otherwise if temperature > 15:
    say "mild"
else:
    say "cold"
```

Conditions accept any value. `false`, `nothing`, numeric zero, an empty string, and empty lists/maps are falsey. Other values, including ranges, are truthy.

`and` and `or` short-circuit and return one of their operands. `not` returns a boolean:

```prose
if account is not nothing and account.active:
    say "account is active"
```

## Operators and precedence

From lowest to highest:

1. `or`
2. `and`
3. `not`
4. Comparisons: `is`, `is not`, `<`, `>`, `<=`, `>=`, `in`, `not in`
5. Inclusive range construction: `to`
6. Addition and subtraction: `+`, `-`
7. Multiplication, division, and remainder: `*`, `/`, `%`
8. Unary minus: `-value`
9. Calls and access: `function(...)`, `value[index]`, `value.property`

Parentheses can make precedence explicit. `is` and `is not` compare values for equality; `==` and `!=` are also accepted.

`in` tests for a list item, string substring, map key, or range value:

```prose
say "green" in ["red", "green"]
say "blue" not in ["red", "green"]
```

`+` adds numbers, concatenates strings, or concatenates lists. Arithmetic requires numeric values; division and remainder by zero are errors.

## Ranges

`start to end` creates an inclusive range. Ranges work in loops and can be iterated without first creating a list:

```prose
for each number in 1 to 3:
    say number

for number in 3 to 1:
    say number
```

Both ascending and descending ranges are supported. Range endpoints must be whole numbers within the 32-bit integer range. Range indexing and membership are supported.

## Loops

`while` repeats while its condition is truthy:

```prose
let count = 0
while count < 3:
    count += 1
    say count
```

`for` iterates through a list, string, map keys, or range:

```prose
for each item in ["a", "b"]:
    say item
```

`each` is optional. `repeat` runs a block a whole, non-negative number of times:

```prose
repeat 3 times:
    say "again"
```

Use `break` to leave the nearest loop and `continue` to move to its next iteration. Both are errors outside a loop.

## Functions

Named functions have parameters and an indented body. `return` produces a value; omitting it returns `nothing`.

```prose
function area(width, height):
    return width * height

say area(4, 5)
```

Functions can call themselves recursively and can be passed by name to collection helpers:

```prose
function double(number):
    return number * 2

say map([1, 2, 3], double)
```

Calling a function with the wrong number of arguments is an error. `return` is only valid inside a function.

## Modules

Import reusable `.prose` files with `import "path"`; use `as name` to expose the module through a namespace:

```prose
import "libraries/math.prose" as math
say math.add(2, 3)

import "libraries/constants.prose"
say answer
```

Paths are resolved relative to the importing script. Module-level functions and variables are imported. Namespaced imports expose these values as properties of the namespace; unnamespaced imports add them to the current scope. Circular imports are errors.

## Match

`match` selects the first matching `when` arm. Patterns can be values or numeric ranges; `otherwise` (or `else`) is the fallback:

```prose
match score:
    when 90 to 100:
        say "excellent"
    when 0 to 89:
        say "keep going"
    otherwise:
        say "invalid score"
```

## Output

`say` and `print` write their values followed by a newline. Multiple values are joined without an automatic separator. `write` writes without a trailing newline:

```prose
say "Hello, ", "world!"
write "working..."
say " done"
```

Use `read_line()` for interactive input; it reads one line from standard input.

