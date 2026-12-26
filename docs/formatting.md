# Project formatting output

Run `styly format` (or bare `styly`) in a directory with a `.styly.toml` file (or beneath one) to format
matching files. By default, in an interactive terminal, a small spinner shows while
loading semantic context, then a live progress bar shows files completed out of the known
total. The bar clears when done; the final summary still reports checked, changed,
unchanged, and failed files. Redirected output uses plain count milestones (about
every 10%, not a line per file). `--verbose` instead prints each file's result and
full exception details, including stack traces, for failures. Exception details
can contain local paths or other sensitive information; review them before sharing.
The single-file `styly format-file <file>` command continues to report whether
that file was changed.

## Record primary-constructor parameters

Control line wrapping for parameter lists on `record` and `record struct`
declarations:

```toml
[format.record_parameters]
style = "preserve" # "preserve", "single_line", or "multi_line"
```

The default, `"preserve"`, retains whether the list was single- or multiline;
multiline lists are normalized to one parameter per line. `"single_line"`
compacts a list and `"multi_line"` expands it. Existing numeric settings remain
supported (0, 1, and 2 respectively). Empty lists are left alone. Lists containing comments or directives
are not explicitly rewrapped, to avoid moving them. This setting does not affect
method parameters, class constructors, or invocation arguments.

## Named enum settings

`styly init` writes enum settings as descriptive snake_case strings, such as
`namespace = "file"`, `sort = "none"`, and `style = "multi_line"`. Existing
configuration files using numbers continue to work. Invalid enum names or numbers
are reported as errors rather than silently choosing a behavior.

## Native check and control-flow braces

`styly format --check` runs Styly's configured formatter without writing files. It
returns 1 if any file would change or formatting fails, and 0 if all checked
files are unchanged. Combine it with `--verbose` to list files. Unlike the
optional SDK-backed command, this operation uses Styly's own formatting and
`.styly.toml`, not `.editorconfig` or `dotnet format`.

```toml
[format.control_flow]
braces = "always" # "preserve" (default) or "always"
```

`always` adds braces to supported `if`, `else`, loop, `using`, and `lock` bodies.
Else-if chains remain chains. Comments, directives, labels and empty statements
are conservatively skipped rather than moved. It never removes existing braces.
This is an incremental native equivalent of the prefer-braces style, not full
parity with every EditorConfig case.

## Native expression and line-ending controls

```toml
[format.expressions]
prefer_simple_default_expression = true # default: false
prefer_null_pattern_over_reference_equals = true # default: false
prefer_simplified_boolean_expressions = true # default: false
prefer_not_pattern = true # default: false
prefer_target_typed_new = true # default: false
prefer_compound_assignment = true # default: false
prefer_inferred_tuple_names = true # default: false
prefer_inferred_anonymous_type_member_names = true # default: false

[format.whitespace]
line_endings = "crlf" # "formatter_default" (default), "lf", or "crlf"
```

The opt-in default-expression rule converts `default(T)` to `default` only in
variable declarations with the same explicit type. It skips `var`, arguments,
conversions, comments and unresolved types. The target project must support C#
7.1 or newer; Styly's loose-file formatter does not infer the project's language
version. It deliberately covers fewer cases than the SDK analyzer.

Line-ending normalization changes C# end-of-line trivia, including directive
trivia, after formatting. It does not rewrite text inside string literals,
multiline comments or disabled preprocessor text, so such files can still contain
mixed line endings. The default retains Styly's earlier formatting behavior.

The opt-in null-pattern rule replaces semantically verified
`System.Object.ReferenceEquals(value, null)` with `(value is null)`. It leaves
unknown or dynamic bindings, named arguments, comments, and ambiguous cases
untouched. As with other semantic rewrites, review the diff and test the result.

The opt-in boolean rule simplifies comparisons against `true` or `false` only
when the other operand is known to be non-nullable `bool`; comments and
unresolved or nullable types are skipped. The opt-in not-pattern rule converts
`!(value is pattern)` to `(value is not pattern)` when it can do so without
moving comments or changing pattern-variable bindings. Compound and existing
`not` patterns are also skipped. `not` patterns require
C# 9 or newer; the loose-file formatter does not infer project language versions.

## Member qualification

