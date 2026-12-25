# Compiler, analyzer, and publish diagnostics

These commands are separate from formatting. They work without `.styly.toml`; when present, they load the nearest config starting at the target project/solution directory (or the log file directory for `check --log`).

```powershell
styly check MySolution.slnx
styly check MyProject.csproj
styly fix MySolution.slnx
styly fix MySolution.slnx --verbose  # show the complete SDK output when troubleshooting

# Check a saved publish log without running any build or changing source:
dotnet publish MyProject.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true *> publish.log
styly check --log publish.log
```

A path defaults to the current directory. Supply an explicit project/solution when
that directory has multiple candidates. Live checks need an installed SDK compatible
with the project and its analyzers, and may restore packages/run project build targets.
No analyzer dependency is added to the project. `check` invokes `dotnet build` with
`EnableNETAnalyzers=true`, `AnalysisLevel=latest-all`, and `--no-incremental`.
Project configuration, suppressions, nullable settings, and generated-code exclusions
still affect which diagnostics the SDK reports. This is not an independent analyzer
implementation, nor a replacement for your full build/test suite.

## Configuring diagnostic rules

Each supported diagnostic has a named entry in a `[diagnostics.*]` group. `styly init`
writes every entry with its default action. For example:

```toml
[diagnostics.testing]
use_test_cancellation_token = "fix" # xUnit1051: pass the test cancellation token

[diagnostics.types]
seal_internal_types = "check"       # CA1852: report without sealing

[diagnostics.nullability]
dereference = "off"                 # CS8602: don't report in Styly's findings
```

- `"off"` excludes the rule from Styly's findings and fixes.
- `"check"` reports the rule without applying a fix.
- `"fix"` reports the rule and lets `styly fix` ask the SDK or analyzer provider
  to fix it. `styly check` never changes files. Only rules marked as automatically
  fixable below accept `"fix"`; the others default to `"check"`.

The entries and their diagnostic IDs are:

| Setting | ID | Default |
| --- | --- | --- |
| `diagnostics.nullability.assignment` | CS8600 | check |
| `diagnostics.nullability.dereference` | CS8602 | check |
| `diagnostics.nullability.argument` | CS8604 | check |
| `diagnostics.nullability.value_access` | CS8629 | check |
| `diagnostics.culture.explicit_format_provider` | CA1305 | check |
| `diagnostics.culture.explicit_string_comparison` | CA1310 | check |
| `diagnostics.types.seal_internal_types` | CA1852 | fix |
| `diagnostics.types.use_concrete_types` | CA1859 | fix |
| `diagnostics.api.specific_exceptions` | CA2201 | check |
| `diagnostics.api.hidden_base_members` | CA1061 | check |
| `diagnostics.publishing.single_file_publish_layout` | NETSDK1236 | check |
| `diagnostics.testing.use_test_cancellation_token` | xUnit1051 | fix |
| `diagnostics.testing.use_collection_assertions` | xUnit2017 | fix |

Existing flat `[diagnostics]` settings remain supported. A rule specified in both
flat and grouped form is an error; remove one copy. Unknown setting names and
invalid or unsupported actions are errors. Disabling a
rule does not suppress SDK output, change project files, or turn a failed build
into a success. If no fixes are enabled, `fix` only builds and reports.
Normal project analyzer configuration and suppressions still determine what the SDK emits.

### Trialing a single fix in isolation (`--only` / `--include`)

```powershell
# Fix only xUnit1051 (pass TestContext.Current.CancellationToken), nothing else:
styly fix MyTests.csproj --only xUnit1051

# ... and only in one file, so other diagnostics in that file stay untouched:
styly fix MyTests.csproj --only xUnit1051 --include Tests\ObjectiveSessionTests.cs
```

`--only <ruleId>` is repeatable or comma-separated (`--only CA1852,xUnit1051`) and
case-insensitive. It accepts only the automatically fixable rules (CA1852, CA1859,
xUnit1051, xUnit2017); an unknown or non-fixable ID fails before any build runs and
changes nothing. `--only` applies just the named rule's preference from
`.styly.toml` and ignores every other rule for both fixing and the final reported
findings, without editing the file: a rule set to `"fix"` is fixed, `"check"` is
reported but not fixed, and `"off"` is ignored entirely. So to trial the xUnit1051
fix, leave `diagnostics.testing.use_test_cancellation_token = "fix"` (the default)
in the file and add `--only xUnit1051`; other `"fix"` preferences in the file are
not applied by that run. Without `--only`, all per-rule file preferences above
apply as usual.

`--include <file>` (repeatable or comma-separated, globs allowed) is passed through
to `dotnet format analyzers --include`, so only those files are modified; the
pre/post-fix builds still cover the whole project/solution. A path may be given
relative to the current directory or to the project/solution directory, or as an
absolute path inside it. Combined with `--only` it isolates one rule in one file:
exit code 0 then means that rule's findings are gone after a successful rebuild,
not that the project is free of other diagnostics. `--only`/`--include` are accepted
by `fix` only; using them with `check` or `--log` is an exit-code-2 error.

