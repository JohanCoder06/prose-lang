// ============================================================================
//  Prose — A beginner-friendly scripting language
//  MIT License · contributions welcome
// ============================================================================
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;

#nullable enable

namespace Prose;

// ============================================================================
//  TOKENS
// ============================================================================
public enum T {
    // Literals
    Number, String, Ident,
    True, False, Nothing,

    // Keywords
    Let, If, Otherwise, Else, While, For, In, Repeat, Times,
    Function, Return, Match, When, Is, Not, And, Or,
    Break, Continue, To, Say, Print, Write,

    // Operators
    Assign, Plus, Minus, Star, Slash, Percent,
    PlusEq, MinusEq, StarEq, SlashEq, PercentEq,
    NotEqual,
    Lt, Gt, Le, Ge,

    // Punctuation
    LParen, RParen, LBracket, RBracket, LBrace, RBrace,
    Comma, Colon, Dot,

    // Structure
    Newline, Indent, Dedent, EOF
}

public record Token(T type, string text, int line, int col, object? value = null);

// ============================================================================
//  ERRORS
// ============================================================================
public class ProseError : Exception {
    public int Line;
    public ProseError(string message, int line = 0) : base(message) { Line = line; }
    public override string ToString() => Line > 0 ? $"[line {Line}] {Message}" : Message;
}

// ============================================================================
//  LEXER
// ============================================================================
public class Lexer {
    static readonly Dictionary<string, T> Keywords = new() {
        ["let"] = T.Let, ["if"] = T.If, ["otherwise"] = T.Otherwise, ["else"] = T.Else,
        ["while"] = T.While, ["for"] = T.For, ["in"] = T.In, ["repeat"] = T.Repeat,
        ["times"] = T.Times, ["function"] = T.Function, ["return"] = T.Return,
        ["match"] = T.Match, ["when"] = T.When, ["is"] = T.Is, ["not"] = T.Not,
        ["and"] = T.And, ["or"] = T.Or, ["break"] = T.Break, ["continue"] = T.Continue,
        ["to"] = T.To, ["true"] = T.True, ["false"] = T.False, ["nothing"] = T.Nothing,
        ["say"] = T.Say, ["print"] = T.Print, ["write"] = T.Write,
    };

    readonly string src;
    readonly List<Token> toks = new();
    readonly Stack<int> indents = new();
    int pos = 0, line = 1, col = 1;
    bool atLineStart = true;
    readonly Stack<(char delimiter, int line)> brackets = new();

    public Lexer(string source) {
        src = source.Replace("\r\n", "\n").Replace('\r', '\n');
        indents.Push(0);
    }

    char Peek(int o = 0) => pos + o < src.Length ? src[pos + o] : '\0';

    public List<Token> Scan() {
        while (pos < src.Length) {
            char c = Peek();

            if (c == '\n') {
                pos++; line++; col = 1;
                if (brackets.Count == 0) { Emit(T.Newline, "\\n"); atLineStart = true; }
                continue;
            }

            if (atLineStart && brackets.Count == 0) {
                HandleIndent();
                if (pos >= src.Length) break;
                c = Peek();
                if (c == '\n') continue;    // blank line with trailing spaces
            }
            if (c == ' ' || c == '\t') { pos++; col++; continue; }
            if (c == '#') { while (Peek() != '\n' && Peek() != '\0') pos++; continue; }

            atLineStart = false;
            LexToken();
        }
        if (brackets.Count > 0) {
            var opening = brackets.Peek();
            throw new ProseError($"Unclosed '{opening.delimiter}'", opening.line);
        }
        while (indents.Count > 1) { indents.Pop(); Emit(T.Dedent, ""); }
        Emit(T.EOF, "");
        return toks;
    }

    void Emit(T type, string text, object? value = null) => toks.Add(new Token(type, text, line, col, value));

    void HandleIndent() {
        int indent = 0, startLine = line;
        while (Peek() == ' ' || Peek() == '\t') { indent += Peek() == '\t' ? 4 : 1; pos++; col++; }
        if (Peek() == '\n' || Peek() == '#' || Peek() == '\0') return;

        int cur = indents.Peek();
        if (indent > cur) { indents.Push(indent); toks.Add(new Token(T.Indent, "", startLine, 1)); }
        else if (indent < cur) {
            while (indents.Count > 1 && indents.Peek() > indent) { indents.Pop(); toks.Add(new Token(T.Dedent, "", startLine, 1)); }
            if (indents.Peek() != indent) throw new ProseError($"Inconsistent indentation (expected {indents.Peek()} spaces, got {indent})", line);
        }
    }

    void LexToken() {
        char c = Peek();

        if (c == '"') { LexString(); return; }
        if (char.IsDigit(c)) { LexNumber(); return; }
        if (char.IsLetter(c) || c == '_') { LexIdent(); return; }

        if (c == '=' && Peek(1) == '=') { Emit(T.Is, "=="); pos += 2; col += 2; return; }
        if (c == '!' && Peek(1) == '=') { Emit(T.NotEqual, "!="); pos += 2; col += 2; return; }
        if (c == '<' && Peek(1) == '=') { Emit(T.Le, "<="); pos += 2; col += 2; return; }
        if (c == '>' && Peek(1) == '=') { Emit(T.Ge, ">="); pos += 2; col += 2; return; }
        if (c == '+' && Peek(1) == '=') { Emit(T.PlusEq, "+="); pos += 2; col += 2; return; }
        if (c == '-' && Peek(1) == '=') { Emit(T.MinusEq, "-="); pos += 2; col += 2; return; }
        if (c == '*' && Peek(1) == '=') { Emit(T.StarEq, "*="); pos += 2; col += 2; return; }
        if (c == '/' && Peek(1) == '=') { Emit(T.SlashEq, "/="); pos += 2; col += 2; return; }
        if (c == '%' && Peek(1) == '=') { Emit(T.PercentEq, "%="); pos += 2; col += 2; return; }

        pos++; col++;
        switch (c) {
            case '+': Emit(T.Plus, "+"); break;
            case '-': Emit(T.Minus, "-"); break;
            case '*': Emit(T.Star, "*"); break;
            case '/': Emit(T.Slash, "/"); break;
            case '%': Emit(T.Percent, "%"); break;
            case '=': Emit(T.Assign, "="); break;
            case '<': Emit(T.Lt, "<"); break;
            case '>': Emit(T.Gt, ">"); break;
            case '(': Emit(T.LParen, "("); brackets.Push(('(', line)); break;
            case ')': CloseBracket('(', ")"); Emit(T.RParen, ")"); break;
            case '[': Emit(T.LBracket, "["); brackets.Push(('[', line)); break;
            case ']': CloseBracket('[', "]"); Emit(T.RBracket, "]"); break;
            case '{': Emit(T.LBrace, "{"); brackets.Push(('{', line)); break;
            case '}': CloseBracket('{', "}"); Emit(T.RBrace, "}"); break;
            case ',': Emit(T.Comma, ","); break;
            case ':': Emit(T.Colon, ":"); break;
            case '.': Emit(T.Dot, "."); break;
            default: throw new ProseError($"Unexpected character '{c}'", line);
        }
    }

    void CloseBracket(char expected, string closing) {
        if (brackets.Count == 0)
            throw new ProseError($"Unmatched '{closing}'", line);
        var opening = brackets.Pop();
        if (opening.delimiter != expected)
            throw new ProseError($"Expected a closing delimiter for '{opening.delimiter}', found '{closing}'", line);
    }

    void LexNumber() {
        int start = pos, startLine = line;
        while (char.IsDigit(Peek()) || (Peek() == '.' && char.IsDigit(Peek(1)))) { pos++; col++; }
        var text = src.Substring(start, pos - start);
        if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) || !double.IsFinite(value))
            throw new ProseError($"Invalid number '{text}'", startLine);
        toks.Add(new Token(T.Number, text, startLine, 1, value));
    }

    void LexIdent() {
        int start = pos, startLine = line;
        while (char.IsLetterOrDigit(Peek()) || Peek() == '_') { pos++; col++; }
        var text = src.Substring(start, pos - start);
        toks.Add(Keywords.TryGetValue(text, out var kw)
            ? new Token(kw, text, startLine, 1)
            : new Token(T.Ident, text, startLine, 1));
    }

    void LexString() {
        int startLine = line;
        pos++; col++;
        var parts = new List<object>();
        var buf = new StringBuilder();

        while (Peek() != '"' && Peek() != '\0') {
            char c = Peek();
            if (c == '\\') {
                pos++; col++;
                if (Peek() == '\0') throw new ProseError("Unterminated string literal", startLine);
                char e = Peek(); pos++; col++;
                buf.Append(e switch { 'n' => '\n', 't' => '\t', 'r' => '\r', '"' => '"', '\\' => '\\', '{' => '{', '}' => '}', _ => e });
            } else if (c == '{') {
                if (buf.Length > 0) { parts.Add(buf.ToString()); buf.Clear(); }
                int interpolationLine = line;
                pos++; col++;
                int depth = 1;
                char quote = '\0';
                bool escaped = false, inComment = false;
                var expr = new StringBuilder();
                while (Peek() != '\0' && depth > 0) {
                    char current = Peek();
                    if (inComment) {
                        if (current == '\n') inComment = false;
                    } else if (quote != '\0') {
                        if (escaped) escaped = false;
                        else if (current == '\\') escaped = true;
                        else if (current == quote) quote = '\0';
                    } else if (current == '"') quote = '"';
                    else if (current == '#') inComment = true;
                    else if (current == '{') depth++;
                    else if (current == '}') {
                        depth--;
                        if (depth == 0) break;
                    }
                    expr.Append(current);
                    if (current == '\n') { line++; col = 1; } else col++;
                    pos++;
                }
                if (depth != 0) throw new ProseError("Unterminated string interpolation", startLine);
                pos++; col++;
                parts.Add(new RawInterp(expr.ToString(), interpolationLine));
            } else {
                buf.Append(c);
                if (c == '\n') { line++; col = 1; } else col++;
                pos++;
            }
        }
        if (Peek() != '"') throw new ProseError("Unterminated string literal", startLine);
        pos++; col++;
        if (buf.Length > 0 || parts.Count == 0) parts.Add(buf.ToString());
        toks.Add(new Token(T.String, "", startLine, 1, parts));
    }
}