```toml
[format.qualification]
omit_this_for_fields = true      # defaults: false
omit_this_for_properties = true
omit_this_for_methods = true
omit_this_for_events = true
```

These opt-in settings remove `this.` only if Roslyn resolves the unqualified
expression to the same symbol. Shadowing, unresolved or ambiguous bindings,
comments and directives cause the rewrite to be skipped. In loose-file mode,
project references may not be available, so semantic rewrites may be skipped.
This is not a complete equivalent of every SDK qualification case.

## Predefined type keywords

```toml
[format.predefined_types]
prefer_keywords_in_declarations = true # default: false
prefer_keywords_in_member_access = true # default: false
```

These opt-in settings use keywords such as `int` in supported declarations and
`int.Parse` in supported static member access. They require semantic resolution
of the framework type; unknown types, comments and `nameof` member access are
left unchanged. Nullable and complex declaration types are also left unchanged.
This is a conservative subset, not full EditorConfig parity.

## Native naming checks

```toml
[naming]
check_interface_prefix = true  # default: false
interface_prefix = "I"          # nonempty when the prefix check is enabled
check_types_pascal_case = true  # default: false
check_members_pascal_case = true # default: false
```

`styly format --check` reports naming findings with file, line and column and returns
1 when any are found. Plain `styly format` does not run these checks. Styly never
renames symbols. The general syntax-only checks cover interface prefixes, class,
struct, record, interface and enum names, and method, property and event names;
the optional xUnit test-method rule below can also use semantic attribute
identity. Styly's simple PascalCase check requires an uppercase first character
and no underscores; it is not identical to Roslyn's naming rules. It doesn't evaluate
EditorConfig accessibilities, required modifiers, symbol kinds outside this list,
project-level symbol identity or automatic naming fixes. All checks are opt-in.

The inferred-name rules remove a redundant explicit name only when the value is
the same simple identifier. Tuple names with collisions, reserved names, comments
or directives are skipped; tuples with unaccounted-for inferred sibling names
are left alone. Tuple name inference requires C# 7.1 or newer. These
opt-in rules are intentionally narrower than the SDK analyzers.

The opt-in `prefer_target_typed_new` rule converts an explicit construction
only in a variable declaration with an exactly matching, resolved declared type
and constructor. It skips `var`, conversions, comments and unsupported cases.
Target-typed `new` requires C# 9 or newer; the loose-file formatter cannot infer
the project's language version.

The opt-in compound-assignment rule handles a narrow subset such as
`int x; x = x + y` when both operands resolve to the same integral type and
`x` is a local or parameter. Fields, properties, overloaded operators, comments,
unresolved types and other cases are skipped.

## Declaration and lambda bodies

```toml
[format.expression_bodies]
use_block_methods = true
use_block_constructors = true
use_block_operators = true
use_block_local_functions = true
use_expression_properties = true
use_expression_indexers = true
use_expression_accessors = true
use_expression_lambdas = true
prefer_simple_property_accessors = true
```

All default to false. These options implement conservative subsets of the
corresponding EditorConfig styles, not full parity. Block conversion handles
value-returning, non-async methods and local functions, operators, and
constructors. Expression properties and indexers require a single getter
return; expression accessors cover simple property/indexer getters and setters.
Lambda conversion requires an explicitly declared delegate variable and a
single return; expression trees are excluded. Simple property accessor
conversion requires semantic binding to the property's own implicit backing
field and a setter or init accessor. Comments, directives, ref returns and
other unsupported cases are skipped. These settings are independent of the
SDK-backed EditorConfig command and do not import `.editorconfig` automatically.

## Parentheses and simple using declarations

```toml
[format.parentheses]
add_arithmetic_clarity = true
add_relational_clarity = true
add_other_binary_clarity = true
remove_simple_operand_parentheses = true

[format.expressions]
prefer_simple_using_statement = true
```

All default to false. The parentheses options add parentheses around selected
nested binary expressions or remove them from simple identifier and literal
operands of binary expressions. They skip comments and directives and are not
full equivalents of the EditorConfig rules. The using option only converts an
empty using block that is the last statement in its enclosing block, so disposal
remains at the end of that scope; other using statements are left unchanged.
Using declarations require C# 8 or newer, which loose-file formatting cannot infer.

