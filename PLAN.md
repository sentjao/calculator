# Development Plan

## Goal
A calculator that evaluates arithmetic expressions with the four basic operations
(add, subtract, multiply, divide), operator precedence and parentheses, with tests,
built with an AI assistant (Claude Code). A shared library with a WPF desktop client.

## How we work
- **Developer:** sets direction, makes the decisions, reviews every step.
- **AI (Claude Code):** writes the code and tests, builds, runs the tests, reports results.
- Work goes in small steps: prompt → code and tests → build and test run → review →
  fixes if needed → commit and push.
- A step is done when the build has 0 warnings, all tests pass, the developer has
  reviewed it, and it's pushed to `main` (one commit per step, no branches).
- Every exchange is recorded word for word in `transcript.md`, committed with each step.

## Structure
| Project | Output | Target | Purpose |
|---|---|---|---|
| `calculator` | `calculator.dll` | `net10.0` | Tokenizer, parser, evaluation, result formatting |
| `calculator-gui` | `calculator-gui.exe` | `net10.0-windows` | WPF client |
| `calculator-tests` | `calculator-tests.dll` | `net10.0` | Tests for the library |
| `calculator-gui-tests` | `calculator-gui-tests.dll` | `net10.0-windows` | Tests for the GUI ViewModel |

## Algorithm: recursive descent
The library evaluates an expression string in two stages.

1. **Tokenizer:** cuts the string into tokens: numbers, `+ - * /`, `(`, `)` and an end marker.
2. **Evaluator** (`ExpressionEvaluator`): a parser with one function per grammar rule. Each
   function consumes tokens and returns a `decimal`, so the expression is evaluated while
   it's parsed.

```
expression = term { ("+" | "-") term }
term       = unary { ("*" | "/") unary }
unary      = ("+" | "-") unary | primary
primary    = number | "(" expression ")"
```

- **Precedence** comes from the layering: each rule takes its operands from the rule below,
  so `*` and `/` are done before `+` and `-`. Parentheses restart at `expression`.
- **Left-to-right associativity** comes from the loops: `8-3-2` is `3`, `8/4/2` is `1`.
- **Unary signs** are allowed at the start, after an operator and before a group:
  `+9-5`, `5*-3`, `2--3`, `-(2+3)`.
- After `expression` returns, the next token must be the end marker; anything left over
  is an error.

Shunting-yard was considered and not chosen: unary signs need special handling and precise
error messages are harder. Ready-made evaluators (`DataTable.Compute`, expression libraries)
are ruled out, since building the parser is the point of the task.

## Rules and errors
- **Numbers:** digits with at most one decimal point; `.2` and `5.` are valid, `1.2.3`
  is an error ("Invalid number '1.2.3'", reported at the number's start). The decimal point
  is always `.`, independent of the Windows language settings. No exponents.
- **Characters:** only digits, `.`, `+ - * /`, `(` and `)`. Anything else, including a
  space, is an error (input comes only from the GUI buttons).
- **Errors inside the library** throw the internal `ParserException`, which carries the
  position of the problem: syntax errors (dangling operator, missing number, unbalanced
  parentheses, leftover input, invalid number), division by zero (including when the
  divisor is the result of a group: `5/(2-2)`), and overflow (a result too large for
  `decimal` or a number too large to read). Where .NET throws first (`FormatException` and
  `OverflowException` from `decimal.Parse`, `OverflowException` from arithmetic), the
  original is wrapped as the inner exception.
- **The client sees only `ClientException`:** `Evaluate` catches every exception, logs the
  original (the exception object, never just its message), and throws a `ClientException`
  holding only the message for the user and the position. Unexpected errors (bugs, a null
  expression) become "An unexpected error occurred." with no position. The client never
  sees internal exceptions, types or messages; a `ClientException`'s own stack trace starts
  at the handler that throws it. A logger that throws is ignored, so it can't replace the
  `ClientException`.
- **Which error is reported:** the whole expression is tokenized before parsing, so an
  invalid character or number is reported even when a syntax error comes earlier
  (`2**3+1..2` reports `1..2`).
- **Nesting:** at most 100 nested parentheses and signs, plus a check of the free stack, so
  deep input is an error, never a stack overflow.
- **Logging:** `Microsoft.Extensions.Logging.Abstractions`. The logger is passed to the
  `ExpressionEvaluator` constructor; no DI container.
- **One evaluator per expression:** `new ExpressionEvaluator(expression, logger).Evaluate()`.
  The result is computed once and cached in a `Lazy<decimal>`: a second call returns the same
  value, or throws the same `ClientException`, without parsing or logging again. This also
  makes the class thread-safe.
- **Number type:** `decimal`, so `0.1 + 0.2` is exactly `0.3`. It keeps 28-29 significant
  digits: a longer fraction is rounded, and a non-zero value too small for `decimal` becomes
  0, so dividing by it is a division by zero (to be explained in the README).
- **Precision:** results are rounded to a configurable number of decimal places, 0 to 20,
  set from the GUI (default 10). Rounding is half away from zero (`0.125` → `0.13` at 2
  places), not .NET's default banker's rounding. Trailing zeros are dropped (`2.30` → `2.3`).
  Rounding and formatting live in the library, so they're tested there.

## GUI
- MVVM. The ViewModel uses no WPF types, so tests run without a window. No UI automation
  tests.
- Buttons append to an expression shown in the display: digits, `.`, `+ - * /`, `(`, `)`.
  Also `=` (evaluate), `C` (clear), `⌫` (delete last character) and a precision setting.
- Errors are shown as a message in the display; the app never crashes on bad input.

## Names
Namespaces `Calculator.Core`, `Calculator.Gui`, `Calculator.Tests`, `Calculator.Gui.Tests`.
No class is named `Calculator`, to avoid clashing with the namespace.

## Platform
.NET 10. The library and its tests run anywhere .NET does; the WPF app and its tests run on
Windows only.

## Steps
0. **Setup (done):** solution, template projects, public GitHub repo.
1. **Core library:** tokenizer, parser, rounding and formatting. Remove the template
   placeholder files and set the namespaces. Tests by area: numbers, precedence,
   associativity, unary signs, parentheses, syntax errors, division by zero, overflow,
   precision and rounding.
2. **WPF app:** `CalculatorViewModel` and a button-grid window bound to it.
   Tests: ViewModel behavior.
3. **README:** what was built; how to build, run and test; how AI was used.
4. **Package:** framework-dependent `dotnet publish` into `dist/`; build the ZIP and check
   it's under 5MB.

## Changes during planning
- **Console client dropped.** A console app takes free text and would have to cope with any
  kind of malformed input. The GUI controls which characters can be entered.
- **"One operation at a time" replaced by full expression parsing** with precedence and
  parentheses, since evaluating real expressions is the point of the assignment.

## Deliverables (one ZIP, ≤ 5MB)
- Source code and tests
- Binaries, including the test DLLs
- `README.md`, `PLAN.md`, `transcript.md`
- Questionnaire PDF (filled in by the developer)
