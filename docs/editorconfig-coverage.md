# EditorConfig support

Styly is moving toward native `.styly.toml`-configured checks and fixes. This is
incremental: most settings in the inventory do not yet have native equivalents.
Styly currently has two distinct approaches:

- Project formatting (`styly`) uses Styly's C# rewriters and `.styly.toml`.
  It does not translate `.editorconfig` rules into Styly options.
- `styly editorconfig [project-or-solution]` delegates to the installed SDK's
  `dotnet format --verify-no-changes`, including whitespace, style, and analyzer
  fixes. Add `--fix` to remove `--verify-no-changes` and apply fixes in place.
  Both operations pass through the SDK's output and exit code. A compatible SDK,
  project, analyzers and applicable code-fix providers are required.

The SDK reads the target's applicable `.editorconfig` files and analyzer settings.
This is **not full coverage of every EditorConfig key**: `dotnet format` can only
verify or apply changes for diagnostics for which it has applicable fix providers,
subject to the SDK version, severity, project settings, suppressions and scope.
The command requests fixes at `info` severity or higher; disabled or silent
diagnostics may therefore be omitted.
It is not a complete diagnostic or naming audit. It does not guarantee safe
renames, API compatibility, runtime behavior, or VB support for every rule.
`--fix` may modify many files using project-supplied analyzers. Start with a clean
working tree, inspect the diff, and run tests. SDK workspace loading and restore
may execute project build targets or access package feeds, even in check mode.
The verify mode avoids source edits by format, but is not a sandbox for build targets.

This command does not consult the `[diagnostics]` settings in `.styly.toml`, nor
does it change the behavior or allowlist of `styly check` and `styly fix`. Normal
SDK EditorConfig precedence, diagnostic severities and suppressions still apply.
It does not make EditorConfig-only settings configurable via `.styly.toml`.

Native opt-in naming checks exist for interface prefixes and PascalCase type,
method, property and event names under `[naming]`; see [formatting](formatting.md).
These report only in `styly --check`, never rename symbols, and are not full
replacements for EditorConfig's naming symbol/accessibility/modifier rules.

### Collection-expression safety

`format.collections.prefer_expression` is intentionally conservative: it only
rewrites one-dimensional array creations assigned directly to a variable with
the identical explicit array type, under C# 12 or later. It skips comments,
explicit initializer sizes, inferred variables, other target types and collection
constructors. This is **not** parity with the SDK collection-expression rule;
project language-version and compilation context must also be loaded correctly
before relying on project-wide semantic checks.

### Explicit project and solution semantic context

`styly --project path/to/project.csproj` loads a C# project; alternatively,
`styly --solution path/to/solution.sln` (or `.slnx`) loads its C# projects.
Both use MSBuild documents, parse options and references for semantic rules;
restore first. All files selected by TOML globs must occur exactly once in the
selected project or solution. Linked files in multiple solution projects,
unmatched files, workspace load diagnostics, unsupported solution languages and
multi-targeted projects are rejected rather than silently choosing a context.
For each changed file, the formatter reparses the candidate text and compares
compiler errors across loaded compilable projects, including dependent projects,
before writing; newly introduced errors fail both formatting and check mode.
Later proposals use earlier proposed edits in their project context. Project-aware
writes begin only after all files pass and their original disk contents are checked;
I/O failures during writing can still leave partial changes. This compares compiler
diagnostics by ID, invariant message, source document and count (not exact source
location), not runtime behavior or analyzer results, and does not prove semantic
equivalence. The default without `--project` remains the legacy ad hoc workspace
and has no such guard. These opt-ins do not run SDK analyzers or import
EditorConfig policies. MSBuild
evaluation can execute project-controlled build logic; use it only on trusted projects. Project context alone does not establish parity.

### Differential validation

`EditorConfigDifferentialTests` runs the installed SDK's `dotnet format style`
against isolated fixtures using a copy of this repository's `.editorconfig` and
compares selected results with project-aware Styly checks. The first fixture is
limited to explicit array and fluent `ToList` examples, their converted forms,
and a C# 11 array case. It also verifies that the array is IDE0300, not IDE0305.
IDE0305 is the separate fluent-collection rule. A separate fixture compares
IDE0044 against a simple read-only private integer field and a mutated field. The separately enabled `checks.prefer_collection_expression_for_array_to_list`
reports only a narrow subset of that rule and does not fix code. The separate
`checks.prefer_collection_expression_for_enumerable_to_array_return` reports
another narrow LINQ return pattern; it is also advisory, not a safe automatic fix.
An isolated SDK comparison checks a direct LINQ `ToArray` return converted to
`IReadOnlyList<int>`; it does not establish parity for other target types. These fixtures
are not evidence of parity for other collection cases or other policies.
See the SDK rule descriptions for [IDE0300](https://learn.microsoft.com/en-us/dotnet/fundamentals/code-analysis/style-rules/ide0300)
and [IDE0305](https://learn.microsoft.com/en-us/dotnet/fundamentals/code-analysis/style-rules/ide0305).


### Repository sample audit

The **CI** workflow, when manually dispatched, copies tracked files into a
temporary directory, restores the copied solution, and compares
SDK verification with `styly --solution --check` using
`.github/editorconfig-migration-audit.toml`. It records both logs and a JSON
summary as an artifact. It checks six explicitly selected C# files and verifies
that neither the initial nor post-format checks modify them. It then formats the disposable copy with
Styly and reruns both checks, recording the SDK rule counts and any remaining
Styly changes. The audit fails if a tool does not complete normally; differences
between the tools do not fail the workflow. For selected diagnostics the
report also counts same-rule, same-file, same-line overlaps; differing columns,
multiple findings on a line and different reporting locations make this a coarse
signal, not proof of equivalence. SDK diagnostic
line counts and Styly's changed-file counts measure different things and must not
be compared as a parity percentage. The profile is deliberately incomplete, is
not a repository `.styly.toml`, and does not justify removing `.editorconfig`.