The opt-in expression settings `prefer_extended_property_pattern`,
`prefer_implicit_lambda_parameters`, and `prefer_simplified_interpolation`
handle only narrow subsets: a single nested property pattern; explicitly typed
parameters exactly matching a declared delegate variable; and `ToString()` on
string literals inside interpolations, respectively. Comments and directives
are skipped. Expression-tree lambda targets and nullable string variables are
not rewritten. Extended property patterns require C# 10 or newer; Styly's
loose-file formatter cannot infer the project's language version.

### Configurable naming rules

The optional `[naming.interfaces]`, `[naming.types]`, and `[naming.members]`
tables independently configure syntax-only checks. Each has `severity` (`off`,
`suggestion`, `warning`, or `error`), `include_classes`, `include_structs`,
`include_interfaces`, `include_enums`, `include_methods`, `include_properties`,
`include_events`, and six `include_*` accessibility switches: `public`,
`internal`, `private`, `protected`, `protected_internal`, and
`private_protected`. `required_modifiers` is a list of C# modifier keywords;
`required_prefix`, `required_suffix`, `word_separator`, and `capitalization`
(`pascal_case`, `camel_case`, `upper_case`, `lower_case`, `any`) configure the
style. Each group starts with the corresponding kinds selected, all six
accessibilities enabled and severity `off`. Interfaces default to prefix `I`.

For example:

```toml
[naming.interfaces]
severity = "suggestion"
required_prefix = "I"
capitalization = "pascal_case"
include_private = false

[naming.members]
severity = "warning"
required_modifiers = ["static"]
```

These checks run only with `styly format --check`; every finding makes check fail,
regardless of its displayed severity. They do not rename or support VB and do
not import EditorConfig. Matching is syntax-based, excludes explicit interface
implementations, and uses a simple capitalization check rather than Roslyn's
full word-breaking rules. The old flat `[naming]` switches remain available.

### xUnit test-method naming

Test projects can opt into the test-method naming convention independently of
the general member rules. The scenario segment is optional:

```toml
[naming.test_methods]
severity = "error" # off (default), suggestion, warning, or error
style = "unit_of_work_scenario_expected_result"
```

For example, both `Create_ReturnsBadRequest` (unit of work and expected result)
and `Create_WithNullRequest_ReturnsBadRequest` (with a distinct scenario) are
valid. The rule accepts two or three nonempty segments, each using Styly's simple
PascalCase check (an uppercase first character and no underscores). It validates
the name's shape; it cannot determine whether a two-segment name's second part
is intended as a scenario or an expected result. The existing style value retains
the full three-part name for configuration compatibility. The rule applies to
methods with `Fact`/`Theory` attribute syntax, including their `Attribute`-suffixed
and qualified forms. When a semantic model can resolve an attribute, Styly checks
its xUnit identity and also recognizes attributes derived from xUnit's
`FactAttribute` or `TheoryAttribute`; a resolved non-xUnit attribute with the
same spelling is not treated as a test.

Enable this table in the test project's `.styly.toml` (or otherwise limit the
configuration's include patterns to the intended test files). Styly does not
currently infer test-project boundaries from a solution. The current project
loader does not load the target project's package references, so unresolved
attributes use the syntax fallback; aliases and custom attributes can require a
semantic project context for reliable discovery.

Recognized test methods are owned by this rule when it is enabled, so the
legacy and configurable generic member rules do not also reject their
underscores. Findings are reported by `styly format --check` with file, line, column,
and severity, and make the check fail. Plain `styly format` does not run the rule, and
Styly never renames test methods automatically.

Additional opt-in expression controls are `prefer_null_check_over_object_type_check`
(simple `x is object` outside lambdas), `prefer_if_over_boolean_conditional_return` (identifier condition and literal
Boolean branches only), `prefer_static_literal_local_functions` (parameterless
literal-returning local functions), `prefer_static_literal_lambdas` (literal
bodies assigned to explicit delegate variables), `prefer_coalesce_for_null_parameter`
(uncaptured by-value string parameters and string-literal fallback), and
`prefer_unbound_generic_in_nameof` (direct generic type arguments in `nameof`).
All skip comments and directives, and are deliberately narrower than the
corresponding EditorConfig styles. Static local functions require C# 8, static
lambdas C# 9, `is not null` C# 9, and unbound generic `nameof` C# 14 or newer.
Loose-file formatting cannot infer the project's language version.

