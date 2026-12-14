# Project formatting output

Run `styly` in a directory with a `.styly.toml` file (or beneath one) to format
matching files. In an interactive terminal, Styly shows a spinner while formatting.
Redirected output and verbose mode use a plain status line instead. Styly prints errors and a summary of checked, changed, unchanged,
and failed files. Use `styly --verbose` (or `-v`) to list changed and unchanged
files and print full exception details, including stack
traces, for failures. Exception details can contain local paths or other sensitive
information; review them before sharing. The single-file `styly format <file>` command
continues to report whether that file was changed.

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