public record RawInterp(string Source, int Line);

// ============================================================================
//  AST
// ============================================================================
public abstract class Stmt { public int Line; }
public abstract class Expr { public int Line; }

public class LetStmt : Stmt { public string Name = ""; public Expr Value = null!; }
public class AssignStmt : Stmt { public Expr Target = null!; public Expr Value = null!; }
public class CompoundStmt : Stmt { public Expr Target = null!; public string Op = ""; public Expr Value = null!; }
public class SayStmt : Stmt { public List<Expr> Values = new(); public bool Newline; }
public class ExprStmt : Stmt { public Expr E = null!; }
public class IfStmt : Stmt { public List<(Expr Cond, List<Stmt> Body)> Branches = new(); public List<Stmt> Otherwise = new(); }
public class WhileStmt : Stmt { public Expr Cond = null!; public List<Stmt> Body = new(); }
public class ForStmt : Stmt { public string Var = ""; public Expr Iter = null!; public List<Stmt> Body = new(); }
public class RepeatStmt : Stmt { public Expr Count = null!; public List<Stmt> Body = new(); }
public class FunctionStmt : Stmt { public string Name = ""; public List<string> Params = new(); public List<Stmt> Body = new(); }
public class ReturnStmt : Stmt { public Expr? Value; }
public class MatchStmt : Stmt { public Expr Subject = null!; public List<(Expr Pattern, List<Stmt> Body)> Arms = new(); public List<Stmt> Otherwise = new(); }
public class BreakStmt : Stmt { }
public class ContinueStmt : Stmt { }
public class ImportStmt : Stmt { public Expr Path = null!; public string? Namespace; }

public class NumberExpr : Expr { public double Value; }
public class StringExpr : Expr { public List<object> Parts = new(); }
public class BoolExpr : Expr { public bool Value; }
public class NothingExpr : Expr { }
public class IdentExpr : Expr { public string Name = ""; }
public class BinaryExpr : Expr { public Expr Left = null!; public string Op = ""; public Expr Right = null!; }
public class UnaryExpr : Expr { public string Op = ""; public Expr Operand = null!; }
public class CallExpr : Expr { public Expr Callee = null!; public List<Expr> Args = new(); }
public class IndexExpr : Expr { public Expr Target = null!; public Expr Index = null!; }
public class MemberExpr : Expr { public Expr Target = null!; public string Name = ""; }
public class ListExpr : Expr { public List<Expr> Items = new(); }
public class MapExpr : Expr { public List<(Expr Key, Expr Value)> Pairs = new(); }
public class FnExpr : Expr { public List<string> Params = new(); public List<Stmt> Body = new(); }
public class RangeExpr : Expr { public Expr Start = null!; public Expr End = null!; }

// ============================================================================
//  PARSER
// ============================================================================
public class Parser {
    readonly List<Token> t;
    int p;
    public Parser(List<Token> tokens) { t = tokens; }

    Token Peek(int o = 0) => p + o < t.Count ? t[p + o] : t[^1];
    Token Next() => t[p++];
    bool Is(T type) => Peek().type == type;
    bool Match(params T[] types) { if (types.Contains(Peek().type)) { p++; return true; } return false; }
    Token Expect(T type, string what) {
        if (Is(type)) return Next();
        throw new ProseError($"Expected {what}, found '{Peek().text}'", Peek().line);
    }

    void ExpectEol(string after) {
        if (!Is(T.Newline) && !Is(T.EOF) && !Is(T.Dedent)) {
            throw new ProseError($"Unexpected '{Peek().text}' after {after} — expected end of line", Peek().line);
        }
    }

    public List<Stmt> ParseProgram() {
        var stmts = new List<Stmt>();
        SkipNewlines();
        while (!Is(T.EOF)) { stmts.Add(ParseStatement()); SkipNewlines(); }
        return stmts;
    }

    public Expr ParseExpressionOnly() {
        var expr = ParseExpr();
        if (!Is(T.EOF))
            throw new ProseError($"Unexpected '{Peek().text}' after expression", Peek().line);
        return expr;
    }

    void SkipNewlines() { while (Is(T.Newline) || Is(T.Indent) || Is(T.Dedent)) Next(); }

    List<Stmt> ParseBlock() {
        var stmts = new List<Stmt>();
        while (!Is(T.Dedent) && !Is(T.EOF)) { if (Match(T.Newline)) continue; stmts.Add(ParseStatement()); }
        return stmts;
    }

    List<Stmt> ParseBody() {
        Expect(T.Colon, "':'");
        Expect(T.Newline, "newline after ':'");
        Expect(T.Indent, "an indented block");
        var body = ParseBlock();
        Expect(T.Dedent, "end of block");
        return body;
    }

    Stmt ParseStatement() {
        var tok = Peek();
        if (Is(T.Ident) && Peek().text == "import") return ParseImport();
        if (Is(T.Let)) return ParseLet();
        if (Is(T.If)) return ParseIf();
        if (Is(T.While)) return ParseWhile();
        if (Is(T.For)) return ParseFor();
        if (Is(T.Repeat)) return ParseRepeat();
        if (Is(T.Function) && Peek(1).type == T.Ident) return ParseFunction();
        if (Is(T.Return)) return ParseReturn();
        if (Is(T.Match)) return ParseMatch();
        if (Is(T.Say) || Is(T.Print) || Is(T.Write)) return ParseSay();
        if (Match(T.Break)) { ExpectEol("'break'"); return new BreakStmt { Line = tok.line }; }
        if (Match(T.Continue)) { ExpectEol("'continue'"); return new ContinueStmt { Line = tok.line }; }

        var expr = ParseExpr();
        if (Match(T.Assign)) {
            var value = ParseExpr();
            ExpectEol("assignment");
            return new AssignStmt { Target = expr, Value = value, Line = tok.line };
        }
        if (Is(T.PlusEq) || Is(T.MinusEq) || Is(T.StarEq) || Is(T.SlashEq) || Is(T.PercentEq)) {
            var op = Next().text.Substring(0, 1);
            var value = ParseExpr();
            ExpectEol("compound assignment");
            return new CompoundStmt { Target = expr, Op = op, Value = value, Line = tok.line };
        }
        ExpectEol("expression");
        return new ExprStmt { E = expr, Line = tok.line };
    }

    Stmt ParseImport() {
        var tok = Next();
        var path = ParseExpr();
        string? moduleNamespace = null;
        if (Is(T.Ident) && Peek().text == "as") {
            Next();
            moduleNamespace = Expect(T.Ident, "namespace name after 'as'").text;
        }
        ExpectEol("'import'");
        return new ImportStmt { Path = path, Namespace = moduleNamespace, Line = tok.line };
    }

    Stmt ParseLet() {
        var tok = Next();
        var name = Expect(T.Ident, "variable name").text;
        Expect(T.Assign, "'=' after variable name");
        var value = ParseExpr();
        ExpectEol("'let' declaration");
        return new LetStmt { Name = name, Value = value, Line = tok.line };
    }

    Stmt ParseIf() {
        var tok = Next();
        var stmt = new IfStmt { Line = tok.line };
        var cond = ParseExpr();
        var body = ParseBody();
        stmt.Branches.Add((cond, body));

        while (Is(T.Otherwise) || Is(T.Else)) {
            Next();
            if (Match(T.If)) {
                var c = ParseExpr();
                var b = ParseBody();
                stmt.Branches.Add((c, b));
            } else {
                stmt.Otherwise = ParseBody();
                break;
            }
        }
        return stmt;
    }

    Stmt ParseWhile() {
        var tok = Next();
        var cond = ParseExpr();
        var body = ParseBody();
        return new WhileStmt { Cond = cond, Body = body, Line = tok.line };
    }

    Stmt ParseFor() {
        var tok = Next();
        if (Is(T.Ident) && Peek().text == "each") Next();
        var varName = Expect(T.Ident, "variable name").text;
        Expect(T.In, "'in' after loop variable");
        var iter = ParseExpr();
        var body = ParseBody();
        return new ForStmt { Var = varName, Iter = iter, Body = body, Line = tok.line };
    }

    Stmt ParseRepeat() {
        var tok = Next();
        var count = ParseExpr();
        Expect(T.Times, "'times' after repeat count");
        var body = ParseBody();
        return new RepeatStmt { Count = count, Body = body, Line = tok.line };
    }

    Stmt ParseFunction() {
        var tok = Next();
        var name = Next().text;
        Expect(T.LParen, "'(' after function name");
        var ps = new List<string>();
        while (!Is(T.RParen) && !Is(T.EOF)) {
            ps.Add(Expect(T.Ident, "parameter name").text);
            if (!Match(T.Comma)) break;
        }
        Expect(T.RParen, "')'");
        var body = ParseBody();
        return new FunctionStmt { Name = name, Params = ps, Body = body, Line = tok.line };
    }

    Stmt ParseReturn() {
        var tok = Next();
        Expr? value = null;
        if (!Is(T.Newline) && !Is(T.EOF) && !Is(T.Dedent)) value = ParseExpr();
        ExpectEol("'return'");
        return new ReturnStmt { Value = value, Line = tok.line };
    }

    Stmt ParseMatch() {
        var tok = Next();
        var subject = ParseExpr();
        Expect(T.Colon, "':' after match value");
        Expect(T.Newline, "newline");
        Expect(T.Indent, "an indented block of when-cases");
        var stmt = new MatchStmt { Subject = subject, Line = tok.line };

        while (!Is(T.Dedent) && !Is(T.EOF)) {
            if (Match(T.When)) {
                var pat = ParseExpr();
                var body = ParseBody();
                stmt.Arms.Add((pat, body));
            } else if (Match(T.Otherwise) || Match(T.Else)) {
                stmt.Otherwise = ParseBody();
                break;
            } else throw new ProseError($"Expected 'when' or 'otherwise' in match block", Peek().line);
        }
        Expect(T.Dedent, "end of match");
        return stmt;
    }