### Additional conservative styles

All options below default to false. They are narrow, independent subsets of the
corresponding EditorConfig rules, not full replacements:

- `[format.modifiers]` `add_internal_to_top_level_types` makes implicit internal
  accessibility explicit on non-partial top-level classes, interfaces, structs,
  and enums. `prefer_readonly_empty_structs` handles only empty non-partial
  structs. `prefer_readonly_literal_struct_members` handles parameterless
  expression-bodied struct methods returning a literal. `prefer_readonly_unused_private_fields`
  handles private integer fields initialized with a literal and not otherwise
  referenced in the containing non-partial type. As with other readonly changes,
  reflection or external serialization can observe changed metadata.
- `[format.expressions]` `prefer_throw_expression_for_literal_return` folds an
  identifier-conditioned if/throw followed by a literal return.
  `discard_unused_invocation_results` discards resolved non-void method calls;
  `discard_unread_local_assignments` handles only unread integer locals assigned
  an integer-returning call. Both skip scopes containing an `_` identifier or where `_` resolves to a symbol.
- `prefer_null_conditional_for_string_length` rewrites a null test of an
  uncaptured by-value string parameter to `?.Length`; `prefer_index_for_last_string_character`
  handles that kind of parameter indexed by its length minus one.
  `prefer_range_for_literal_substring` handles in-bounds literal string
  `Substring` calls. These skip lambdas, unsupported targets, comments, and
  directives where applicable.

Index and range syntax requires C# 8 or newer; loose-file formatting cannot
infer the project's language version. Opt-in transformations should be
reviewed and tested for the consuming project.

### Preserving selected whitespace

`[format.whitespace.preservation]` can opt in to preserving selected gaps already
present in input:

```toml
[format.whitespace.preservation]
after_conditional_tokens = true
after_arrow = true
after_constructor_colon = true
between_closing_braces = true
after_block_statements = true
adjacent_statement_after_block = true
multiple_blank_lines = true
inline_if_invocation = true
```

All settings default to false. `inline_if_invocation` preserves only an existing
same-line invocation directly inside an `if` without `else`; it does not create
inline statements. Only whitespace-only gaps are preserved; comments, directives,
replaced tokens and unsupported constructs may prevent preservation. These opt-ins
overlap with, but do not fully implement, the experimental EditorConfig whitespace
rules. Explicit Styly spacing and syntax transformations can interact with these
preferences; review the resulting formatting.

`[format.usings]` `move_global_qualified_outside_namespace` moves namespace
imports only in a single-namespace file with no other imports, aliases,
directives, comments, nested namespaces, or member name references, and only
for `global::`-qualified imports. This avoids changing name binding; it does
not handle the full using-placement rule.

`[format.expressions]` `prefer_explicit_tuple_element_names` replaces `ItemN`
with the corresponding resolved explicit tuple name for simple receivers; it
skips `nameof`, lambdas, comments and unresolved symbols. The opt-in
`prefer_if_over_boolean_conditional_assignment` expands a conditional assignment
only when its target and condition are non-ref Boolean locals or parameters and
its branches are Boolean literals. Both are partial style implementations.

Additional opt-in partial styles include `[format.spacing]`
`indent_labels_one_level_less`, which outdents supported labels by four spaces,
and `[format.expressions]` `prefer_static_method_group` (unambiguous exact
static delegate targets), `prefer_inline_integer_out_variable` (single out-int
call), `prefer_integer_switch_expression` (a literal case and default),
`prefer_integer_or_pattern` (uncaptured integer-parameter equality tests), and
`prefer_tuple_swap_for_integers` (uncaptured by-value integer variables). These
skip comments/directives and many other valid cases. They do not infer language
versions: tuple syntax and out-variable declarations require C# 7; switch
expressions require C# 8; pattern `or` requires C# 9.

The opt-in expression controls `prefer_is_pattern_over_string_cast` and
`prefer_is_pattern_over_string_as_null_check` combine conservative tests and
casts of uncaptured by-value `object` parameters into string declaration
patterns. They check local-variable uses and name collisions and skip comments,
directives and unsupported scope patterns. `prefer_integer_field_object_initializer`
merges a literal integer field assignment into an immediately preceding
parameterless construction; `prefer_list_integer_collection_initializer`
merges one literal integer `List<int>.Add` into its construction. Both require
resolved symbols, matching local types and an uncaptured safe method, and skip
properties, volatile fields, comments, directives and other cases. These are
partial style implementations, not full EditorConfig parity. Object and
collection initializers change when the local receives the new object; Styly
limits the rewrite to avoid user callbacks between construction and assignment.

