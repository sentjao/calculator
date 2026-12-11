# Calculator

A desktop calculator for the four basic operations, with tests, built for the AI course exam
(HackerU / CodeWizard) entirely with an AI assistant: Claude Code.

It evaluates whole expressions such as `-(2.5+3)*4/(1-0.2)`, with the usual precedence
(`*` and `/` before `+` and `-`), parentheses and signs. It is written in C# on .NET 10: a
class library that does the calculation and a WPF window that uses it.

![The calculator](docs/calculator.jpg)

## What's in the package

| Path | What it is |
|---|---|
| `src/calculator/` | The library (`calculator.dll`): tokenizer, parser, rounding and formatting |
| `src/calculator-gui/` | The WPF app (`calculator-gui.exe`) |
| `tests/calculator-tests/` | 213 tests for the library (xUnit) |
| `tests/calculator-gui-tests/` | 65 tests for the app's ViewModel (xUnit) |
| `calculator.slnx` | The solution |
| `README.md` | This file |
| `PLAN.md` | The design and the decisions, written before and during the work |
| `REVIEW.md` | Every code review comment, the AI's answer and what was agreed |
| `docs/calculator.jpg` | The screenshot above |
| `transcript.txt` | The full conversation with the AI, word for word, from the first message to the end |
| `שאלון מועמד - שלמה קרול.pdf` | The candidate questionnaire |

**The binaries are a separate download.** Gmail refuses any attachment with `.exe` or `.dll`
files inside, even in a ZIP, so the built app and test DLLs are not in this package. They are
in [calculator-binaries.zip](https://drive.google.com/file/d/1bE4oT0-8HQbK_2pWsymFCImOhK_n9Fke/view?usp=drivesdk) on Google Drive (2.8 MB, anyone with the link can download
it):

| Path in that ZIP | What it is |
|---|---|
| `app/` | The built app, ready to run |
| `tests/` | The built test DLLs with what they need to run (both test projects share one folder) |

## Requirements

- Windows 10 or 11 (WPF is Windows-only; the library and its tests run anywhere .NET runs).
- To run the built app: the [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0).
- To build and test from source: the .NET 10 SDK.

## Run it

From source:

```powershell
dotnet run --project src\calculator-gui
```