    Stmt ParseSay() {
        var tok = Next();
        var values = new List<Expr>();
        if (!Is(T.Newline) && !Is(T.EOF) && !Is(T.Dedent)) {
            values.Add(ParseExpr());
            while (Match(T.Comma)) values.Add(ParseExpr());
        }
        ExpectEol("'say' statement");
        return new SayStmt { Values = values, Newline = tok.type != T.Write, Line = tok.line };
    }

    // ---------- Expressions ----------
    public Expr ParseExpr() => ParseOr();

    Expr ParseOr() {
        var left = ParseAnd();
        while (Match(T.Or)) left = new BinaryExpr { Left = left, Op = "or", Right = ParseAnd(), Line = left.Line };
        return left;
    }

    Expr ParseAnd() {
        var left = ParseNot();
        while (Match(T.And)) left = new BinaryExpr { Left = left, Op = "and", Right = ParseNot(), Line = left.Line };
        return left;
    }

    Expr ParseNot() {
        if (Is(T.Not)) {
            var tok = Next();
            return new UnaryExpr { Op = "not", Operand = ParseNot(), Line = tok.line };
        }
        return ParseComparison();
    }

    Expr ParseComparison() {
        var left = ParseRange();
        while (true) {
            if (Match(T.Is)) {
                if (Match(T.Not)) left = new BinaryExpr { Left = left, Op = "!=", Right = ParseRange(), Line = left.Line };
                else left = new BinaryExpr { Left = left, Op = "==", Right = ParseRange(), Line = left.Line };
            } else if (Match(T.NotEqual)) {
                left = new BinaryExpr { Left = left, Op = "!=", Right = ParseRange(), Line = left.Line };
            } else if (Match(T.Lt)) left = new BinaryExpr { Left = left, Op = "<", Right = ParseRange(), Line = left.Line };
            else if (Match(T.Gt)) left = new BinaryExpr { Left = left, Op = ">", Right = ParseRange(), Line = left.Line };
            else if (Match(T.Le)) left = new BinaryExpr { Left = left, Op = "<=", Right = ParseRange(), Line = left.Line };
            else if (Match(T.Ge)) left = new BinaryExpr { Left = left, Op = ">=", Right = ParseRange(), Line = left.Line };
            else if (Match(T.Not)) {
                Expect(T.In, "'in' after 'not'");
                left = new BinaryExpr { Left = left, Op = "not in", Right = ParseRange(), Line = left.Line };
            }
            else if (Match(T.In)) left = new BinaryExpr { Left = left, Op = "in", Right = ParseRange(), Line = left.Line };
            else break;
        }
        return left;
    }

    Expr ParseRange() {
        var left = ParseAdd();
        if (Match(T.To)) return new RangeExpr { Start = left, End = ParseAdd(), Line = left.Line };
        return left;
    }

    Expr ParseAdd() {
        var left = ParseMul();
        while (true) {
            if (Match(T.Plus)) left = new BinaryExpr { Left = left, Op = "+", Right = ParseMul(), Line = left.Line };
            else if (Match(T.Minus)) left = new BinaryExpr { Left = left, Op = "-", Right = ParseMul(), Line = left.Line };
            else break;
        }
        return left;
    }

    Expr ParseMul() {
        var left = ParseUnary();
        while (true) {
            if (Match(T.Star)) left = new BinaryExpr { Left = left, Op = "*", Right = ParseUnary(), Line = left.Line };
            else if (Match(T.Slash)) left = new BinaryExpr { Left = left, Op = "/", Right = ParseUnary(), Line = left.Line };
            else if (Match(T.Percent)) left = new BinaryExpr { Left = left, Op = "%", Right = ParseUnary(), Line = left.Line };
            else break;
        }
        return left;
    }

    Expr ParseUnary() {
        if (Is(T.Minus)) {
            var tok = Next();
            return new UnaryExpr { Op = "-", Operand = ParseUnary(), Line = tok.line };
        }
        return ParsePostfix();
    }

    Expr ParsePostfix() {
        var e = ParsePrimary();
        while (true) {
            if (Match(T.LParen)) {
                var args = new List<Expr>();
                if (!Is(T.RParen)) { args.Add(ParseExpr()); while (Match(T.Comma)) args.Add(ParseExpr()); }
                Expect(T.RParen, "')'");
                e = new CallExpr { Callee = e, Args = args, Line = e.Line };
            } else if (Match(T.LBracket)) {
                var idx = ParseExpr();
                Expect(T.RBracket, "']'");
                e = new IndexExpr { Target = e, Index = idx, Line = e.Line };
            } else if (Match(T.Dot)) {
                var name = Expect(T.Ident, "property name").text;
                e = new MemberExpr { Target = e, Name = name, Line = e.Line };
            } else break;
        }
        return e;
    }

    Expr ParsePrimary() {
        var tok = Peek();
        switch (tok.type) {
            case T.Number: Next(); return new NumberExpr { Value = (double)tok.value!, Line = tok.line };
            case T.String: Next(); return MakeStringExpr((List<object>)tok.value!, tok.line);
            case T.True: Next(); return new BoolExpr { Value = true, Line = tok.line };
            case T.False: Next(); return new BoolExpr { Value = false, Line = tok.line };
            case T.Nothing: Next(); return new NothingExpr { Line = tok.line };
            case T.Ident: Next(); return new IdentExpr { Name = tok.text, Line = tok.line };
            case T.LParen: Next(); var e = ParseExpr(); Expect(T.RParen, "')'"); return e;
            case T.LBracket: return ParseList();
            case T.LBrace: return ParseMap();
            case T.Function: return ParseFnLiteral();
            default: throw new ProseError($"Unexpected '{tok.text}'", tok.line);
        }
    }

    Expr ParseList() {
        var tok = Next();
        var list = new ListExpr { Line = tok.line };
        while (!Is(T.RBracket) && !Is(T.EOF)) {
            list.Items.Add(ParseExpr());
            if (!Match(T.Comma)) break;
        }
        Expect(T.RBracket, "']'");
        return list;
    }

    Expr ParseMap() {
        var tok = Next();
        var map = new MapExpr { Line = tok.line };
        while (!Is(T.RBrace) && !Is(T.EOF)) {
            var k = ParseExpr();
            Expect(T.Colon, "':'");
            map.Pairs.Add((k, ParseExpr()));
            if (!Match(T.Comma)) break;
        }
        Expect(T.RBrace, "'}'");
        return map;
    }

    Expr ParseFnLiteral() {
        var tok = Next();
        Expect(T.LParen, "'(' after 'function'");
        var ps = new List<string>();
        while (!Is(T.RParen) && !Is(T.EOF)) {
            ps.Add(Expect(T.Ident, "parameter name").text);
            if (!Match(T.Comma)) break;
        }
        Expect(T.RParen, "')'");
        var body = ParseBody();
        return new FnExpr { Params = ps, Body = body, Line = tok.line };
    }

    Expr MakeStringExpr(List<object> parts, int line) {
        if (parts.Count == 1 && parts[0] is string s) return new StringExpr { Parts = new List<object> { s }, Line = line };
        var expr = new StringExpr { Line = line };
        foreach (var part in parts) {
            if (part is RawInterp ri) {
                var inner = new Parser(new Lexer(ri.Source).Scan()).ParseExpressionOnly();
                expr.Parts.Add(inner);
            } else expr.Parts.Add(part);
        }
        return expr;
    }
}

// ============================================================================
//  VALUES
// ============================================================================
public abstract class Value {
    public abstract string TypeName { get; }
    public virtual bool Truthy => true;
    public virtual string Text => ToString() ?? "";
    public override string ToString() => Text;
}

public class NumberVal : Value {
    public double V; public NumberVal(double v) { V = v; }
    public override string TypeName => "number";
    public override bool Truthy => V != 0;
    public override string Text => (V == Math.Floor(V) && Math.Abs(V) < 1e15) ? ((long)V).ToString() : V.ToString(CultureInfo.InvariantCulture);
}

public class StringVal : Value {
    public string V; public StringVal(string v) { V = v; }
    public override string TypeName => "string";
    public override bool Truthy => V.Length > 0;
    public override string Text => V;
}

public class BoolVal : Value {
    public bool V; public BoolVal(bool v) { V = v; }
    public override string TypeName => "boolean";
    public override bool Truthy => V;
    public override string Text => V ? "true" : "false";
}

public class NothingVal : Value {
    public static readonly NothingVal I = new();
    public override string TypeName => "nothing";
    public override bool Truthy => false;
    public override string Text => "nothing";
}

public class ListVal : Value {
    public List<Value> Items; public ListVal(List<Value> items) { Items = items; }
    public override string TypeName => "list";
    public override bool Truthy => Items.Count > 0;
    public override string Text => "[" + string.Join(", ", Items.Select(Render)) + "]";
    static string Render(Value v) => v is StringVal s ? $"\"{s.V}\"" : v.Text;
}

public class RangeVal : Value {
    public int Start;
    public int End;
    public RangeVal(int start, int end) { Start = start; End = end; }
    public long Length => Math.Abs((long)End - Start) + 1;
    public override string TypeName => "range";
    public override string Text => $"{Start} to {End}";
    public IEnumerable<Value> Values() {
        long step = Start <= End ? 1 : -1;
        for (long value = Start; ; value += step) {
            yield return new NumberVal(value);
            if (value == End) yield break;
        }
    }
}

public class MapVal : Value {
    public Dictionary<string, Value> Items; public MapVal(Dictionary<string, Value> items) { Items = items; }
    public override string TypeName => "map";
    public override bool Truthy => Items.Count > 0;
    public override string Text => "{" + string.Join(", ", Items.Select(kv => $"{kv.Key}: {(kv.Value is StringVal s ? $"\"{s.V}\"" : kv.Value.Text)}")) + "}";
}

