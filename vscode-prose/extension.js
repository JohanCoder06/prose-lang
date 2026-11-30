const vscode = require("vscode");
const { execFile } = require("child_process");
const fs = require("fs/promises");
const os = require("os");
const path = require("path");

const KEYWORDS = [
  ["let", "Declare a variable."],
  ["if", "Run an indented block when a value is truthy."],
  ["otherwise", "Use as an alternative branch, optionally followed by `if`."],
  ["else", "Alternative branch for `if` or `match`."],
  ["while", "Repeat an indented block while its condition is truthy."],
  ["for", "Iterate over a list, string, map keys, or range."],
  ["in", "Membership operator or `for` loop separator."],
  ["repeat", "Start a fixed-count loop; use `repeat count times:`."],
  ["times", "End a `repeat` loop header."],
  ["function", "Declare a named function with an indented body."],
  ["return", "Return a value from the current function."],
  ["match", "Select the first matching `when` arm."],
  ["when", "Start a `match` pattern arm."],
  ["is", "Equality comparison; `==` is also supported."],
  ["not", "Logical negation; also used in `is not` and `not in`."],
  ["and", "Short-circuit logical conjunction."],
  ["or", "Short-circuit logical disjunction."],
  ["break", "Exit the nearest loop."],
  ["continue", "Continue with the next loop iteration."],
  ["to", "Create an inclusive ascending or descending range."],
  ["say", "Write values followed by a newline."],
  ["print", "Alias for `say`."],
  ["write", "Write values without a trailing newline."]
];

const BUILTINS = {
  abs: "abs(number) — Return the absolute value.",
  all: "all(list, function) — True when every callback result is truthy.",
  any: "any(list, function) — True when at least one callback result is truthy.",
  append_file: "append_file(path, text) — Append text to a file.",
  assert: "assert(condition[, message]) — Stop with an assertion error when the condition is false.",
  boolean: "boolean(value) — Convert a value's truthiness to a boolean.",
  ceil: "ceil(number) — Round up to an integer value.",
  change_directory: "change_directory(path) — Change the process working directory.",
  contains: "contains(container, item) — Search a string, list, map keys, or range.",
  copy_file: "copy_file(source, destination[, overwrite]) — Copy a file.",
  create_directory: "create_directory(path) — Create a directory and missing parents.",
  current_directory: "current_directory() — Return the process working directory.",
  delete_directory: "delete_directory(path[, recursive]) — Delete a directory.",
  delete_file: "delete_file(path) — Delete a file.",
  directory_exists: "directory_exists(path) — Test whether a directory exists.",
  ends_with: "ends_with(text, suffix) — Case-sensitive suffix test.",
  error: "error(message) — Stop with a Prose error.",
  exit: "exit([code]) — Stop and return an exit code.",
  file_exists: "file_exists(path) — Test whether a file exists.",
  filter: "filter(list, function) — Keep items whose callback result is truthy.",
  first: "first(list) — Return the first item, or nothing for an empty list.",
  floor: "floor(number) — Round down to an integer value.",
  get_env: "get_env(name) — Read an environment variable or return nothing.",
  join: "join(list, separator) — Join list values into a string.",
  keys: "keys(map) — Return map keys as a list.",
  last: "last(list) — Return the last item, or nothing for an empty list.",
  length: "length(value) — Get string, list, map, or range length.",
  list_directories: "list_directories(path[, pattern]) — List matching child directories.",
  list_files: "list_files(path[, pattern]) — List matching files in a directory.",
  lower: "lower(text) — Convert text to lowercase.",
  map: "map(list, function) — Transform each list item with a callback.",
  max: "max(a, b) — Return the larger number.",
  min: "min(a, b) — Return the smaller number.",
  move_directory: "move_directory(source, destination) — Move a directory.",
  move_file: "move_file(source, destination) — Move a file.",
  now: "now() — Return local time as yyyy-MM-dd HH:mm:ss.",
  number: "number(value) — Convert a number or numeric string to a number.",
  path_absolute: "path_absolute(path) — Return an absolute path.",
  path_extension: "path_extension(path) — Return a path's extension.",
  path_join: "path_join(part, ...) — Join string path components.",
  path_name: "path_name(path) — Return the final path component.",
  path_parent: "path_parent(path) — Return the absolute parent directory.",
  pop: "pop(list) — Remove and return the last item.",
  pow: "pow(base, exponent) — Raise a number to a power.",
  push: "push(list, value) — Append and return the list.",
  random: "random([max]) or random(min, max) — Generate a random number; integer upper bounds are exclusive.",
  read_file: "read_file(path) — Read an entire text file.",
  read_line: "read_line() — Read one line from standard input.",
  read_lines: "read_lines(path) — Read a text file as a list of lines.",
  reduce: "reduce(list, initial, function) — Fold items with a two-argument callback.",
  replace: "replace(text, old, new) — Replace occurrences of a substring.",
  round: "round(number) — Round to the nearest integer.",
  run_process: "run_process(executable, arguments[, working_directory]) — Run a child process and return stdout, stderr, and exit_code.",
  set_env: "set_env(name, value) — Set a process environment variable; nothing removes it.",
  sleep: "sleep(seconds) — Pause the current script.",
  split: "split(text, separator) — Split a string into a list.",
  sqrt: "sqrt(number) — Return the square root.",
  starts_with: "starts_with(text, prefix) — Case-sensitive prefix test.",
  string: "string(value) — Convert a value to display text.",
  trim: "trim(text) — Remove leading and trailing whitespace.",
  type: "type(value) — Return the Prose type name.",
  upper: "upper(text) — Convert text to uppercase.",
  values: "values(map) — Return map values as a list.",
  write_file: "write_file(path, text) — Create or replace a text file.",
  write_lines: "write_lines(path, list) — Write list values as separate lines."
};

