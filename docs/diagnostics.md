# Compiler, analyzer, and publish diagnostics

These commands are separate from formatting. They do not require `.styly.toml`.

```powershell
styly check MySolution.slnx
styly check MyProject.csproj
styly fix MySolution.slnx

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
| xUnit1051 | Ask the project's xunit code fix to pass `TestContext.Current.CancellationToken`. Only reported where xunit v3 analyzers are referenced; no analyzer is added. |
| xUnit2017 | Ask the project's xunit code fix to replace `Assert.True`/`Assert.False` over `Contains` with `Assert.Contains`/`Assert.DoesNotContain`. Only reported where xunit analyzers are referenced; no analyzer is added. |
| NETSDK1236 | Detect in saved publish logs and explain SDK/package/layout investigation. No build-setting edits. |

`fix` first builds the target. If that fails, it reports the build and does not run fixes.
Otherwise it runs `dotnet format analyzers` restricted to **CA1852, CA1859,
xUnit1051, and xUnit2017**, then rebuilds and reports remaining supported
diagnostics. It doesn't claim a fix when the installed SDK or the target
project's analyzers have no applicable provider.
It does not change compiler or analyzer settings on disk, suppress diagnostics, or
insert null-forgiving operators.
SDK fixes depend on the SDK version and project context; xUnit1051 and
xUnit2017 fixes come from the xunit.analyzers package the target already
references and are applied only to projects that carry it. Review the diff
and run tests.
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
are preserved in live SDK output but not counted as supported findings. Log checks only
inspect supported warnings: status 0 does not mean that the logged build succeeded.
