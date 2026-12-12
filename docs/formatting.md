# Project formatting output

Run `styly` in a directory with a `.styly.toml` file (or beneath one) to format
matching files. Styly prints changed files and errors, followed by a summary of
checked, changed, unchanged, and failed files. Use `styly --verbose` (or `-v`)
to also list each unchanged file. The single-file `styly format <file>` command
continues to report whether that file was changed.