public class FnVal : Value {
    public FnExpr? Fn; public List<Stmt>? Body; public List<string>? Params; public Environment Env = null!;
    public string? Name;
    public override string TypeName => "function";
    public override string Text => $"<function{(Name != null ? " " + Name : "")}>";
}

public class BuiltinVal : Value {
    public string Name; public Func<List<Value>, Value> Fn;
    public BuiltinVal(string name, Func<List<Value>, Value> fn) { Name = name; Fn = fn; }
    public override string TypeName => "builtin";
    public override string Text => $"<builtin {Name}>";
}

// ============================================================================
//  ENVIRONMENT (lexical scope — renamed conceptually; do not confuse with System.Environment)
// ============================================================================
public class Environment {
    readonly Dictionary<string, Value> vars = new();
    readonly Environment? parent;
    public Environment(Environment? p = null) { parent = p; }
    public IEnumerable<KeyValuePair<string, Value>> LocalValues => vars;

    public void Define(string name, Value v) => vars[name] = v;

    public void Assign(string name, Value v) {
        if (vars.ContainsKey(name)) { vars[name] = v; return; }
        if (parent != null) { parent.Assign(name, v); return; }
        throw new ProseError($"Variable '{name}' is not defined");
    }

    public Value Get(string name) {
        if (vars.TryGetValue(name, out var v)) return v;
        if (parent != null) return parent.Get(name);
        throw new ProseError($"Variable '{name}' is not defined");
    }

    public bool Has(string name) => vars.ContainsKey(name) || (parent != null && parent.Has(name));
}

// ============================================================================
//  SIGNALS
// ============================================================================
public class ReturnSignal : Exception {
    public Value V; public int Line;
    public ReturnSignal(Value v, int line = 0) { V = v; Line = line; }
}
public class BreakSignal : Exception {
    public int Line;
    public BreakSignal(int line) { Line = line; }
}
public class ContinueSignal : Exception {
    public int Line;
    public ContinueSignal(int line) { Line = line; }
}
public class ExitSignal : Exception {
    public int Code;
    public ExitSignal(int code) { Code = code; }
}

// ============================================================================
//  INTERPRETER
// ============================================================================
public class Interpreter {
    public Environment Global = new();
    readonly HashSet<string> moduleStack;
    public readonly Dictionary<int, Process> ChildProcesses = new();
    public string ScriptPath { get; }
    public Interpreter(IEnumerable<string>? scriptArgs = null, string? scriptPath = null, HashSet<string>? sharedModuleStack = null) {
        ScriptPath = scriptPath ?? "";
        moduleStack = sharedModuleStack ?? new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (sharedModuleStack == null && !string.IsNullOrEmpty(ScriptPath))
            moduleStack.Add(Path.GetFullPath(ScriptPath));
        Builtins.Install(this);
        Global.Define("args", new ListVal((scriptArgs ?? Array.Empty<string>()).Select(x => (Value)new StringVal(x)).ToList()));
        Global.Define("script_path", new StringVal(ScriptPath));
    }

    public void Run(List<Stmt> program) {
        try {
            foreach (var s in program) Exec(s, Global);
        } catch (BreakSignal b) {
            throw new ProseError("'break' can only be used inside a loop", b.Line);
        } catch (ContinueSignal c) {
            throw new ProseError("'continue' can only be used inside a loop", c.Line);
        } catch (ReturnSignal r) {
            throw new ProseError("'return' can only be used inside a function", r.Line);
        }
    }

    Value Exec(Stmt s, Environment env) {
        switch (s) {
            case LetStmt l: env.Define(l.Name, Eval(l.Value, env)); return NothingVal.I;
            case AssignStmt a: { var v = Eval(a.Value, env); Assign(a.Target, v, env); return v; }
            case CompoundStmt c: {
                var current = Eval(c.Target, env);
                var right = Eval(c.Value, env);
                var result = c.Op == "+" ? Add(current, right, c.Line) : Arithmetic(c.Op, current, right, c.Line);
                Assign(c.Target, result, env);
                return result;
            }
            case SayStmt say: {
                var text = string.Join("", say.Values.Select(v => Eval(v, env).Text));
                Console.Write(say.Newline ? text + "\n" : text);
                return NothingVal.I;
            }
            case ExprStmt e: return Eval(e.E, env);
            case IfStmt i: {
                foreach (var (cond, body) in i.Branches)
                    if (Eval(cond, env).Truthy) { ExecBlock(body, env); return NothingVal.I; }
                ExecBlock(i.Otherwise, env);
                return NothingVal.I;
            }
            case WhileStmt w: {
                while (Eval(w.Cond, env).Truthy) {
                    try { ExecBlock(w.Body, env); }
                    catch (BreakSignal) { break; }
                    catch (ContinueSignal) { }
                }
                return NothingVal.I;
            }
            case ForStmt f: {
                var iter = Eval(f.Iter, env);
                foreach (var item in Iterate(iter, f.Line)) {
                    env.Define(f.Var, item);
                    try { foreach (var st in f.Body) Exec(st, env); }
                    catch (BreakSignal) { return NothingVal.I; }
                    catch (ContinueSignal) { }
                }
                return NothingVal.I;
            }
            case RepeatStmt r: {
                int n = Eval(r.Count, env).AsInteger(r.Line);
                if (n < 0) throw new ProseError("Repeat count cannot be negative", r.Line);
                for (int i = 0; i < n; i++) {
                    try { ExecBlock(r.Body, env); }
                    catch (BreakSignal) { break; }
                    catch (ContinueSignal) { }
                }
                return NothingVal.I;
            }
            case FunctionStmt fn: {
                env.Define(fn.Name, new FnVal { Body = fn.Body, Params = fn.Params, Env = env, Name = fn.Name });
                return NothingVal.I;
            }
            case ImportStmt import: {
                var requestedPath = Eval(import.Path, env) as StringVal
                    ?? throw new ProseError("import: module path must be a string", import.Line);
                var baseDirectory = string.IsNullOrEmpty(ScriptPath)
                    ? Directory.GetCurrentDirectory()
                    : Path.GetDirectoryName(Path.GetFullPath(ScriptPath))!;
                var fullPath = Path.GetFullPath(Path.IsPathRooted(requestedPath.V)
                    ? requestedPath.V
                    : Path.Combine(baseDirectory, requestedPath.V));
                if (!File.Exists(fullPath)) throw new FileNotFoundException($"Module not found: {fullPath}", fullPath);
                if (!moduleStack.Add(fullPath))
                    throw new ProseError($"Circular module import detected: {fullPath}", import.Line);
                try {
                    var module = new Interpreter(scriptPath: fullPath, sharedModuleStack: moduleStack);
                    var statements = new Parser(new Lexer(File.ReadAllText(fullPath)).Scan()).ParseProgram();
                    module.Run(statements);
                    var exports = module.Global.LocalValues
                        .Where(entry => entry.Key != "args" && entry.Key != "script_path" && entry.Value is not BuiltinVal)
                        .ToDictionary(entry => entry.Key, entry => entry.Value);
                    if (import.Namespace != null) env.Define(import.Namespace, new MapVal(exports));
                    else foreach (var export in exports) env.Define(export.Key, export.Value);
                } finally {
                    moduleStack.Remove(fullPath);
                }
                return NothingVal.I;
            }
            case ReturnStmt ret: throw new ReturnSignal(ret.Value == null ? NothingVal.I : Eval(ret.Value, env), ret.Line);
            case MatchStmt m: {
                var subject = Eval(m.Subject, env);
                foreach (var (pat, body) in m.Arms) {
                    if (Matches(pat, subject, env)) { ExecBlock(body, env); return NothingVal.I; }
                }
                ExecBlock(m.Otherwise, env);
                return NothingVal.I;
            }
            case BreakStmt: throw new BreakSignal(s.Line);
            case ContinueStmt: throw new ContinueSignal(s.Line);
        }
        throw new ProseError("Unknown statement", s.Line);
    }

    void ExecBlock(List<Stmt> body, Environment env) {
        foreach (var s in body) Exec(s, env);
    }

    IEnumerable<Value> Iterate(Value v, int line) => v switch {
        ListVal l => l.Items.ToList(),
        RangeVal r => r.Values(),
        StringVal s => s.V.Select(c => (Value)new StringVal(c.ToString())).ToList(),
        MapVal m => m.Items.Keys.Select(k => (Value)new StringVal(k)).ToList(),
        _ => throw new ProseError($"Cannot iterate over {v.TypeName}", line),
    };

    bool Matches(Expr pattern, Value subject, Environment env) {
        if (pattern is RangeExpr r) {
            var start = Eval(r.Start, env).AsNumber(r.Line);
            var end = Eval(r.End, env).AsNumber(r.Line);
            if (subject is NumberVal n) {
                return start <= end ? n.V >= start && n.V <= end : n.V >= end && n.V <= start;
            }
            return false;
        }
        return ValuesEqual(Eval(pattern, env), subject);
    }

