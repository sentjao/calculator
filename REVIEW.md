# Code Review Notes

Review comments from the developer, with the AI's answer and what was agreed.
Agreed changes are applied together in one batch after the review is finished.

## Step 1: core library

### 1. `ExpressionEvaluator` is redundant
**Comment:** `ExpressionEvaluator` does nothing but check that the expression isn't empty and
call `Parser`. Merge the two into one class, unless there's a reason to keep them apart.

**Answer:** Agreed. The only reason for the split was to keep a small public entry point in
front of an internal parser, and one class can do the same: a public static `Evaluate(string)`
with the parsing methods private.

**Agreed change:**
- Merge `Parser` into `ExpressionEvaluator` and delete `Parser.cs`. Keep the name
  `ExpressionEvaluator`: it returns the value, not a parse tree.
- Keep `Tokenizer` separate: it has its own job (characters → tokens) and its own tests.
- Update `SyntaxErrorTests` to use `ExpressionEvaluator.MaxNesting`.

**Status:** applied

### 2. Use `var` for local variables
**Comment:** Prefer `var` declarations. A matter of taste, but use it consistently.

**Answer:** Agreed. The code mixes styles now: explicit types like `decimal value = ...`,
`Token op = Take()` and `List<Token> tokens = ...`.

**Agreed change:**
- Use `var` for all local variables, in the library and the tests (for example
  `var value = ParseTerm();`, `var i = 0;`, `var seenPoint = false;`).
- Add an `.editorconfig` that sets `var` as the preferred style, so the IDE flags explicit
  types and the GUI code in step 2 follows the same rule.

**Status:** applied

### 3. Simplify the tokenizer: accumulate digits, then flush
**Comment:** Get rid of `ReadNumber`. One loop over the characters: digits and `.` are
appended to a number string; any other character first flushes the pending number into a
number token (and clears the string), then adds its own token. Parse with `decimal.Parse`
and the invariant culture instead of `TryParse`: the standard `FormatException` message
already contains the bad text.

**Answer:** Agreed. Checked in .NET 10: `decimal.Parse("1.2.3", ...)` throws
`FormatException` with the message "The input string '1.2.3' was not in a correct format.",
a lone `.` and `1..2` fail the same way, and `5.` and `.5` parse fine. So the manual
decimal-point counting can go too.

**Agreed change:**
- A `for` loop (not `foreach`), so tokens keep their positions for error messages.
- The pending number is flushed in two places: before any non-number character, and once
  after the loop for a number at the end.
- The flush is a private method of the class, not a local function inside `Tokenize`.
- Parsing uses `decimal.Parse` with `NumberStyles.AllowDecimalPoint` and
  `CultureInfo.InvariantCulture`. The `FormatException` is wrapped in an
  `ExpressionSyntaxException` that keeps the original message and adds the number's
  position, with the original as the inner exception. Same for overflow: the standard
  message ("Value was either too large or too small for a Decimal.") doesn't include the
  number, so our message with the position stays.
- For a malformed number, the error position becomes the number's start (for `1.2.3`,
  position 0 instead of 3, the second dot). Tests updated to match.

- The flush method needs to read the pending text and then clear it, which an `out`
  parameter can't do (it has no incoming value). Decided: a `ref` parameter,
  `private static void FlushNumber(List<Token> tokens, ref string number, int start)`.

**Status:** applied

### 4. `if` body on its own line
**Comment:** Never write a one-line `if`: not `if (number.Length == 0) return;` but

```csharp
if (number.Length == 0)
    return;
```

**Answer:** Agreed.

**Decided:** a single-statement `if` body gets braces, except a `return` statement, which
may stand bare on its own line, as in the example above. So `throw` and assignments keep
their braces:

```csharp
if (expression.Length == 0)
{
    throw new ExpressionSyntaxException("The expression is empty.", 0);
}
```

**Status:** applied

### 5. Don't repeat the position in the message and in the constructor
**Comment:** Calls like
`throw new ExpressionSyntaxException($"A number can't have more than one decimal point (position {i + 1}).", i);`
pass the position twice: once in the text and once as the `Position` property. That's
clumsy. Pass it once, and make the exception show it itself. `ExpressionSyntaxException`
doesn't override `ToString`, so today the position could be lost in logs. Also, logs must
record the exception itself, not `exception.Message`, so inner exceptions and the stack trace
aren't lost.