## Coverage and automatic fixes

| ID | Support |
| --- | --- |
| CS8600 | Detect and explain nullable assignments. No invented fallback or `!`. |
| CS8602 | Detect and explain nullable dereferences. Guard behavior requires intent. |
| CS8604 | Detect and explain nullable arguments/contracts. |
| CS8629 | Detect and explain nullable value access; recommend HasValue/pattern checks. |
| CA1305 | Detect and explain explicit culture/provider selection. No arbitrary culture choice. |
| CA1310 | Detect and explain explicit comparison selection. No automatic switch to ordinal. |
| CA1852 | Ask the SDK code-fix provider to seal eligible internal types. |
| CA1859 | Ask the SDK code-fix provider to narrow types where it supports doing so. |
| CA2201 | Detect and explain exception selection. No arbitrary replacement exception. |
| CA1061 | Detect and explain hidden base members. No automatic traversal/API change. |
| xUnit1051 | Ask the project's xunit code fix to pass `TestContext.Current.CancellationToken`. Only reported where xunit v3 analyzers are referenced; no analyzer is added. `dotnet format analyzers` may apply nothing for this rule when xunit's fixer cannot batch-apply at the referenced analyzer version ("Unable to fix xUnit1051"); `fix` then falls back to a conservative native rewrite (exact invocation spans from a SARIF build) for omitted/`default` token calls and rebuilds to verify. Shapes it cannot rewrite safely (e.g. omitted token with named arguments) remain reported for per-site IDE fixes. |
| xUnit2017 | Ask the project's xunit code fix to replace `Assert.True`/`Assert.False` over `Contains` with `Assert.Contains`/`Assert.DoesNotContain`. Only reported where xunit analyzers are referenced; no analyzer is added. |
| NETSDK1236 | Detect in saved publish logs and explain SDK/package/layout investigation. No build-setting edits. |

`fix` first builds the target. If that fails, it reports the build and does not run fixes.
Otherwise it runs `dotnet format analyzers` restricted to the configured fixable rules
(CA1852, CA1859, xUnit1051, and xUnit2017 by default — or just the `--only` rules when
trialling one fix), then rebuilds and reports remaining supported
diagnostics. It doesn't claim a fix when the installed SDK or the target
project's analyzers have no applicable provider.
Live commands display a single animated Braille-dot spinner (`Dots`) in an
interactive terminal; its label changes for build, SDK fixes, verification,
and any xUnit1051 fallback.
When output is redirected, they print plain start/completion lines instead (no
ANSI control sequences in logs). By default, they print only the final supported
findings (at most 20 locations), one tip per rule, and a short failure excerpt
when necessary; repeated build warnings are not dumped. A successful native
xUnit1051 fix reports its changed-call count and final verification in one line.
Pass `--verbose` to show the complete SDK output for troubleshooting. This
changes presentation, not the diagnostics used for fixing, finding counts, or
exit codes.
It does not change compiler or analyzer settings on disk, suppress diagnostics, or
insert null-forgiving operators.
SDK fixes depend on the SDK version and project context; xUnit1051 and
xUnit2017 fixes come from the xunit.analyzers package the target already
references and are applied only to projects that carry it. Review the diff
and run tests. For xUnit1051 specifically, `dotnet format analyzers`
batch-applies fixes through the analyzer's FixAllProvider, which xunit's
fixer has been observed not to apply reliably (it reports "Unable to fix
xUnit1051" at normal verbosity and changes nothing, depending on the
referenced xunit.analyzers version and SDK). When xUnit1051 findings
remain after that step, `fix` therefore recompiles each affected project
without rebuilding its dependencies (so they cannot overwrite its SARIF
error log), then applies Styly's own conservative rewrite at the exact
invocation spans — appending
`Xunit.TestContext.Current.CancellationToken` when the token is omitted
(positional calls only) or replacing a
`default`/`default(CancellationToken)` token argument — then rebuilds
so remaining findings are reported truthfully. Call sites it cannot
rewrite safely (e.g. an omitted token in a call that uses named
arguments, where the token parameter's name is unknowable syntactically)
remain reported; apply those per call site in an IDE (or by hand —
there are usually few).
Sealing can affect reflection/proxy consumers invisible to static analysis.

Start with a clean working tree: `fix` edits source in place and does **not** undo
changes if formatting or the post-fix build fails. It does not verify runtime behavior.
Unsupported/ambiguous cases remain visible with guidance. A normal build doesn't run
single-file publish, so use `check --log` for NETSDK1236. Log input is read-only and
cannot be used with `fix`.

## Exit codes

- **0:** no supported findings in a successful live build or the supplied log.
- **1:** supported findings remain.
- **2:** live build/fix/IO failure, or unsupported `fix --log` use.

CLI argument-validation failures use Spectre's nonzero error status. Unknown warnings
are available with `--verbose` but not counted as supported findings. Log checks only
inspect supported warnings: status 0 does not mean that the logged build succeeded.