function getExecutable() {
  const configured = vscode.workspace
    .getConfiguration("prose")
    .get("executablePath", "prose.exe");
  return configured && configured.trim() ? configured.trim() : "prose.exe";
}

function documentCwd(document) {
  const folder = vscode.workspace.getWorkspaceFolder(document.uri);
  return folder ? folder.uri.fsPath : path.dirname(document.uri.fsPath);
}

function execute(executable, args, cwd) {
  return new Promise((resolve) => {
    execFile(
      executable,
      args,
      { cwd, windowsHide: true, encoding: "utf8", maxBuffer: 1024 * 1024 },
      (error, stdout, stderr) => {
        const code = error
          ? (Number.isInteger(error.code) ? error.code : 1)
          : 0;
        resolve({
          error,
          code,
          stdout: stdout || "",
          stderr: stderr || ""
        });
      }
    );
  });
}

function diagnosticsFromOutput(document, output) {
  const diagnostics = [];
  const linePattern = /\[line\s+(\d+)\]\s*(.*)/g;
  let match;
  while ((match = linePattern.exec(output)) !== null) {
    const line = Math.max(0, Math.min(document.lineCount - 1, Number(match[1]) - 1));
    const width = document.lineAt(line).text.length;
    diagnostics.push(
      new vscode.Diagnostic(
        new vscode.Range(line, 0, line, Math.max(1, width)),
        match[2].trim(),
        vscode.DiagnosticSeverity.Error
      )
    );
  }
  if (diagnostics.length === 0 && output.trim()) {
    diagnostics.push(
      new vscode.Diagnostic(
        new vscode.Range(0, 0, 0, Math.max(1, document.lineAt(0).text.length)),
        output.trim(),
        vscode.DiagnosticSeverity.Error
      )
    );
  }
  return diagnostics;
}