    public Value Eval(Expr expr, Environment env) {
        switch (expr) {
            case NumberExpr n: return new NumberVal(n.Value);
            case StringExpr s: {
                var sb = new StringBuilder();
                foreach (var part in s.Parts) {
                    if (part is string str) sb.Append(str);
                    else if (part is Expr e) sb.Append(Eval(e, env).Text);
                }
                return new StringVal(sb.ToString());
            }
            case BoolExpr b: return new BoolVal(b.Value);
            case NothingExpr: return NothingVal.I;
            case IdentExpr id: return env.Get(id.Name);
            case BinaryExpr bin: return EvalBinary(bin, env);
            case UnaryExpr u: {
                var v = Eval(u.Operand, env);
                return u.Op switch {
                    "-" => new NumberVal(-v.AsNumber(u.Line)),
                    "not" => new BoolVal(!v.Truthy),
                    _ => throw new ProseError($"Unknown unary operator '{u.Op}'", u.Line),
                };
            }
            case CallExpr c: {
                var callee = Eval(c.Callee, env);
                var args = c.Args.Select(a => Eval(a, env)).ToList();
                return CallValue(callee, args, c.Line);
            }
            case IndexExpr ix: return EvalIndex(ix, env);
            case MemberExpr m: return EvalMember(m, env);
            case ListExpr le: return new ListVal(le.Items.Select(i => Eval(i, env)).ToList());
            case MapExpr me: {
                var d = new Dictionary<string, Value>();
                foreach (var (k, v) in me.Pairs) d[Eval(k, env).Text] = Eval(v, env);
                return new MapVal(d);
            }
            case FnExpr fn: return new FnVal { Body = fn.Body, Params = fn.Params, Env = env };
            case RangeExpr r: {
                int start = Eval(r.Start, env).AsInteger(r.Line);
                int end = Eval(r.End, env).AsInteger(r.Line);
                return new RangeVal(start, end);
            }
        }
        throw new ProseError("Unknown expression", expr.Line);
    }

    Value EvalBinary(BinaryExpr bin, Environment env) {
        if (bin.Op == "and") { var l = Eval(bin.Left, env); return l.Truthy ? Eval(bin.Right, env) : l; }
        if (bin.Op == "or") { var l = Eval(bin.Left, env); return l.Truthy ? l : Eval(bin.Right, env); }

        var left = Eval(bin.Left, env);
        var right = Eval(bin.Right, env);

        return bin.Op switch {
            "+" => Add(left, right, bin.Line),
            "-" => Arithmetic("-", left, right, bin.Line),
            "*" => Arithmetic("*", left, right, bin.Line),
            "/" => Arithmetic("/", left, right, bin.Line),
            "%" => Arithmetic("%", left, right, bin.Line),
            "==" => new BoolVal(ValuesEqual(left, right)),
            "!=" => new BoolVal(!ValuesEqual(left, right)),
            "in" => new BoolVal(ContainsValue(right, left, bin.Line)),
            "not in" => new BoolVal(!ContainsValue(right, left, bin.Line)),
            "<" => new BoolVal(Compare(left, right, bin.Line) < 0),
            ">" => new BoolVal(Compare(left, right, bin.Line) > 0),
            "<=" => new BoolVal(Compare(left, right, bin.Line) <= 0),
            ">=" => new BoolVal(Compare(left, right, bin.Line) >= 0),
            _ => throw new ProseError($"Unknown operator '{bin.Op}'", bin.Line),
        };
    }

    static bool ContainsValue(Value container, Value item, int line) => container switch {
        ListVal list => list.Items.Any(value => ValuesEqual(value, item)),
        RangeVal range when item is NumberVal number && double.IsInteger(number.V) =>
            number.V >= Math.Min(range.Start, range.End) && number.V <= Math.Max(range.Start, range.End),
        StringVal text when item is StringVal needle => text.V.Contains(needle.V, StringComparison.Ordinal),
        MapVal map => map.Items.ContainsKey(item.Text),
        _ => throw new ProseError($"Cannot search in a {container.TypeName}", line),
    };

    static Value Add(Value l, Value r, int line) {
        if (l is StringVal || r is StringVal) return new StringVal(l.Text + r.Text);
        if (l is ListVal ll && r is ListVal rl) return new ListVal(ll.Items.Concat(rl.Items).ToList());
        if (l is NumberVal && r is NumberVal) return new NumberVal(l.AsNumber(line) + r.AsNumber(line));
        throw new ProseError($"Cannot add {l.TypeName} and {r.TypeName}", line);
    }

    static Value Arithmetic(string op, Value l, Value r, int line) {
        var a = l.AsNumber(line);
        var b = r.AsNumber(line);
        if ((op == "/" || op == "%") && b == 0)
            throw new ProseError("Cannot divide by zero", line);
        var result = op switch {
            "+" => a + b,
            "-" => a - b,
            "*" => a * b,
            "/" => a / b,
            "%" => a % b,
            _ => throw new ProseError($"Unknown operator '{op}'", line),
        };
        if (!double.IsFinite(result)) throw new ProseError("Numeric result is not finite", line);
        return new NumberVal(result);
    }

    static int Compare(Value l, Value r, int line) {
        if (l is StringVal ls && r is StringVal rs) return string.CompareOrdinal(ls.V, rs.V);
        return l.AsNumber(line).CompareTo(r.AsNumber(line));
    }

    public static bool ValuesEqual(Value a, Value b) {
        if (a is NumberVal an && b is NumberVal bn) return an.V == bn.V;
        if (a is StringVal asv && b is StringVal bsv) return asv.V == bsv.V;
        if (a is BoolVal ab && b is BoolVal bb) return ab.V == bb.V;
        if (a is NothingVal && b is NothingVal) return true;
        if (a is RangeVal ar && b is RangeVal br) return ar.Start == br.Start && ar.End == br.End;
        if (a is ListVal al && b is ListVal bl) {
            if (al.Items.Count != bl.Items.Count) return false;
            for (int i = 0; i < al.Items.Count; i++)
                if (!ValuesEqual(al.Items[i], bl.Items[i])) return false;
            return true;
        }
        if (a is MapVal am && b is MapVal bm) {
            if (am.Items.Count != bm.Items.Count) return false;
            foreach (var kv in am.Items) {
                if (!bm.Items.TryGetValue(kv.Key, out var bv)) return false;
                if (!ValuesEqual(kv.Value, bv)) return false;
            }
            return true;
        }
        return false;
    }

    public Value CallValue(Value callee, List<Value> args, int line) {
        if (callee is BuiltinVal b) return b.Fn(args);
        if (callee is FnVal f) {
            var ps = f.Params ?? f.Fn?.Params ?? new();
            if (args.Count != ps.Count) throw new ProseError($"Expected {ps.Count} arguments, got {args.Count}", line);
            var callEnv = new Environment(f.Env);
            for (int i = 0; i < ps.Count; i++) callEnv.Define(ps[i], args[i]);
            var body = f.Body ?? f.Fn?.Body ?? new();
            try { foreach (var s in body) Exec(s, callEnv); }
            catch (ReturnSignal rs) { return rs.V; }
            catch (BreakSignal bs) { throw new ProseError("'break' can only be used inside a loop", bs.Line); }
            catch (ContinueSignal cs) { throw new ProseError("'continue' can only be used inside a loop", cs.Line); }
            return NothingVal.I;
        }
        throw new ProseError($"Cannot call a {callee.TypeName}", line);
    }

    Value EvalIndex(IndexExpr ix, Environment env) {
        var target = Eval(ix.Target, env);
        var index = Eval(ix.Index, env);
        if (target is ListVal l) {
            int i = index.AsInteger(ix.Line);
            if (i < 0) i += l.Items.Count;
            if (i < 0 || i >= l.Items.Count) throw new ProseError($"Index {i} out of range (list has {l.Items.Count} items)", ix.Line);
            return l.Items[i];
        }
        if (target is StringVal s) {
            int i = index.AsInteger(ix.Line);
            if (i < 0) i += s.V.Length;
            if (i < 0 || i >= s.V.Length) throw new ProseError($"Index {i} out of range (string has {s.V.Length} characters)", ix.Line);
            return new StringVal(s.V[i].ToString());
        }
        if (target is RangeVal range) {
            long i = index.AsInteger(ix.Line);
            if (i < 0) i += range.Length;
            if (i < 0 || i >= range.Length) throw new ProseError($"Index {i} out of range (range has {range.Length} items)", ix.Line);
            return new NumberVal(range.Start + (range.Start <= range.End ? i : -i));
        }
        if (target is MapVal m && m.Items.TryGetValue(index.Text, out var v)) return v;
        if (target is MapVal) return NothingVal.I;
        throw new ProseError($"Cannot index a {target.TypeName}", ix.Line);
    }

    Value EvalMember(MemberExpr m, Environment env) {
        var target = Eval(m.Target, env);
        if (target is MapVal map && map.Items.TryGetValue(m.Name, out var v)) return v;
        if (target is MapVal) return NothingVal.I;
        if (target is StringVal s) return m.Name switch {
            "length" => new NumberVal(s.V.Length),
            _ => throw new ProseError($"Unknown string property '{m.Name}'", m.Line),
        };
        if (target is ListVal l) return m.Name switch {
            "length" => new NumberVal(l.Items.Count),
            _ => throw new ProseError($"Unknown list property '{m.Name}'", m.Line),
        };
        if (target is RangeVal r) return m.Name switch {
            "length" => new NumberVal(r.Length),
            _ => throw new ProseError($"Unknown range property '{m.Name}'", m.Line),
        };
        throw new ProseError($"Cannot access '{m.Name}' on {target.TypeName}", m.Line);
    }

    void Assign(Expr target, Value value, Environment env) {
        switch (target) {
            case IdentExpr id: env.Assign(id.Name, value); return;
            case IndexExpr ix: {
                var t = Eval(ix.Target, env);
                var i = Eval(ix.Index, env);
                if (t is ListVal l) {
                    int idx = i.AsInteger(ix.Line);
                    if (idx < 0) idx += l.Items.Count;
                    if (idx < 0 || idx >= l.Items.Count) throw new ProseError($"Index {idx} out of range", ix.Line);
                    l.Items[idx] = value;
                    return;
                }
                if (t is MapVal m) { m.Items[i.Text] = value; return; }
                throw new ProseError($"Cannot assign to index of {t.TypeName}", ix.Line);
            }
            case MemberExpr m: {
                var t = Eval(m.Target, env);
                if (t is MapVal mv) { mv.Items[m.Name] = value; return; }
                throw new ProseError($"Cannot assign to property of {t.TypeName}", m.Line);
            }
            default: throw new ProseError("Invalid assignment target", target.Line);
        }
    }
}