Or the built app, without building anything: download and unpack
[calculator-binaries.zip](https://drive.google.com/file/d/1bE4oT0-8HQbK_2pWsymFCImOhK_n9Fke/view?usp=drivesdk), then run

```powershell
calculator-binaries\app\calculator-gui.exe
```

## Test it

From source, all 278 tests:

```powershell
dotnet test calculator.slnx
```

The built test DLLs, from the unpacked `calculator-binaries.zip`:

```powershell
dotnet test calculator-binaries\tests\calculator-tests.dll
dotnet test calculator-binaries\tests\calculator-gui-tests.dll
```

## Using the calculator

- **Buttons or keyboard.** Digits, `.`, `+ - * /`, `(` and `)` add to the expression. `=` or
  Enter evaluates it, `⌫` or Backspace deletes the last character, `C` or Esc starts over.
- **The display** starts at `0`. The large line shows what you type, and after `=`, the
  result; the small line above it shows the expression that was evaluated (`2+3 =`).
- **Continuing after a result.** The result becomes the current value: an operator continues
  from it (`5` then `*` gives `5*`), while a digit, `.` or `(` starts a new calculation. What
  is shown is what is used: at 10 decimal places, `1/3` then `*3` gives `0.9999999999`.
- **Errors** are shown as a message above the expression, and the character where the
  problem is turns red: `2+*3` gives "Expected a number or '(' at position 3." with the `*`
  in red. A red mark after the last character means the expression ended too early. Fix it
  with `⌫`, or start over with `C`. The app never crashes on bad input.
- **Two keys are grayed out when they can never be right:** `.` when the number already has
  one, and `)` when no `(` is open. Every other mistake is reported by the library when you
  press `=`.
- **Decimal places** (0 to 20, default 10) round the shown result, half away from zero
  (`0.125` → `0.13` at 2 places), without trailing zeros. Only the displayed result is
  rounded: at 0 places `3/2` shows `2`, but `3/2*2` shows `3`. Changing the setting
  reformats the result on the screen right away.
- **The look** is the Windows 11 theme, light or dark as Windows is set.
- **Logs** go next to the exe: `logs\calculator-gui-<date>.log`, one file per day, the last 7
  kept. Every failed evaluation is logged with the full original exception, and each line
  names the class that wrote it.

## How it works

### The library (`Calculator.Core`)

**Recursive descent.** The tokenizer cuts the text into numbers, operators, parentheses and
an end marker. The evaluator then has one method per grammar rule and computes the value
while it parses:

```
expression = term { ("+" | "-") term }
term       = unary { ("*" | "/") unary }
unary      = ("+" | "-") unary | primary
primary    = number | "(" expression ")"
```

Precedence comes from the layering of the rules, left-to-right order (`8-3-2` is `3`) from the
loops. Shunting-yard was considered and not chosen: unary signs and precise error positions
are harder with it. Ready-made evaluators such as `DataTable.Compute` were ruled out, since
writing the parser is the point of the task.

**Using it:**

```csharp
var value = new ExpressionEvaluator("2*(3+4)").Evaluate();   // 14, exact
var text = ResultFormatter.Format(value, decimalPlaces: 2);  // "14"
```

One evaluator per expression. The result, or the error, is computed on the first call and
cached, so a second call returns the same value or throws the same exception without
parsing again. The class is thread-safe.

**Errors.** Inside the library, syntax errors, division by zero (also by a group that comes
out as zero, `5/(2-2)`) and overflow throw an internal `ParserException` with the position.
Where .NET throws first (`decimal.Parse`, `decimal` arithmetic), its exception is kept as the
inner exception. `Evaluate` catches everything, logs the original exception, and throws a
`ClientException`, the only exception a caller ever sees: a message ready to show and the
position, with no internal types or details. A bug becomes "An unexpected error occurred."
A failing logger can't break this.

**Logging.** The library uses the `Microsoft.Extensions.Logging` interfaces. Each class gets a
logger of its own type from the static `CalculatorLogging.LoggerFactory` at the moment it
logs, so every line names the class that wrote it, and no class can log under another
class's name. The app sets the factory once at startup; by default nothing is logged. A test
fails if any class keeps a logger in a static field, which would be created before logging
is set up.

**Numbers and limits.**
- `decimal` arithmetic, so `0.1+0.2` is exactly `0.3`. It holds 28-29 significant digits;
  a longer fraction is rounded.
- A non-zero number too small for `decimal` (more than 28 decimal places) reads as 0, so
  dividing by it is reported as division by zero.
- Numbers are digits with at most one `.`; `.5` and `5.` are valid. The decimal point is
  always `.`, whatever the Windows language settings. No exponents and no spaces.
- At most 100 nested parentheses and signs, plus a check of the free stack, so very deep
  input is an error and never a stack overflow.
- When the text has two errors, an invalid character or number is reported before a syntax
  error, because the whole text is tokenized first: `2**3+1..2` reports `1..2`.

### The app (`Calculator.Gui`)

- **MVVM.** All the logic is in `CalculatorViewModel`, which uses no WPF types, so its tests
  run without a window. It uses CommunityToolkit.Mvvm: the `[ObservableProperty]` and
  `[RelayCommand]` attributes generate the change notifications and the commands (a method
  named `Input` becomes `InputCommand`).
- **The window** only binds to the ViewModel. Its code-behind passes typed characters to the
  same commands the buttons use.
- **Theme:** WPF's built-in Windows 11 (Fluent) theme, `ThemeMode="System"`. It is still
  experimental in .NET 10, so its diagnostic WPF0001 is suppressed in the project file.
- **Logs:** Serilog with a daily file, plugged in as `CalculatorLogging.LoggerFactory` in
  `App.OnStartup`. The rest of the app doesn't know about Serilog. Exceptions nobody caught
  are logged, and the user sees "An unexpected error occurred." instead of a crash.

## The tests

- **Library (213):** numbers, precedence, associativity, unary signs, parentheses and syntax
  errors with exact messages and positions, division by zero, overflow, rounding and
  formatting, the tokenizer, error handling and logging (the original exception is logged
  once, the client sees only `ClientException`, a failing logger changes nothing, calls from
  32 threads get one result), deep nesting on a small stack, and other cultures.
- **App (65):** the ViewModel driven through the same commands as the buttons: typing,
  evaluating, continuing after a result, clear and backspace, errors and the highlighted
  position, the two grayed-out keys, precision, and the change notifications the window
  depends on.

## How AI was used

**Tool.** Claude Code in the Claude desktop app, with Claude Opus as the model (Opus 4.8 for
the first five exchanges, then Opus 5.5). For the independent review of step 1, a separate
Claude agent (Fable 5.2) was used. The work ran over three sessions; at the end of each, the
AI wrote a short handoff note for the next one.

**Roles.** The developer set the direction, made every design decision and reviewed every
step. The AI wrote the code, the tests and the documentation, built and tested after every
change, and proposed options with a recommendation. Nothing was committed before the
developer had reviewed it.

**The process**, all of it in `transcript.txt`:
1. **Planning.** The task was discussed before any code was written: the kind of client, the
   algorithm, the error handling. Two early decisions changed the plan: the console client
   was dropped (free text input means coping with any kind of garbage), and "one operation
   at a time" became full expression parsing with precedence and parentheses. The result is
   `PLAN.md`.
2. **Small steps:** setup, library, app, README, package. Each one went prompt → code and
   tests → build and test run → review → fixes → commit and push.
3. **Code review.** The developer reviewed the code like a pull request. Each comment, the
   AI's answer and the agreed change went into `REVIEW.md` (17 comments), and the changes
   were applied in one batch. Some changed the design substantially: merging the parser into
   the evaluator, an internal exception and a client exception with logging at the entry
   point, a disposable nesting scope, one evaluator per expression with a cached result,
   and static per-class loggers instead of an injected logger. Others were style: `var`,
   braces, `string.Empty`, one condition per line.
4. **Independent review.** After the developer's review of the library, a separate AI agent
   reviewed it without changing anything: it ran about 110 expressions, thread-safety and
   culture checks, and 26 deliberate code mutations. It found 1 medium and 4 low bugs, all
   reproduced, among them a failing logger that could replace the client exception, and
   possible stack overflow on small threads. It also proposed improvements and 45 tests. The
   developer decided on each item (R1-R16 in `REVIEW.md`).
5. **Checking the AI's output.** The AI ran the build (0 warnings, with the code style
   enforced in the build) and all tests after every change, and checked its own claims
   against the real behavior: what .NET 10 reports for a malformed number, whether the
   experimental theme API breaks the build, how large each candidate library is, whether a
   guard test really fails when the code is broken on purpose. It also ran the finished app
   and tried it on screen. Mistakes, by the AI or the developer, and their corrections are
   recorded as they happened.

**The record:** `transcript.txt` (every prompt and answer, word for word, with the tool calls
summarized in one line each), `PLAN.md` (the decisions) and `REVIEW.md` (the reviews).