function activate(context) {
  const output = vscode.window.createOutputChannel("Prose");
  const diagnosticCollection = vscode.languages.createDiagnosticCollection("prose");
  const pendingChecks = new Map();
  let missingCliNoticeShown = false;

  async function checkDocument(document) {
    if (document.languageId !== "prose" || document.isClosed) return;
    if (!vscode.workspace.getConfiguration("prose").get("enableDiagnostics", true)) {
      diagnosticCollection.delete(document.uri);
      return;
    }

    const version = document.version;
    let tempDirectory;
    try {
      tempDirectory = await fs.mkdtemp(path.join(os.tmpdir(), "prose-check-"));
      const tempFile = path.join(tempDirectory, "document.prose");
      await fs.writeFile(tempFile, document.getText(), "utf8");
      const result = await execute(getExecutable(), ["check", tempFile], documentCwd(document));
      if (document.isClosed || document.version !== version) return;

      const text = `${result.stdout}\n${result.stderr}`.trim();
      if (result.error && result.error.code === "ENOENT") {
        diagnosticCollection.delete(document.uri);
        output.appendLine(`Could not find Prose CLI "${getExecutable()}". Configure prose.executablePath.`);
        if (!missingCliNoticeShown) {
          missingCliNoticeShown = true;
          vscode.window.showErrorMessage(
            "Prose CLI not found. Configure prose.executablePath or add Prose to PATH."
          );
        }
        return;
      }
      if (result.code !== 0) {
        diagnosticCollection.set(document.uri, diagnosticsFromOutput(document, text));
      } else {
        diagnosticCollection.delete(document.uri);
      }
    } catch (error) {
      output.appendLine(`Syntax check failed: ${error.message}`);
      if (!document.isClosed && document.version === version) {
        diagnosticCollection.set(
          document.uri,
          diagnosticsFromOutput(document, `Syntax check failed: ${error.message}`)
        );
      }
    } finally {
      if (tempDirectory) {
        await fs.rm(tempDirectory, { recursive: true, force: true }).catch((error) => {
          output.appendLine(`Could not remove temporary check files: ${error.message}`);
        });
      }
    }
  }

  function scheduleCheck(document) {
    const key = document.uri.toString();
    const previous = pendingChecks.get(key);
    if (previous) clearTimeout(previous);
    pendingChecks.set(
      key,
      setTimeout(() => {
        pendingChecks.delete(key);
        void checkDocument(document);
      }, 350)
    );
  }

  const completionItems = [];
  for (const [word, detail] of KEYWORDS) {
    const item = new vscode.CompletionItem(word, vscode.CompletionItemKind.Keyword);
    item.detail = "Prose keyword";
    item.documentation = new vscode.MarkdownString(detail);
    completionItems.push(item);
  }
  for (const [name, detail] of Object.entries(BUILTINS)) {
    const item = new vscode.CompletionItem(name, vscode.CompletionItemKind.Function);
    item.detail = "Prose built-in";
    item.documentation = new vscode.MarkdownString(detail);
    completionItems.push(item);
  }

  context.subscriptions.push(
    output,
    diagnosticCollection,
    vscode.languages.registerCompletionItemProvider(
      "prose",
      { provideCompletionItems: () => completionItems },
      ..."_abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ".split("")
    ),
    vscode.languages.registerHoverProvider("prose", {
      provideHover(document, position) {
        const range = document.getWordRangeAtPosition(position);
        if (!range) return undefined;
        const word = document.getText(range);
        const detail = BUILTINS[word] || KEYWORDS.find(([keyword]) => keyword === word)?.[1];
        if (!detail) return undefined;
        return new vscode.Hover(new vscode.MarkdownString(`**${word}**  \n${detail}`), range);
      }
    }),
    vscode.commands.registerCommand("prose.checkFile", async () => {
      const document = vscode.window.activeTextEditor?.document;
      if (!document || document.languageId !== "prose") {
        vscode.window.showInformationMessage("Open a Prose file to check it.");
        return;
      }
      await checkDocument(document);
      vscode.window.setStatusBarMessage("Prose syntax check complete", 2500);
    }),
    vscode.commands.registerCommand("prose.runFile", async () => {
      const document = vscode.window.activeTextEditor?.document;
      if (!document || document.languageId !== "prose" || document.isUntitled) {
        vscode.window.showInformationMessage("Save a Prose file before running it.");
        return;
      }
      const saved = await document.save();
      if (!saved) {
        vscode.window.showWarningMessage("Save the Prose file before running it.");
        return;
      }
      output.clear();
      output.show(true);
      output.appendLine(`> ${getExecutable()} "${document.uri.fsPath}"`);
      const result = await execute(
        getExecutable(),
        [document.uri.fsPath],
        documentCwd(document)
      );
      if (result.stdout) output.append(result.stdout);
      if (result.stderr) output.append(result.stderr);
      if (result.error && result.error.code === "ENOENT") {
        output.appendLine(`\nCould not find Prose CLI "${getExecutable()}".`);
        vscode.window.showErrorMessage(
          "Prose CLI not found. Configure prose.executablePath or add Prose to PATH."
        );
      } else if (result.error && result.code === -1) {
        output.appendLine(`\nCould not start Prose: ${result.error.message}`);
        vscode.window.showErrorMessage(`Could not start Prose: ${result.error.message}`);
      } else {
        output.appendLine(`\n[Prose exited with code ${result.code}]`);
      }
    }),
    vscode.workspace.onDidOpenTextDocument(scheduleCheck),
    vscode.workspace.onDidChangeTextDocument((event) => scheduleCheck(event.document)),
    vscode.workspace.onDidSaveTextDocument((document) => {
      if (vscode.workspace.getConfiguration("prose").get("checkOnSave", true)) {
        scheduleCheck(document);
      }
    }),
    vscode.workspace.onDidCloseTextDocument((document) => {
      const key = document.uri.toString();
      const timer = pendingChecks.get(key);
      if (timer) clearTimeout(timer);
      pendingChecks.delete(key);
      diagnosticCollection.delete(document.uri);
    }),
    vscode.workspace.onDidChangeConfiguration((event) => {
      if (event.affectsConfiguration("prose")) {
        for (const document of vscode.workspace.textDocuments) {
          if (document.languageId === "prose") scheduleCheck(document);
        }
      }
    })
  );

  for (const document of vscode.workspace.textDocuments) {
    if (document.languageId === "prose") scheduleCheck(document);
  }
}

function deactivate() {}

module.exports = { activate, deactivate };