public static class ValueExtensions {
    public static double AsNumber(this Value v, int line) => v switch {
        NumberVal n when double.IsFinite(n.V) => n.V,
        StringVal s when double.TryParse(s.V, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) && double.IsFinite(d) => d,
        BoolVal b => b.V ? 1 : 0,
        _ => throw new ProseError($"Expected a finite number, got {v.TypeName}", line),
    };

    public static int AsInteger(this Value v, int line) {
        var number = v.AsNumber(line);
        if (number != Math.Truncate(number) || number < int.MinValue || number > int.MaxValue)
            throw new ProseError($"Expected a whole number in the 32-bit range, got {v.Text}", line);
        return (int)number;
    }
}

// ============================================================================
//  BUILTINS
// ============================================================================
public static class Builtins {
    static void Arity(List<Value> a, int n, string fn) {
        if (a.Count != n)
            throw new ProseError($"{fn} expects {n} argument{(n == 1 ? "" : "s")}, got {a.Count}");
    }
    static void AtLeast(List<Value> a, int n, string fn) {
        if (a.Count < n)
            throw new ProseError($"{fn} expects at least {n} argument{(n == 1 ? "" : "s")}, got {a.Count}");
    }
    static StringVal Str(List<Value> a, int i, string fn) =>
        a[i] as StringVal ?? throw new ProseError($"{fn}: argument {i + 1} must be a string, got {a[i].TypeName}");
    static ListVal Lst(List<Value> a, int i, string fn) =>
        a[i] as ListVal ?? throw new ProseError($"{fn}: argument {i + 1} must be a list, got {a[i].TypeName}");
    static MapVal Mp(List<Value> a, int i, string fn) =>
        a[i] as MapVal ?? throw new ProseError($"{fn}: argument {i + 1} must be a map, got {a[i].TypeName}");
    static bool Bool(List<Value> a, int i, string fn) =>
        a[i] is BoolVal b ? b.V : throw new ProseError($"{fn}: argument {i + 1} must be a boolean, got {a[i].TypeName}");
    static double Num(List<Value> a, int i, string fn) =>
        a[i] is NumberVal n ? n.V : throw new ProseError($"{fn}: argument {i + 1} must be a number, got {a[i].TypeName}");