## Individual native checks

`styly format --check` can report additional C# findings without modifying source. Each
setting in `[checks]` accepts `off`, `suggestion`, `warning`, or `error`; the
reported severity is informational and **every enabled finding makes check
return 1**, including suggestions. All are off by default except `formatting`,
which defaults to `warning` and retains the existing nonzero exit on formatting
changes. Setting `formatting = "off"` ignores formatting differences for the
check exit status; it does not prevent ordinary `styly format` from formatting files.

```toml
[checks]
formatting = "warning"
avoid_primary_constructors = "suggestion"
prefer_top_level_entry_point = "suggestion"
prefer_dedicated_lock = "suggestion"
ignored_invocation_result = "warning"
prefer_collection_expression = "warning"
prefer_auto_property = "suggestion"
prefer_conditional_delegate_invocation = "suggestion"
namespace_matches_folder = "suggestion"
namespace_folder_root = "Example"
unused_private_static_parameter = "suggestion"
```

These are deliberately narrow checks, not full Roslyn diagnostic replacements.
Top-level checks cover simple global `Program.Main` declarations; lock checks
cover private readonly object fields used only as locks in the current file;
collection checks cover explicit integer array initializers; auto-property checks
cover simple private-field getters/setters in a non-partial class; delegate checks
cover uncaptured by-value parameters; unused-parameter checks cover private
static methods. Namespace checks compare a single namespace with the configured
root plus the directory relative to `.styly.toml`, skip invalid directory names,
and require a nonempty valid `namespace_folder_root`. They do not infer a
project's root namespace. A finding does **not** guarantee a safe refactoring;
no fixes are applied. These checks are independent of `.editorconfig`, do not
support VB or project-wide analyzer coverage, and do not replace `styly check`
(the separate SDK diagnostic command).

### Further checks and category overrides

`[checks]` also supports `prefer_deconstructed_tuple`, `prefer_local_function`,
`prefer_utf8_string_literal`, and `prefer_collection_count_over_any`, with the
same severity values and default `off`. These are report-only, narrow C# checks:
they cover simple tuple local access, parameterless literal-returning anonymous
methods used only as direct calls, UTF-8 encoding into `ReadOnlySpan<byte>`,
and `Enumerable.Any()` on a `List<T>`, respectively. Findings are suggestions to
review, not safe-fix guarantees; no source is changed.

```toml
[checks.categories]
default = "inherit"
style = "inherit"
performance = "inherit"
naming = "inherit"
```

Each category accepts `inherit`, `off`, `suggestion`, `warning`, or `error`.
A category override applies to *already enabled* native `styly format --check` findings;
it does not enable individual rules. Specific categories override `default`;
`inherit` falls back to `default`, and an individual rule set to `off` remains
off. Style applies to formatting and style findings, performance to the native
collection-count check, and naming to native naming findings. These controls do
not change the SDK analyzers used by the separate `styly check`/`styly fix`
commands, do not configure arbitrary analyzer categories, and do not read
EditorConfig. All enabled severities still make `--check` fail when reported.

### Indentation and operator placement

```toml
[format.whitespace]
indent_size = 2
indent_style = "spaces" # or "tabs"
tab_width = 4

[format.logical_expressions]
style = "multi_line"
operator_placement = "beginning_of_line" # or "end_of_line"
```

Indent size and tab width default to 4 and must be between 1 and 16. Custom
indentation maps the formatter's four-space indentation levels to the selected
size, using tab width for tab stops when tabs are selected; residual alignment
spaces remain. To avoid altering text or directive semantics, custom indentation
fails explicitly on files containing directives, structured trivia, multi-line
comments, or multi-line tokens. Default indentation remains available for those
files. This is a C# formatting subset, not full EditorConfig indentation support.
Operator placement applies only to multiline logical `&&`, `||`, `and`, and
`or` chains without comments or directives; other operators are unchanged.