**Answer:** Agreed. Call sites pass a plain reason, like `"Expected ')'"`, plus the position;
the exception adds the position to its text. Two ways to do that:
- **Override `ToString`**, as suggested: logs show the position, and `Message` stays short.
  The GUI would show "Expected ')'" without a position.
- **Override `Message`**, the way .NET's own `ArgumentException` appends
  "(Parameter 'name')". `ToString` uses `Message`, so logs get the position too, and so does
  the GUI.

**Agreed change:**
- One position argument per call site, no position in the reason text.
- `ExpressionSyntaxException` adds "at position N" (1-based) to its text by itself.
- ~~`DivideByZeroException` and `OverflowException` keep the position in their text.~~
  Replaced by comment 6: both become `ParserException`, which carries `Position`.
- Tests that check message text are updated.

**Open:** override `ToString` or `Message`. Superseded by comment 6: the text the client sees
is written by the entry-point handler, and the original exceptions are logged with the
standard `ToString` (message, inner exceptions, stack trace), never with `Message` alone.

**Status:** applied, together with comment 6

### 6. Internal exception, client exception, logging at the entry point
**Comment:** The client never sees our original exceptions: they could reveal internals,
sensitive data, or a stack trace that helps someone attack the program. Errors are wrapped
where they happen, with the original as the inner exception. The entry point (`Evaluate`,
after the merge) has a handler that catches every kind of exception, expected and unexpected,
logs the original, and throws a `ClientException` with only the message and data we choose
to show. Rename `ExpressionSyntaxException` to `ParserException`, since division by zero
isn't a syntax error. Add a logger; the extra dependency is fine.

**Answer:** Agreed. Division by zero is detected by our own check of the divisor before
dividing, so there's no original `DivideByZeroException`; it's thrown as a
`ParserException` directly. The originals that do occur are `OverflowException` (from
`decimal` arithmetic and from `decimal.Parse`) and `FormatException` (from `decimal.Parse`).

**Agreed change:**
- **`ParserException`** (internal; renamed from `ExpressionSyntaxException`): thrown inside
  the evaluator for syntax errors, division by zero, and as the wrapper for
  `OverflowException` and `FormatException` where they occur (original as
  `InnerException`). Carries `Position`.
- **`ClientException`** (public): the only exception that leaves `Evaluate`. Holds the
  message for the user and `Position` (none for unexpected errors). No inner exception and
  nothing internal, so its `ToString` can't leak details either.
- **Entry-point handler** in `Evaluate`, catching everything, the null-argument check
  included:
  - `ParserException` → log it (with its inner exception), throw `ClientException` with the
    message and position.
  - anything else (a bug) → log it as an error, throw `ClientException("An unexpected error
    occurred.")`.
- **Logger:** `Microsoft.Extensions.Logging.Abstractions` in the library. Logs always get
  the exception object, never `exception.Message`.
- **Tests:** check `ClientException` messages and positions; a small fake logger checks
  that the original exception, with its inner exception, was logged.
- **PLAN.md** "Rules and errors" updated to match.
- Where the GUI's logs go (a file, the debugger output) is decided in step 2.

**Decided:** no DI container (overkill here). `ExpressionEvaluator` becomes an instance
class; the logger is passed to its constructor by hand:
`new ExpressionEvaluator(ILogger<ExpressionEvaluator> logger)`, with an instance method
`Evaluate(string expression)`. Tests pass `NullLogger` or the fake logger.

**Superseded by comment 13 (step 2):** the logger is no longer passed in; each class gets its
own from the static `CalculatorLogging.LoggerFactory`.

**Decided:** the per-call parsing state (the tokens, the current index, the nesting depth)
stays in instance fields. (A private nested class holding the state was considered and not
chosen.)
- `Evaluate` resets all three fields at the start of every call, so nothing left over from
  an earlier call, including one that failed halfway, leaks into the next.
- The class is documented as **not thread-safe**, like `List<T>`: in its XML documentation
  comment (`<remarks>`) and in the README. One instance per thread; the GUI's single UI
  thread uses one instance.