    public static void Install(Interpreter interp) {
        var g = interp.Global;
        void B(string name, Func<List<Value>, Value> fn) => g.Define(name, new BuiltinVal(name, fn));
        Value N(double d) => double.IsFinite(d)
            ? new NumberVal(d)
            : throw new ProseError("Numeric result is not finite");
        Value S(string s) => new StringVal(s);

        B("length", a => { Arity(a, 1, "length"); return a[0] switch {
            StringVal s => N(s.V.Length), ListVal l => N(l.Items.Count), RangeVal r => N(r.Length), MapVal m => N(m.Items.Count),
            _ => throw new ProseError($"length: expected a string, list, or map, got {a[0].TypeName}") }; });
        B("type",    a => { Arity(a, 1, "type");    return S(a[0].TypeName); });
        B("string",  a => { Arity(a, 1, "string");  return S(a[0].Text); });
        B("number",  a => { Arity(a, 1, "number");
            if (a[0] is NumberVal n) return n;
            if (a[0] is StringVal s && double.TryParse(s.V, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) && double.IsFinite(d)) return N(d);
            throw new ProseError($"number: cannot convert {a[0].TypeName} '{a[0].Text}' to a number"); });
        B("boolean", a => { Arity(a, 1, "boolean"); return new BoolVal(a[0].Truthy); });
        B("assert", a => {
            if (a.Count < 1 || a.Count > 2) throw new ProseError($"assert expects 1 or 2 arguments, got {a.Count}");
            if (!a[0].Truthy) throw new ProseError(a.Count == 2 ? $"Assertion failed: {a[1].Text}" : "Assertion failed");
            return NothingVal.I;
        });
        B("read_line", a => { Arity(a, 0, "read_line"); return S(Console.ReadLine() ?? ""); });
        B("error", a => { AtLeast(a, 1, "error"); throw new ProseError(a[0].Text); });
        B("exit", a => {
            if (a.Count > 1) throw new ProseError($"exit expects 0 or 1 arguments, got {a.Count}");
            throw new ExitSignal(a.Count == 0 ? 0 : a[0].AsInteger(0));
        });

        B("upper",       a => { Arity(a, 1, "upper");       return S(Str(a, 0, "upper").V.ToUpperInvariant()); });
        B("lower",       a => { Arity(a, 1, "lower");       return S(Str(a, 0, "lower").V.ToLowerInvariant()); });
        B("trim",        a => { Arity(a, 1, "trim");        return S(Str(a, 0, "trim").V.Trim()); });
        B("split",       a => { Arity(a, 2, "split");       return new ListVal(Str(a, 0, "split").V.Split(Str(a, 1, "split").V).Select(S).ToList()); });
        B("join",        a => { Arity(a, 2, "join");        return S(string.Join(Str(a, 1, "join").V, Lst(a, 0, "join").Items.Select(x => x.Text))); });
        B("replace",     a => { Arity(a, 3, "replace");     return S(Str(a, 0, "replace").V.Replace(Str(a, 1, "replace").V, Str(a, 2, "replace").V)); });
        B("starts_with", a => { Arity(a, 2, "starts_with"); return new BoolVal(Str(a, 0, "starts_with").V.StartsWith(Str(a, 1, "starts_with").V, StringComparison.Ordinal)); });
        B("ends_with",   a => { Arity(a, 2, "ends_with");   return new BoolVal(Str(a, 0, "ends_with").V.EndsWith(Str(a, 1, "ends_with").V, StringComparison.Ordinal)); });
        B("contains", a => { Arity(a, 2, "contains"); return a[0] switch {
            StringVal s => new BoolVal(a[1] is StringVal needle && s.V.Contains(needle.V, StringComparison.Ordinal)),
            ListVal   l => new BoolVal(l.Items.Any(x => Interpreter.ValuesEqual(x, a[1]))),
            RangeVal  r => new BoolVal(a[1] is NumberVal n && double.IsInteger(n.V) && n.V >= Math.Min(r.Start, r.End) && n.V <= Math.Max(r.Start, r.End)),
            MapVal    m => new BoolVal(m.Items.ContainsKey(a[1].Text)),
            _ => throw new ProseError($"contains: expected a string, list, or map, got {a[0].TypeName}") }; });

        B("push",   a => { Arity(a, 2, "push");  Lst(a, 0, "push").Items.Add(a[1]); return a[0]; });
        B("pop",    a => { Arity(a, 1, "pop");   var l = Lst(a, 0, "pop").Items;  if (l.Count == 0) return NothingVal.I; var v = l[^1]; l.RemoveAt(l.Count - 1); return v; });
        B("first",  a => { Arity(a, 1, "first"); var l = Lst(a, 0, "first").Items; return l.Count > 0 ? l[0] : NothingVal.I; });
        B("last",   a => { Arity(a, 1, "last");  var l = Lst(a, 0, "last").Items;  return l.Count > 0 ? l[^1] : NothingVal.I; });
        B("keys",   a => { Arity(a, 1, "keys");   return new ListVal(Mp(a, 0, "keys").Items.Keys.Select(S).ToList()); });
        B("values", a => { Arity(a, 1, "values"); return new ListVal(Mp(a, 0, "values").Items.Values.ToList()); });

        B("map",    a => { Arity(a, 2, "map");    return new ListVal(Lst(a, 0, "map").Items.Select(x => interp.CallValue(a[1], new() { x }, 0)).ToList()); });
        B("filter", a => { Arity(a, 2, "filter"); return new ListVal(Lst(a, 0, "filter").Items.Where(x => interp.CallValue(a[1], new() { x }, 0).Truthy).ToList()); });
        B("reduce", a => { Arity(a, 3, "reduce"); var acc = a[1]; foreach (var x in Lst(a, 0, "reduce").Items) acc = interp.CallValue(a[2], new() { acc, x }, 0); return acc; });
        B("any",    a => { Arity(a, 2, "any");    return new BoolVal(Lst(a, 0, "any").Items.Any(x => interp.CallValue(a[1], new() { x }, 0).Truthy)); });
        B("all",    a => { Arity(a, 2, "all");    return new BoolVal(Lst(a, 0, "all").Items.All(x => interp.CallValue(a[1], new() { x }, 0).Truthy)); });

        B("abs",   a => { Arity(a, 1, "abs");   return N(Math.Abs(Num(a, 0, "abs"))); });
        B("sqrt",  a => { Arity(a, 1, "sqrt");  return N(Math.Sqrt(Num(a, 0, "sqrt"))); });
        B("pow",   a => { Arity(a, 2, "pow");   return N(Math.Pow(Num(a, 0, "pow"), Num(a, 1, "pow"))); });
        B("min",   a => { Arity(a, 2, "min");   return N(Math.Min(Num(a, 0, "min"), Num(a, 1, "min"))); });
        B("max",   a => { Arity(a, 2, "max");   return N(Math.Max(Num(a, 0, "max"), Num(a, 1, "max"))); });
        B("floor", a => { Arity(a, 1, "floor"); return N(Math.Floor(Num(a, 0, "floor"))); });
        B("ceil",  a => { Arity(a, 1, "ceil");  return N(Math.Ceiling(Num(a, 0, "ceil"))); });
        B("round", a => { Arity(a, 1, "round"); return N(Math.Round(Num(a, 0, "round"))); });
        var rng = new Random();
        B("random", a => {
            if (a.Count == 0) return N(rng.NextDouble());
            if (a.Count == 1) {
                int max = a[0].AsInteger(0);
                if (max <= 0) throw new ProseError("random: upper bound must be greater than zero");
                return N(rng.Next(max));
            }
            if (a.Count == 2) {
                int min = a[0].AsInteger(0);
                int max = a[1].AsInteger(0);
                if (min >= max) throw new ProseError("random: lower bound must be less than upper bound");
                return N(rng.Next(min, max));
            }
            throw new ProseError($"random expects 0, 1, or 2 arguments, got {a.Count}");
        });

        B("now",         a => { Arity(a, 0, "now");         return S(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")); });
        B("sleep", a => {
            Arity(a, 1, "sleep");
            var seconds = Num(a, 0, "sleep");
            if (!double.IsFinite(seconds) || seconds < 0 || seconds > int.MaxValue / 1000d)
                throw new ProseError("sleep: duration must be between zero and approximately 24 days");
            System.Threading.Thread.Sleep((int)(seconds * 1000));
            return NothingVal.I;
        });
        B("read_file",   a => { Arity(a, 1, "read_file");   return S(File.ReadAllText(Str(a, 0, "read_file").V)); });
        B("read_lines",  a => { Arity(a, 1, "read_lines");  return new ListVal(File.ReadAllLines(Str(a, 0, "read_lines").V).Select(S).ToList()); });
        B("write_file",  a => { Arity(a, 2, "write_file");  File.WriteAllText(Str(a, 0, "write_file").V, a[1].Text); return NothingVal.I; });
        B("append_file", a => { Arity(a, 2, "append_file"); File.AppendAllText(Str(a, 0, "append_file").V, a[1].Text); return NothingVal.I; });
        B("write_lines", a => { Arity(a, 2, "write_lines"); File.WriteAllLines(Str(a, 0, "write_lines").V, Lst(a, 1, "write_lines").Items.Select(x => x.Text)); return NothingVal.I; });
        B("file_exists", a => { Arity(a, 1, "file_exists"); return new BoolVal(File.Exists(Str(a, 0, "file_exists").V)); });
        B("directory_exists", a => { Arity(a, 1, "directory_exists"); return new BoolVal(Directory.Exists(Str(a, 0, "directory_exists").V)); });
        B("create_directory", a => { Arity(a, 1, "create_directory"); Directory.CreateDirectory(Str(a, 0, "create_directory").V); return NothingVal.I; });
        B("delete_file", a => { Arity(a, 1, "delete_file"); File.Delete(Str(a, 0, "delete_file").V); return NothingVal.I; });
        B("delete_directory", a => {
            if (a.Count < 1 || a.Count > 2) throw new ProseError("delete_directory expects 1 or 2 arguments");
            Directory.Delete(Str(a, 0, "delete_directory").V, a.Count == 2 && Bool(a, 1, "delete_directory"));
            return NothingVal.I;
        });
        B("copy_file", a => {
            if (a.Count < 2 || a.Count > 3) throw new ProseError("copy_file expects 2 or 3 arguments");
            File.Copy(Str(a, 0, "copy_file").V, Str(a, 1, "copy_file").V, a.Count == 3 && Bool(a, 2, "copy_file"));
            return NothingVal.I;
        });
        B("move_file", a => { Arity(a, 2, "move_file"); File.Move(Str(a, 0, "move_file").V, Str(a, 1, "move_file").V); return NothingVal.I; });
        B("move_directory", a => { Arity(a, 2, "move_directory"); Directory.Move(Str(a, 0, "move_directory").V, Str(a, 1, "move_directory").V); return NothingVal.I; });
        B("list_files", a => {
            if (a.Count < 1 || a.Count > 3) throw new ProseError("list_files expects 1 to 3 arguments");
            var pattern = a.Count == 2 ? Str(a, 1, "list_files").V : "*";
            if (a.Count == 3) pattern = Str(a, 1, "list_files").V;
            var recursive = a.Count == 3 && Bool(a, 2, "list_files");
            var search = recursive ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly;
            return new ListVal(Directory.GetFiles(Str(a, 0, "list_files").V, pattern, search).OrderBy(path => path, StringComparer.OrdinalIgnoreCase).Select(S).ToList());
        });
        B("list_directories", a => {
            if (a.Count < 1 || a.Count > 3) throw new ProseError("list_directories expects 1 to 3 arguments");
            var pattern = a.Count == 2 ? Str(a, 1, "list_directories").V : "*";
            if (a.Count == 3) pattern = Str(a, 1, "list_directories").V;
            var recursive = a.Count == 3 && Bool(a, 2, "list_directories");
            var search = recursive ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly;
            return new ListVal(Directory.GetDirectories(Str(a, 0, "list_directories").V, pattern, search).OrderBy(path => path, StringComparer.OrdinalIgnoreCase).Select(S).ToList());
        });
        B("find_files", a => {
            if (a.Count < 1 || a.Count > 2) throw new ProseError("find_files expects 1 or 2 arguments");
            var directory = Str(a, 0, "find_files").V;
            var pattern = a.Count == 2 ? Str(a, 1, "find_files").V : "*";
            return new ListVal(Directory.GetFiles(directory, pattern, SearchOption.AllDirectories)
                .OrderBy(path => path, StringComparer.OrdinalIgnoreCase).Select(S).ToList());
        });
        B("find_directories", a => {
            if (a.Count < 1 || a.Count > 2) throw new ProseError("find_directories expects 1 or 2 arguments");
            var directory = Str(a, 0, "find_directories").V;
            var pattern = a.Count == 2 ? Str(a, 1, "find_directories").V : "*";
            return new ListVal(Directory.GetDirectories(directory, pattern, SearchOption.AllDirectories)
                .OrderBy(path => path, StringComparer.OrdinalIgnoreCase).Select(S).ToList());
        });
        B("file_info", a => {
            Arity(a, 1, "file_info");
            var info = new FileInfo(Str(a, 0, "file_info").V);
            info.Refresh();
            if (!info.Exists) throw new FileNotFoundException($"File not found: {info.FullName}", info.FullName);
            return new MapVal(new Dictionary<string, Value> {
                ["name"] = S(info.Name), ["full_path"] = S(info.FullName), ["extension"] = S(info.Extension),
                ["size"] = N(info.Length), ["created_utc"] = S(info.CreationTimeUtc.ToString("O")),
                ["modified_utc"] = S(info.LastWriteTimeUtc.ToString("O")), ["accessed_utc"] = S(info.LastAccessTimeUtc.ToString("O")),
                ["is_read_only"] = new BoolVal(info.IsReadOnly),
            });
        });
        B("directory_info", a => {
            Arity(a, 1, "directory_info");
            var info = new DirectoryInfo(Str(a, 0, "directory_info").V);
            info.Refresh();
            if (!info.Exists) throw new DirectoryNotFoundException($"Directory not found: {info.FullName}");
            return new MapVal(new Dictionary<string, Value> {
                ["name"] = S(info.Name), ["full_path"] = S(info.FullName),
                ["created_utc"] = S(info.CreationTimeUtc.ToString("O")),
                ["modified_utc"] = S(info.LastWriteTimeUtc.ToString("O")),
            });
        });
        B("watch_directory", a => {
            Arity(a, 2, "watch_directory");
            var directory = Str(a, 0, "watch_directory").V;
            var seconds = Num(a, 1, "watch_directory");
            if (!double.IsFinite(seconds) || seconds < 0 || seconds > int.MaxValue / 1000d)
                throw new ProseError("watch_directory: duration must be between zero and approximately 24 days");
            var events = new ConcurrentQueue<(string Type, string Path)>();
            var errors = new ConcurrentQueue<Exception>();
            using var watcher = new FileSystemWatcher(directory) {
                IncludeSubdirectories = true,
                NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite |
                    NotifyFilters.CreationTime | NotifyFilters.Size,
            };
            watcher.Created += (_, e) => events.Enqueue(("created", e.FullPath));
            watcher.Changed += (_, e) => events.Enqueue(("modified", e.FullPath));
            watcher.Deleted += (_, e) => events.Enqueue(("deleted", e.FullPath));
            watcher.Error += (_, e) => errors.Enqueue(e.GetException());
            watcher.EnableRaisingEvents = true;
            Thread.Sleep((int)(seconds * 1000));
            if (errors.TryDequeue(out var watchError))
                throw new ProseError($"watch_directory: {watchError.Message}");
            return new ListVal(events.Select(item => (Value)new MapVal(new Dictionary<string, Value> {
                ["type"] = S(item.Type), ["path"] = S(item.Path),
            })).ToList());
        });
        B("current_directory", a => { Arity(a, 0, "current_directory"); return S(Directory.GetCurrentDirectory()); });
        B("change_directory", a => { Arity(a, 1, "change_directory"); Directory.SetCurrentDirectory(Str(a, 0, "change_directory").V); return NothingVal.I; });
        B("path_join", a => {
            AtLeast(a, 1, "path_join");
            var parts = a.Select((value, index) => value is StringVal path
                ? path.V
                : throw new ProseError($"path_join: argument {index + 1} must be a string, got {value.TypeName}")).ToArray();
            return S(Path.Combine(parts));
        });
        B("path_absolute", a => { Arity(a, 1, "path_absolute"); return S(Path.GetFullPath(Str(a, 0, "path_absolute").V)); });
        B("path_parent", a => { Arity(a, 1, "path_parent"); return S(Path.GetDirectoryName(Path.GetFullPath(Str(a, 0, "path_parent").V)) ?? ""); });
        B("path_name", a => { Arity(a, 1, "path_name"); return S(Path.GetFileName(Str(a, 0, "path_name").V)); });
        B("path_extension", a => { Arity(a, 1, "path_extension"); return S(Path.GetExtension(Str(a, 0, "path_extension").V)); });
        B("get_env", a => {
            Arity(a, 1, "get_env");
            var value = System.Environment.GetEnvironmentVariable(Str(a, 0, "get_env").V);
            return value == null ? NothingVal.I : S(value);
        });
        B("set_env", a => { Arity(a, 2, "set_env"); System.Environment.SetEnvironmentVariable(Str(a, 0, "set_env").V, a[1] is NothingVal ? null : a[1].Text); return NothingVal.I; });
        B("run_process", a => {
            if (a.Count < 2 || a.Count > 3) throw new ProseError("run_process expects an executable, an argument list, and an optional working directory");
            var executable = Str(a, 0, "run_process").V;
            var arguments = Lst(a, 1, "run_process").Items;
            var startInfo = new ProcessStartInfo {
                FileName = executable,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
            };
            foreach (var argument in arguments) startInfo.ArgumentList.Add(argument.Text);
            if (a.Count == 3) startInfo.WorkingDirectory = Str(a, 2, "run_process").V;
            using var process = Process.Start(startInfo) ?? throw new ProseError($"Could not start process '{executable}'");
            var stdout = process.StandardOutput.ReadToEndAsync();
            var stderr = process.StandardError.ReadToEndAsync();
            process.WaitForExit();
            return new MapVal(new Dictionary<string, Value> {
                ["stdout"] = S(stdout.GetAwaiter().GetResult()),
                ["stderr"] = S(stderr.GetAwaiter().GetResult()),
                ["exit_code"] = N(process.ExitCode),
            });
        });
        B("process_id", a => { Arity(a, 0, "process_id"); return N(Process.GetCurrentProcess().Id); });
        B("start_process", a => {
            if (a.Count < 2 || a.Count > 3) throw new ProseError("start_process expects an executable, an argument list, and an optional working directory");
            var startInfo = new ProcessStartInfo {
                FileName = Str(a, 0, "start_process").V,
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            foreach (var argument in Lst(a, 1, "start_process").Items) startInfo.ArgumentList.Add(argument.Text);
            if (a.Count == 3) startInfo.WorkingDirectory = Str(a, 2, "start_process").V;
            var process = Process.Start(startInfo)
                ?? throw new ProseError($"Could not start process '{startInfo.FileName}'");
            interp.ChildProcesses.Add(process.Id, process);
            return N(process.Id);
        });
        B("wait_process", a => {
            Arity(a, 1, "wait_process");
            var pid = a[0].AsInteger(0);
            if (!interp.ChildProcesses.TryGetValue(pid, out var process))
                throw new ProseError($"wait_process: process {pid} was not started by this Prose interpreter");
            process.WaitForExit();
            var exitCode = process.ExitCode;
            interp.ChildProcesses.Remove(pid);
            process.Dispose();
            return N(exitCode);
        });
        B("terminate_process", a => {
            if (a.Count < 1 || a.Count > 2) throw new ProseError("terminate_process expects a process ID and an optional force boolean");
            var pid = a[0].AsInteger(0);
            if (!interp.ChildProcesses.TryGetValue(pid, out var process))
                throw new ProseError($"terminate_process: process {pid} was not started by this Prose interpreter");
            var force = a.Count == 2 && Bool(a, 1, "terminate_process");
            if (process.HasExited) return new BoolVal(false);
            try {
                process.Kill(force);
                return new BoolVal(true);
            } catch (InvalidOperationException) {
                if (process.HasExited) return new BoolVal(false);
                throw;
            }
        });
        B("parse_json", a => { Arity(a, 1, "parse_json"); return ParseJson(Str(a, 0, "parse_json").V); });
        B("read_json", a => { Arity(a, 1, "read_json"); return ParseJson(File.ReadAllText(Str(a, 0, "read_json").V)); });
        B("write_json", a => {
            if (a.Count < 2 || a.Count > 3) throw new ProseError("write_json expects a path, a value, and an optional pretty boolean");
            var pretty = a.Count == 3 && Bool(a, 2, "write_json");
            File.WriteAllText(Str(a, 0, "write_json").V, SerializeJson(a[1], pretty));
            return NothingVal.I;
        });
        B("to_json", a => {
            if (a.Count < 1 || a.Count > 2) throw new ProseError("to_json expects a value and an optional pretty boolean");
            var pretty = a.Count == 2 && Bool(a, 1, "to_json");
            return S(SerializeJson(a[0], pretty));
        });
    }

    static Value ParseJson(string json) {
        using var document = JsonDocument.Parse(json);
        return FromJson(document.RootElement);
    }

    static Value FromJson(JsonElement element) => element.ValueKind switch {
        JsonValueKind.Null => NothingVal.I,
        JsonValueKind.True => new BoolVal(true),
        JsonValueKind.False => new BoolVal(false),
        JsonValueKind.String => new StringVal(element.GetString()!),
        JsonValueKind.Number => JsonNumber(element.GetDouble()),
        JsonValueKind.Array => new ListVal(element.EnumerateArray().Select(FromJson).ToList()),
        JsonValueKind.Object => JsonObject(element),
        _ => throw new ProseError($"Unsupported JSON value: {element.ValueKind}"),
    };

    static Value JsonNumber(double number) => double.IsFinite(number)
        ? new NumberVal(number)
        : throw new ProseError("JSON number is outside the supported finite range");

    static Value JsonObject(JsonElement element) {
        var properties = new Dictionary<string, Value>();
        foreach (var property in element.EnumerateObject())
            properties[property.Name] = FromJson(property.Value);
        return new MapVal(properties);
    }

    static string SerializeJson(Value value, bool pretty) {
        object? Convert(Value item) => item switch {
            NothingVal => null,
            BoolVal boolean => boolean.V,
            NumberVal number when double.IsFinite(number.V) => number.V,
            NumberVal => throw new ProseError("JSON numbers must be finite"),
            StringVal text => text.V,
            ListVal list => list.Items.Select(Convert).ToList(),
            MapVal map => map.Items.ToDictionary(pair => pair.Key, pair => Convert(pair.Value)),
            _ => throw new ProseError($"Cannot serialize a {item.TypeName} as JSON"),
        };
        return JsonSerializer.Serialize(Convert(value), new JsonSerializerOptions { WriteIndented = pretty });
    }
}

// ============================================================================
//  CLI + REPL
// ============================================================================
public static class Program {
    public static int Main(string[] args) {
        if (args.Length == 0) {
            PrintUsage();
            return 0;
        }

        var command = args[0].ToLowerInvariant();
        if (command is "help" or "--help" or "-h") {
            PrintUsage();
            return 0;
        }
        if (command is "version" or "--version" or "-v") {
            Console.WriteLine($"Prose {typeof(Program).Assembly.GetName().Version?.ToString(3) ?? "unknown"}");
            return 0;
        }
        if (command == "repl") {
            return Repl();
        }
        if (command is "run" or "check") {
            if (args.Length < 2) {
                Console.Error.WriteLine($"The '{command}' command requires a script path.");
                PrintUsage();
                return 2;
            }
            return RunFile(args[1], args.Skip(2).ToArray(), command == "check");
        }
        if (command.StartsWith("-", StringComparison.Ordinal)) {
            Console.Error.WriteLine($"Unknown option: {args[0]}");
            PrintUsage();
            return 2;
        }
        return RunFile(args[0], args.Skip(1).ToArray(), false);
    }

    static int RunFile(string path, string[] scriptArgs, bool checkOnly) {
        try {
            var fullPath = Path.GetFullPath(path);
            var stmts = new Parser(new Lexer(File.ReadAllText(fullPath)).Scan()).ParseProgram();
            if (!checkOnly) new Interpreter(scriptArgs, fullPath).Run(stmts);
            return 0;
        } catch (ExitSignal e) {
            return e.Code;
        } catch (ProseError e) {
            Console.Error.WriteLine($"Prose error: {e}");
            return 1;
        } catch (FileNotFoundException) {
            Console.Error.WriteLine($"File not found: {path}");
            return 1;
        } catch (Exception e) {
            Console.Error.WriteLine($"Runtime error: {e.Message}");
            return 1;
        }
    }

    static void PrintUsage() {
        Console.WriteLine("Prose - a beginner-friendly scripting language");
        Console.WriteLine();
        Console.WriteLine("Usage:");
        Console.WriteLine("  prose <script.prose> [arguments...]  Run a script");
        Console.WriteLine("  prose run <script.prose> [arguments...]");
        Console.WriteLine("  prose check <script.prose>           Check syntax without running");
        Console.WriteLine("  prose repl                           Start the interactive REPL");
        Console.WriteLine("  prose --help                         Show this help");
        Console.WriteLine("  prose --version                      Show version");
        Console.WriteLine();
        Console.WriteLine("Scripts use indentation for blocks. Example:");
        Console.WriteLine("  let name = \"world\"");
        Console.WriteLine("  say \"Hello, {name}!\"");
        Console.WriteLine();
        Console.WriteLine("Built-ins cover file, directory, path, environment, and process operations,");
        Console.WriteLine("plus collections, math/string helpers, map, filter, split, and join.");
        Console.WriteLine("Script arguments are available in the 'args' list; the script path is 'script_path'.");
    }

    static int Repl() {
        Console.WriteLine("Prose REPL  ·  press Enter twice to finish a block, 'exit' to quit");
        var interp = new Interpreter();
        var buffer = new StringBuilder();
        bool inBlock = false;

        while (true) {
            Console.Write(inBlock ? "  ... " : "prose> ");
            var line = Console.ReadLine();
            if (line == null || line.Trim() == "exit") return 0;

            if (!inBlock && string.IsNullOrWhiteSpace(line)) continue;

            bool endOfBlock = inBlock && string.IsNullOrWhiteSpace(line);

            if (!endOfBlock) {
                buffer.AppendLine(line);
                if (line.TrimEnd().EndsWith(":")) { inBlock = true; continue; }
                if (inBlock) continue;
            }

            try {
                var stmts = new Parser(new Lexer(buffer.ToString()).Scan()).ParseProgram();
                if (stmts.Count == 1 && stmts[0] is ExprStmt e) {
                    var v = interp.Eval(e.E, interp.Global);
                    if (v is not NothingVal) Console.WriteLine(v.Text);
                } else {
                    interp.Run(stmts);
                }
            } catch (ExitSignal e) {
                return e.Code;
            } catch (ProseError e) {
                Console.WriteLine($"! {e}");
            } catch (Exception e) {
                Console.WriteLine($"! {e.Message}");
            }

            buffer.Clear();
            inBlock = false;
        }
    }
}