- Tests never share an instance between test classes, since xUnit runs test classes in
  parallel.

**Status:** applied

### 7. Rename `EnterNesting`
**Comment:** `EnterNesting` should be renamed, perhaps to `ValidateNestingDepth`.

**Answer:** Agreed that the name is unclear, but the method does two things: it increments
`_nesting` and then checks the limit. A name that starts with "Validate" suggests a check
with no side effects, so on its own it would hide the increment. Suggested fix: move the
increment out to the call site, so it sits right next to the matching decrement, and the
method only checks:

```csharp
_nestingDepth++;
ValidateNestingDepth(token);
var value = ParseExpression();
_nestingDepth--;
```

Then `ValidateNestingDepth` is an accurate name. Also rename the field `_nesting` to
`_nestingDepth` to match.

**Decided:** yes, as suggested: the increment moves to both call sites (unary sign and
opening parenthesis), the method becomes `ValidateNestingDepth` and only checks, and the
field becomes `_nestingDepth`.

**Status:** replaced by comment 10 (`NestingScope`); the field rename `_nestingDepth` applied

### 8. `left` instead of `value` in the operator loops
**Comment:** Everywhere it's `Apply(op, value, right)`. Use `left, right` instead of
`value, right`.

**Answer:** Agreed. In `ParseExpression` and `ParseTerm` the running result is always the
left operand of the next operator, so `left` describes it better and pairs with `right`.

**Agreed change:** in `ParseExpression` and `ParseTerm`, rename the local `value` to `left`:

```csharp
var left = ParseTerm();
while (Current.Kind is TokenKind.Plus or TokenKind.Minus)
{
    var op = Take();
    var right = ParseTerm();
    left = Apply(op, left, right);
}
return left;
```

`value` stays where it isn't an operand (`ParseUnary`, `ParsePrimary`, `Evaluate`).

**Status:** applied

### 9. Rename `Take`
**Comment:** Would `Take` be easier to understand as `TakeNext`?

**Answer:** The name could be clearer, but `TakeNext` may mislead: `Take()` returns the
*current* token (the one `Current` shows) and then moves the index forward. "Next" can read
as "the token after the current one", which is the opposite. Two options:
- **`Consume()`**: the usual name in hand-written parsers for "take the current token and
  move past it". Reads well both where the result is used (`var op = Consume();`) and where
  it's dropped after a check (`Consume();` after matching `')'`).
- **`TakeCurrent()`**: pairs with the `Current` property and says which token is taken.

Suggested: `Consume()`.

**Decided:** `Consume()`. Rename the method and all 7 calls.

**Status:** applied

### 10. A disposable nesting scope
**Comment:** Instead of `_nestingDepth++; Validate...; DoSomething(); _nestingDepth--;`,
introduce a private class `Nesting : IDisposable` and use it as `using (new Nesting())`, so
the nesting is also visible as nesting in the code.

**Answer:** A good idea. It's an established .NET pattern (`ILogger.BeginScope`,
`TransactionScope`): the constructor enters the scope, `Dispose` leaves it, and the `using`
block shows exactly what runs inside. The increment and decrement can no longer drift apart,
and the decrement also runs if an exception passes through (in our case that doesn't change
the result, since `Evaluate` resets the state on every call, but it's correct by
construction).

Details:
- The scope needs the evaluator instance, to change its private `_nestingDepth`, and the
  token, for the error position: `new NestingScope(this, token)`. A private nested class can
  access the outer class's private fields.
- The constructor increments and checks the limit; `Dispose` decrements.
- Suggested name: `NestingScope`, the usual .NET suffix for this pattern. `Nesting` works too.
- In `ParsePrimary`, the `')'` check moves inside the `using` block, or the value is declared
  before it.
- One small allocation per nesting level. Irrelevant here (the depth is capped), and a
  `struct` would avoid it if it ever mattered.

```csharp
if (Current.Kind == TokenKind.LeftParen)
{
    var openParen = Consume();
    using (new NestingScope(this, openParen))
    {
        var value = ParseExpression();
        ...
    }
}
```

This replaces comment 7: no `ValidateNestingDepth` method at the call sites; the check
lives in the scope's constructor. The field still becomes `_nestingDepth`.

**Decided:** adopted, with the name `NestingScope`.

**Status:** applied

## Step 1: second review (after the batch)

### 11. Primary constructors
**Comment:** Why not use primary constructors? They're elegant.

**Answer:** No strong reason; they fit most of our constructors, which only store their
arguments. One thing to watch: a primary-constructor parameter that is used inside methods
is captured as a hidden, *mutable* field (it can't be `readonly`). Assigning each parameter
to a `readonly` field or a get-only property avoids that, and also lets the null check stay:

```csharp
public sealed class ExpressionEvaluator(ILogger<ExpressionEvaluator> logger)
{
    private readonly ILogger<ExpressionEvaluator> _logger =
        logger ?? throw new ArgumentNullException(nameof(logger));
```

```csharp
internal sealed class ParserException(string reason, int position, Exception? innerException = null)
    : Exception(reason, innerException)
{
    public string Reason { get; } = reason;
    public int Position { get; } = position;
```

Where it fits:
- `ExpressionEvaluator`, `ParserException`, `ClientException`: yes, as above.
- `NestingScope`: no. Its constructor does work (increments the depth and may throw), and a
  primary constructor has no body. Forcing that logic into a field initializer would be
  harder to read.
- `ErrorHandlingTests` (test class): its constructor creates the evaluator from the fake
  logger field; it has no parameters, so a primary constructor doesn't apply.

**Decided:** primary constructors for `ExpressionEvaluator`, `ParserException` and
`ClientException`, each parameter assigned to a `readonly` field or get-only property;
`NestingScope` keeps a regular constructor.

**Note when applying:** after comment 12, `ExpressionEvaluator`'s constructor binds a
`Lazy<decimal>` to the instance method `Compute`, and a field initializer can't refer to an
instance method (error CS0236). So, by the same rule as `NestingScope` (a constructor that
does work keeps a body), `ExpressionEvaluator` keeps a regular constructor. The two
exceptions use primary constructors.

**Status:** applied (with the note above)

### 12. One evaluator instance per expression
**Comment:** Instead of resetting the state on every `Evaluate` call, change the API so the
UI does:

```csharp
using (var evaluator = new ExpressionEvaluator(expression, logger))
{
    var value = evaluator.Evaluate();
}
```

Then `Evaluate` is called once per instance, once per expression, no reset is needed, and
it's easier to understand.

**Answer:** Agreed on one instance per expression: the parsing state then belongs to one
expression from the start, the reset goes away, and so does the practical thread-safety
concern (nobody has a reason to share an instance). Two reservations:
- **No `IDisposable` / `using`.** The evaluator holds no resource to release (no file,
  handle or connection). Implementing `IDisposable` would tell readers and analyzers there is
  one, and `Dispose` would be empty. Plain `new ExpressionEvaluator(expression, logger).Evaluate()`
  says the same without that.
- **"Once per instance" must be enforced**, or a second call would run on leftover state. A
  flag makes a second call throw `InvalidOperationException`. It's thrown inside the
  handler, so like any bug it's logged as an error and the client gets the
  `ClientException` "An unexpected error occurred."

Also: the constructor only stores the expression and the logger. The null check of the
expression stays in `Evaluate`, inside the handler, so that only `ClientException` ever
leaves for a bad expression. (A null logger is a programming error and still throws
`ArgumentNullException` from the constructor.)

The class stays documented as not thread-safe, with the remark reworded: one instance per
expression, `Evaluate` called once.

**Status:** see the decision below

**Follow-up comment:** The idea was that `Dispose` would set a flag and a later `Evaluate`
would throw `ObjectDisposedException`. But `Dispose` isn't needed: set a flag after
`Evaluate`, or even cache the result, so a second call is safe and gives the same result.

**Answer:** Caching is nicer than throwing: `Evaluate` becomes safe to call any number of
times, with no error path to explain. The detail to get right is a *failed* evaluation: the
second call must throw the same `ClientException` again, not re-run the parser on leftover
state. `Lazy<decimal>` does exactly this out of the box:

```csharp
private readonly Lazy<decimal> _result = new(Compute);   // set up in the constructor
public decimal Evaluate() => _result.Value;
```

- The first call runs `Compute` (today's `Evaluate` body: the handler, the parse); later
  calls return the cached value.
- With the default mode, `LazyThreadSafetyMode.ExecutionAndPublication`, a `Lazy<T>` also
  caches an exception: if `Compute` threw a `ClientException`, every later call throws that
  same exception, and the error is logged only once.
- That mode is also thread-safe: only one thread runs `Compute`, the others wait for its
  result. So the class can be documented as **thread-safe**, and the "not thread-safe"
  remark goes away. The parsing fields are only touched inside `Compute`, which runs once.

**Decided:** one instance per expression, no `IDisposable`, the result cached with
`Lazy<decimal>` (default mode: exceptions cached too, thread-safe):
- Constructor: `ExpressionEvaluator(string expression, ILogger<ExpressionEvaluator> logger)`;
  `Evaluate()` takes no argument. (Planned as a primary constructor; it became a regular one,
  see the note in comment 11.)
- The reset of the state goes away; the class is documented as thread-safe.
- The null check of the expression stays inside the handler; a null logger throws from the
  constructor.
- Tests: the reuse-after-failure test is replaced by tests that a second call returns the
  same value, rethrows the same `ClientException`, and logs only once.
- PLAN.md and the README describe the new API.

**Status:** applied (the README part comes with step 3)

## Step 1: independent reviewer (Fable 5.2, effort xhigh)

A read-only reviewer agent checked the library and tests after comments 1-12 were applied.
It built and tested the code (0 warnings, 163/163 pass, line coverage 96.8%, branch coverage
90.9%), probed about 110 expressions, ran thread-safety and culture checks, and tried 26
deliberate code mutations: 6 survived all tests. It reports that it verified every bug below
by running it. Its proposed tests (45 cases, all passing against the current code) are in
the scratch file `C:\Users\sentj\AppData\Local\Temp\claude\s\994775557126\scratchpad\review\proposed\tests\calculator-tests\ProposedTests.cs`
(temporary).

Each item has the reviewer's finding and the assistant's recommendation.
Decisions are recorded under each item. **All items applied in exchange 50.**

### R1 (bug, medium). A throwing logger breaks the "only `ClientException`" rule
If `_logger.Log` throws (a locked or full log file in step 2), that exception leaves
`Evaluate` instead of the `ClientException`, and the `Lazy` caches it.
**Recommendation:** fix. Wrap both log calls in a private `Log` helper that swallows
exceptions from the logger. Add a test with a throwing logger.

**Decided:** accepted: a safe `Log` helper that ignores the logger's own exceptions, plus a test with a throwing logger.

### R2 (bug, low). The nesting limit doesn't prevent a stack overflow on small-stack threads
200 levels crash a 256 KB thread (Debug, ~157 levels). The main thread survives ~1040.
**Recommendation:** fix. In `NestingScope`, also check
`RuntimeHelpers.TryEnsureSufficientExecutionStack()`, with its own reason text ("The
expression is nested too deeply"). Keep `MaxNesting = 200`. Add a small-stack test.

**Decided:** `MaxNesting` lowered to 100 (very deep already; the developer notes even 10 would do). The reviewer measured about 157 levels on a 256 KB thread in Debug and about 690 on a 1 MB thread, so 100 is safe on the GUI thread and on default threads. The `TryEnsureSufficientExecutionStack` check is kept as a guard (exchange 50).

### R3 (bug, low). The tokenizer is quadratic in the length of a number
`number += c`: 400,000 digits take 36 s. Not reachable from buttons.
**Recommendation:** fix. Use a `StringBuilder` (Append, then ToString and Clear in the flush).
This changes the agreed `FlushNumber(..., ref string number, ...)` to take the
`StringBuilder`, with no `ref`.

**Decided:** accepted: `StringBuilder`.

### R4 (bug, low). A non-zero number too small for `decimal` becomes 0
`1/0.00000000000000000000000000001` gives "Division by zero". Inherent to `decimal`.
**Recommendation:** document it in PLAN.md ("at most 28 decimal places; smaller values read
as 0") and pin it with a test. Don't add rejection logic.

**Decided:** accepted: the README (step 3) explains the precision setting and that dividing by a number that rounds to 0 in `decimal` is reported as division by zero. Pinned with a test.

### R5 (bug, low). A tokenizer error wins over an earlier parser error
`2**3+1..2` reports the malformed number at position 6, not `*` at position 3, because the
whole string is tokenized first.
**Recommendation:** accept and document it; pin it with a test. Lazy tokenizing isn't worth
it for button input.

**Decided:** `2**3` is not legal and is correctly an error: after `*` the grammar allows only a sign (`+`/`-`), a number or `(`, and `*` is not a sign (`2++3` and `2*-3` are legal for that reason). The reviewer's point is only which of two errors is reported: in `2**3+1..2` both `**` and `1..2` are errors, and the later one is reported because the whole string is tokenized before parsing. Accepted as is; pinned with a test.

### R6 (improvement, medium). Enforce the `var` rule in the build
A plain `dotnet build` doesn't apply `.editorconfig` style rules.
**Recommendation:** add a root `Directory.Build.props` with
`<EnforceCodeStyleInBuild>true</EnforceCodeStyleInBuild>`, so the GUI projects are covered too.

**Decided:** accepted: a root `Directory.Build.props` with `EnforceCodeStyleInBuild`; the `var` rule stays at warning severity in `.editorconfig`.

### R7 (improvement, medium-low). Pin the logging package to 10.0.x
11.0.1 also deploys `System.Diagnostics.DiagnosticSource.dll` (208 KB); 10.0.x doesn't.
Matters for the 5 MB ZIP. **Recommendation:** pin to the latest 10.0.x.

**Decided:** accepted: downgrade to the latest 10.0.x, matching the framework.

### R8 (improvement, low). Unreachable arms in `Describe`
Only number, `(` and `)` can follow a complete expression. **Recommendation:** keep those
three and a throwing default.

**Decided:** accepted (exchange 50): the three reachable kinds, and a throwing default.

### R9 (improvement, low). The negative-zero block in `ResultFormatter` does nothing
`decimal` formatting never prints "-0" on .NET 10; the test passes without the block.
**Recommendation:** remove the block, keep the test (and extend it, see the tests below) so
the behavior stays pinned.

**Decided:** accepted: remove the block; keep and extend the test.

### R10 (improvement, low). `NestingScope` increments before it checks
If the constructor throws, the depth stays one too high (harmless since `Compute` runs once).
**Recommendation:** check first, then increment.

**Decided:** accepted (exchange 50): check first, then increment.

### R11 (improvement, low). Documentation that doesn't match the code
- `ClientException` and PLAN.md say its `ToString` shows no details; it does print a stack
  trace (`Compute`, `Lazy` frames, source path). Reword: no internal types, messages or inner
  exceptions. (Overriding `ToString` isn't needed: the GUI shows `Message`.)
- `ClientException.Position` docs: say it can equal the expression's length (end of
  expression) and is 0 for an empty expression.
- `Evaluate` says "the exact result": reword to "the unrounded `decimal` result".
- `ParserException.Message`, used in logs, says "at position 3" where the client sees "at the
  end of the expression", and "The expression is empty at position 1." Accept for logs, or
  word it like the client text. Recommendation: accept, it's the log.
- `MaxNesting` comment: mention the stack check (R2).
- REVIEW.md #12 "Decided" still says "a primary constructor, per comment 11". Fix the text.
- NEXT-SESSION.md is stale: update or delete it.
- PLAN.md: one 148-character line; "a number too long to read" should be "too large".

**Decided:** - `ClientException.ToString`: the stack trace is acceptable: it starts where the handler throws, so it shows nothing beyond the handler. Reword the docs (no inner exception, no internal types or messages; the trace starts at the handler).
- NEXT-SESSION.md is updated when the next session starts.
- REVIEW.md #12: reword (regular constructor since the `Lazy` was added).
- The other points (exchange 50): `Position` docs, "unrounded `decimal` result", the
  `MaxNesting` comment and the PLAN.md wording are fixed; the log text of `ParserException`
  is accepted as is.

### R12 (improvement, low). Quote the expression in the log templates
An empty expression logs "The expression  could not be evaluated." **Recommendation:** use
`'{Expression}'`.

**Decided:** accepted (exchange 50): `'{Expression}'`.

### R13 (improvement, low). Unused `using Calculator.Core;` in six test files
**Recommendation:** remove.

**Decided:** accepted (exchange 50): removed.

### R14 (improvement, low). Small leftovers in `ExpressionEvaluator`
`var expression = _expression;` aliases a field; `_tokens = []` allocates a list that is
always replaced. **Recommendation:** use `_expression` directly; initialize `_tokens` with
`= null!` or make it nullable. (Assistant's preference: keep `= []`; it costs one empty list
per expression and avoids a null-forgiving operator.)

**Decided:** accepted in part (exchange 50): the local copy goes; `_tokens = []` stays.

### R15 (improvement, low; challenges comment 3). Our own text for a malformed number
"The input string '1.2.3' was not in a correct format" is developer wording, ties tests to
.NET's text, and grows with the input. **Recommendation:** use "Invalid number '1.2.3'",
keeping the `FormatException` as the inner exception (so the log still has .NET's message).
This reverses part of comment 3, so it's the developer's call.

**Decided:** left to the assistant: use "Invalid number '1.2.3'", keeping the `FormatException` as the inner exception.

### R16 (tests). Tests to add
All pass against the current code; together they catch the 6 surviving mutations.
1. Groups and signs side by side don't add up to the nesting limit (300 × `(1)`, `-1`, `-(-1)`).
2. Result overflow position and full message (`Max+1` → position 29).
3. Arithmetic overflow logged with the inner `OverflowException`.
4. Exact syntax-error messages, including "Expected ')'" and the end-of-expression text.
5. Nesting error position and full message (201 parentheses → position 200).
6. Signs up to the limit; signs and parentheses counted together.
7. Failing calls from 32 threads (with a `Barrier`) get the same exception, logged once.
8. A throwing logger (with R1).
9. The log entry names the expression (`FakeLogger` also stores the formatted text).
10. Only ASCII digits and operators (Arabic-Indic digits, `×`, `−`).
11. Division by a zero group reported at the division sign, full message.
12. Formatter: rounding carries and boundary precisions, `Round`'s return value, negative
    zero inputs shown as "0".
13. `ClientException.ToString()` names no internal types.
14. Pinning tests for R4 and R5, and `Max.4` / `Max.5`.
15. Deep nesting on a small-stack thread (with R2).

**Recommendation:** add all of them.

**Decided:** accepted: add all the tests.

## Step 2: WPF client

### 13. Static loggers instead of an injected logger
**Comment:** Passing the logger in was a mistake. Each class should get its own logger
statically, something like
`private static ILogger<ExpressionEvaluator> logger = Logger.GetLogger<ExpressionEvaluator>();`.
The UI then doesn't have to supply the library's logger, and each type logs under its own
name. With injection, a class A that does `var logger = new Logger<B>(); var b = new B(logger);`
holds B's logger: anything A logs with it shows up as B's, which is misleading. Static
per-class loggers rule that out.

**Answer:** Agreed. It's the pattern of NLog (`LogManager.GetCurrentClassLogger()`) and
Serilog (`Log.ForContext<T>()`). The category is fixed by the class that declares the
logger, so no class can log under another's name by accident, and the ViewModel needs no
logging plumbing: `new ExpressionEvaluator(expression).Evaluate()`. Two details:
- **Fetch the logger when it's used,** not in a static field initializer. A static field is
  set when the class is first used; if that's before the app has configured logging, the
  class keeps a "no logging" logger forever, without any warning.
- **Global state in tests:** xUnit runs test classes in parallel, so the tests that check
  logging must not run alongside others that log.

**Agreed change:**
- New public static class `CalculatorLogging` in the library with one property,
  `ILoggerFactory LoggerFactory`, `NullLoggerFactory.Instance` by default; setting it to
  null throws `ArgumentNullException`. The app sets it once at startup.
- `ExpressionEvaluator` gets its logger through
  `private static ILogger Logger => CalculatorLogging.LoggerFactory.CreateLogger<ExpressionEvaluator>();`.
  The constructor loses the logger parameter: `new ExpressionEvaluator(expression)`. It stays
  a regular constructor (it binds the `Lazy` to `Compute`, see comment 11).
- The safe `Log` helper (R1) also covers fetching the logger, so a failing factory can't
  replace the `ClientException` either.
- Tests: `FakeLogger` and `ThrowingLogger` are handed out by a small test factory, which also
  records the category asked for. `ErrorHandlingTests` sets the factory before each test and
  resets it after, and runs in an xUnit collection with parallelization turned off. New
  tests: the category is `Calculator.Core.ExpressionEvaluator`; a failing factory doesn't
  replace the `ClientException`; a null factory is rejected. The test for a null logger in
  the constructor goes away.
- **Follow-up (exchange 58):** the developer noted that a static declaration runs before
  `App.OnStartup`. It does for a static *field* (`=`), not for the property (`=>`) used here,
  whose body runs on every access. Since `=` and `=>` are easy to confuse and both compile,
  a guard test in each test project (`LoggerFieldTests`) uses reflection to fail if any static
  field in the assembly holds an `ILogger`. Checked: changing `=>` to `=` in
  `ExpressionEvaluator` makes the guard and the logging tests fail. The GUI's template test
  `UnitTest1.cs` is replaced by its guard test.
- PLAN.md: "Logging" and "One evaluator per expression" updated. This reverses the "Decided"
  part of comment 6 (the logger passed to the constructor by hand).

**Status:** applied

## Step 2: developer's review

### 14. WPF0001 on `ThemeMode`
**Comment:** "'System.Windows.Application.ThemeMode()' is for evaluation purposes only and is
subject to change or removal in future updates. Suppress this diagnostic to proceed."

**Answer:** A clean `dotnet build` of the solution doesn't report it: set in XAML,
`ThemeMode` passes the command-line build (checked again with `--no-incremental`). The IDE
analyzes the XAML on its own and reports WPF0001 there, as an error. The API is experimental
in .NET 10, and we chose it knowingly (exchange 61), so the diagnostic is suppressed for the
GUI project, with a comment saying why.

**Agreed change:** `<NoWarn>$(NoWarn);WPF0001</NoWarn>` in `calculator-gui.csproj`, with a
comment; the comment in `App.xaml` updated to match.

**Status:** applied

### 15. `string.Empty` instead of `""`
**Comment:** `History = ""`: prefer `string.Empty`.

**Agreed change:** `string.Empty` for empty strings in all C# code, the tests included. The
exception is attribute arguments such as `[InlineData("")]`: an attribute needs a constant,
and `string.Empty` is a static field, not a constant.

**Status:** applied

### 16. One condition per line
**Comment:** In `IsInputCharacter`, the `while` in `TrailingNumber` and elsewhere, put each
condition on its own line, so they're easier to grasp:

```csharp
private static bool IsInputCharacter(char c) =>
      char.IsAsciiDigit(c) ||
      c == '.' ||
      ...
```

**Agreed change:** every condition with `&&` or `||` gets one condition per line, the
operator at the end of the line, in the library, the GUI and the tests. The `while` in
`TrailingNumber` had a condition nested in another; its inner part becomes a small method,
`IsNumberCharacter(char)`, so each line holds one plain condition.

**Status:** applied

**No independent reviewer for step 2:** the developer decided a review by a separate agent
isn't needed this time.

### 17. "Base type 'Window' is already specified in other parts"
**Comment:** The IDE warns that the base class in `public partial class MainWindow : Window` is
redundant. It's fine as it is: every part of the class should show that it inherits from
`Window`. Suppress the warning.

**Answer:** Agreed. The other part of the partial class is generated from the XAML
(`MainWindow.g.cs`) and already names the base class, so Rider's inspection
`RedundantExtendsListEntry` flags ours. Keeping it states the base class where developers
read the code. The same applies to `App : Application`. The compiler doesn't warn about it;
this is a Rider (ReSharper) inspection, so it's turned off in `.editorconfig`, which Rider
reads.

**Agreed change:** `resharper_redundant_extends_list_entry_highlighting = none` in
`.editorconfig` under `[*.cs]`, with a comment.

**Status:** applied
