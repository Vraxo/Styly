"""Read-only, small-sample migration audit; not a parity or replacement test."""
import argparse
from collections import Counter
import json
import difflib
import os
import re
import shutil
import subprocess
import tempfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
PROFILE = ROOT / '.github/editorconfig-migration-audit.toml'
SAMPLE = (
    'Styly/Checks/NativeChecks.cs',
    'Styly/Modifier/PrivateReadonlyFieldRewriter.cs',
    'Styly.Tests/Checks/NativeChecksTests.cs',
    'Styly/Cli/ProjectFormatCommand.cs',
    'Styly/Core/CodeFormatter.cs',
    'Styly.Tests/Cli/ProjectSemanticContextTests.cs',
)
SUMMARY = re.compile(r'Done\. (\d+) files checked, (\d+) would change, (\d+) unchanged, (\d+) failed\.')
FORMAT_SUMMARY = re.compile(r'Done\. (\d+) files checked, (\d+) changed, (\d+) unchanged, (\d+) failed\.')
SDK_DIAGNOSTIC = re.compile(r'\b(?:error|warning)\s+(WHITESPACE|[A-Z]+\d+)\s*:', re.I)
SDK_INFRASTRUCTURE_ERROR = re.compile(r'\b(?:error\s+(?:MSB|NETSDK|NU)\d+|unhandled exception|unable to (?:load|resolve)|could not (?:load|resolve))', re.I)
NATIVE_FINDINGS = re.compile(r'(\d+) native check finding\(s\)\.')


def styly_result(code, output):
    match = SUMMARY.search(output)
    if not match:
        raise RuntimeError('Styly did not produce a parseable check summary')
    checked, changed, unchanged, failed = map(int, match.groups())
    if checked != len(SAMPLE) or failed or checked != changed + unchanged or code not in (0, 1):
        raise RuntimeError(f'Styly audit incomplete: {match.group(0)} (exit {code})')
    native = NATIVE_FINDINGS.search(output)
    if not native:
        raise RuntimeError('Styly did not report enabled native-check findings')
    native_findings = int(native.group(1))
    if (code == 0) != (changed == 0 and native_findings == 0):
        raise RuntimeError('Styly exit code does not match formatting changes and native findings')
    return {'exit_code': code, 'files_checked': checked, 'formatting_changes': changed,
            'native_findings': native_findings, 'unchanged': unchanged, 'failed': failed}


def format_result(code, output):
    match = FORMAT_SUMMARY.search(output)
    if not match:
        raise RuntimeError('Styly did not produce a successful formatting summary')
    checked, changed, unchanged, failed = map(int, match.groups())
    if code != 0 or checked != len(SAMPLE) or failed or checked != changed + unchanged:
        raise RuntimeError(f'Styly formatting incomplete: {match.group(0)} (exit {code})')
    return {'files_checked': checked, 'files_changed': changed, 'unchanged': unchanged}


def sdk_result(code, output):
    rules = Counter(rule.upper() for rule in SDK_DIAGNOSTIC.findall(output))
    findings = sum(rules.values())
    if SDK_INFRASTRUCTURE_ERROR.search(output) or code not in (0, 2) or (code != 0 and findings == 0) or (code == 0 and findings):
        raise RuntimeError(f'SDK format did not complete normally (exit {code}, diagnostic lines {findings})')
    return {'exit_code': code, 'diagnostic_lines': findings, 'diagnostic_lines_by_rule': dict(sorted(rules.items()))}


# These messages identify the deliberately narrow checks enabled in the audit
# profile, not complete implementations of the corresponding SDK rules.
NATIVE_RULES = {
    'Avoid throwing System.Exception directly; choose a specific exception.': 'CA2201',
    'Consider deconstructing this tuple declaration.': 'IDE0042',
    'Consider explicitly handling the missing enum switch cases.': 'IDE0010',
    'Consider adding a default case to this enum switch.': 'IDE0010',
    'Consider explicitly handling the missing enum switch expression arms.': 'IDE0072',
    'Consider a collection expression for this Enumerable.ToArray return; review enumeration, allocation and runtime type semantics.': 'IDE0305',
    'Consider the xUnit Assert.Single predicate overload instead of filtering with Enumerable.Where.': 'XUNIT2031',
    'Consider passing the current xUnit test cancellation token to this invocation.': 'XUNIT1051',
}
SDK_LOCATION = re.compile(r'^(.*?)\((\d+),(\d+)\):\s+(?:error|warning)\s+([A-Z]+\d+):', re.I)
NATIVE_LOCATION = re.compile(r'^(.*?)\((\d+),(\d+)\):\s+(?:error|warning|suggestion):\s+(.*)$', re.I)


def compare_finding_lines(snapshot, sdk_log, native_log, expected_native):
    """Coarse same-rule/file/line overlap; not diagnostic or semantic equivalence."""
    sdk, native = Counter(), Counter()
    unknown = []

    def key(match, rule):
        try:
            relative = Path(match.group(1)).relative_to(snapshot).as_posix()
        except ValueError:
            return None
        return (rule, relative, int(match.group(2))) if relative in SAMPLE else None

    for line in sdk_log.splitlines():
        match = SDK_LOCATION.match(line)
        if match and match.group(4).upper() in NATIVE_RULES.values():
            location = key(match, match.group(4).upper())
            if location:
                sdk[location] += 1
    parsed_native = 0
    for line in native_log.splitlines():
        match = NATIVE_LOCATION.match(line)
        if not match:
            continue
        location = key(match, NATIVE_RULES.get(match.group(4), 'UNKNOWN'))
        if not location:
            continue
        parsed_native += 1
        if location[0] == 'UNKNOWN':
            unknown.append(match.group(4))
        else:
            native[location] += 1
    if parsed_native != expected_native:
        excerpt = native_log[:3000].replace('%', '%25').replace('\r', '%0D').replace('\n', '%0A')
        print('::notice::Native output excerpt: ' + excerpt, flush=True)
        raise RuntimeError(f'Could not parse all native findings ({parsed_native}/{expected_native})')
    by_rule = {}
    for rule in sorted(set(NATIVE_RULES.values())):
        sdk_rule = Counter({k: v for k, v in sdk.items() if k[0] == rule})
        native_rule = Counter({k: v for k, v in native.items() if k[0] == rule})
        by_rule[rule] = {'sdk_lines': sum(sdk_rule.values()), 'native_lines': sum(native_rule.values()),
                         'same_file_and_line': sum((sdk_rule & native_rule).values()),
                         'sdk_unmatched_locations': [{'file': k[1], 'line': k[2], 'count': count} for k, count in sorted((sdk_rule - native_rule).items())],
                         'native_unmatched_locations': [{'file': k[1], 'line': k[2], 'count': count} for k, count in sorted((native_rule - sdk_rule).items())]}
    return {'method': 'same rule, file and line only; columns and semantic equivalence are not checked',
            'rules': by_rule, 'unclassified_native_messages': sorted(unknown)}


def run(args, cwd, timeout):
    env = dict(os.environ, MSBUILDDISABLENODEREUSE='1', DOTNET_CLI_USE_MSBUILD_SERVER='0', DOTNET_NOLOGO='1')
    result = subprocess.run(args, cwd=cwd, env=env, stdout=subprocess.PIPE, stderr=subprocess.STDOUT,
                            text=True, errors='replace', timeout=timeout, check=False)
    return result.returncode, result.stdout


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--output', required=True, help='Directory for audit logs and JSON summary')
    parser.add_argument('--styly', required=True, help='Built Styly.dll from this checkout')
    args = parser.parse_args()
    output = Path(args.output).resolve()
    output.mkdir(parents=True, exist_ok=True)
    styly = Path(args.styly).resolve(strict=True)
    # Only tracked files are copied. Neither formatter operates in the checkout.
    tracked = subprocess.check_output(['git', 'ls-files', '-z'], cwd=ROOT).split(b'\0')
    with tempfile.TemporaryDirectory(prefix='styly-migration-audit-') as temporary:
        snapshot = Path(temporary)
        for entry in filter(None, tracked):
            relative = Path(os.fsdecode(entry))
            source = ROOT / relative
            if source.is_symlink() or not source.is_file():
                raise RuntimeError(f'Unsupported tracked file in snapshot: {relative}')
            target = snapshot / relative
            target.parent.mkdir(parents=True, exist_ok=True)
            shutil.copy2(source, target)
        shutil.copyfile(PROFILE, snapshot / '.styly.toml')
        for relative in SAMPLE:
            if not (snapshot / relative).is_file():
                raise RuntimeError(f'Missing sample file: {relative}')
        originals = {name: (snapshot / name).read_bytes() for name in SAMPLE}
        code, restore_log = run(['dotnet', 'restore', 'Styly.slnx'], snapshot, 180)
        (output / 'restore.log').write_text(restore_log, encoding='utf-8')
        if code:
            raise RuntimeError(f'Snapshot restore failed (exit {code}); see restore.log')
        sdk_code, sdk_log = run(['dotnet', 'format', 'Styly.slnx', '--no-restore', '--verify-no-changes',
                                 '--severity', 'info', '--include', *SAMPLE], snapshot, 360)
        (output / 'sdk.log').write_text(sdk_log, encoding='utf-8')
        native_code, native_log = run(['dotnet', str(styly), '--solution', 'Styly.slnx', '--check'], snapshot, 600)
        (output / 'styly.log').write_text(native_log, encoding='utf-8')
        for name, original in originals.items():
            if (snapshot / name).read_bytes() != original:
                raise RuntimeError(f'Check unexpectedly modified {name}')
        sdk_before = sdk_result(sdk_code, sdk_log)
        native_before = styly_result(native_code, native_log)
        # Only after both checks have been verified read-only, format the
        # disposable copy and repeat both checks against the resulting files.
        format_code, format_log = run(['dotnet', str(styly), '--solution', 'Styly.slnx'], snapshot, 600)
        (output / 'styly-format.log').write_text(format_log, encoding='utf-8')
        formatted = format_result(format_code, format_log)
        first_pass = {name: (snapshot / name).read_bytes() for name in SAMPLE}
        sdk_after_code, sdk_after_log = run(['dotnet', 'format', 'Styly.slnx', '--no-restore', '--verify-no-changes',
                                             '--severity', 'info', '--include', *SAMPLE], snapshot, 360)
        (output / 'sdk-after.log').write_text(sdk_after_log, encoding='utf-8')
        native_after_code, native_after_log = run(['dotnet', str(styly), '--solution', 'Styly.slnx', '--check'], snapshot, 600)
        (output / 'styly-after.log').write_text(native_after_log, encoding='utf-8')
        native_after = styly_result(native_after_code, native_after_log)
        for name, original in first_pass.items():
            if (snapshot / name).read_bytes() != original:
                raise RuntimeError(f'Post-format check unexpectedly modified {name}')
        # Make the SDK's line/column findings actionable even where
        # workflow artifacts cannot be downloaded. Restrict reads to the sample.
        diagnostic_location = re.compile(r'^(.*?)\((\d+),(\d+)\):\s+(?:warning|error)\s+(WHITESPACE|[A-Z]+\d+):', re.I)
        excerpts = []
        for line in sdk_after_log.splitlines():
            match = diagnostic_location.match(line)
            if not match:
                continue
            path = Path(match.group(1))
            try:
                relative = path.relative_to(snapshot).as_posix()
            except ValueError:
                continue
            if relative not in first_pass:
                continue
            lines = first_pass[relative].decode('utf-8-sig').splitlines()
            line_no, column = int(match.group(2)), int(match.group(3))
            if 1 <= line_no <= len(lines):
                source_line = lines[line_no - 1]
                start = max(0, column - 41)
                excerpts.append(f'{match.group(4)} {relative}:{line_no}:{column}: ' + repr(source_line[start:column + 39]))
        second_code, second_log = run(['dotnet', str(styly), '--solution', 'Styly.slnx'], snapshot, 600)
        (output / 'styly-second-format.log').write_text(second_log, encoding='utf-8')
        second = format_result(second_code, second_log)
        diffs = []
        for name, before in first_pass.items():
            after = (snapshot / name).read_bytes()
            if before != after:
                diffs.extend(difflib.unified_diff(before.decode('utf-8-sig').splitlines(keepends=True),
                                                  after.decode('utf-8-sig').splitlines(keepends=True),
                                                  fromfile=name + ' (first pass)', tofile=name + ' (second pass)'))
        diff = ''.join(diffs)
        (output / 'styly-second-pass.diff').write_text(diff, encoding='utf-8')
        # GitHub caps annotations per step. Bundle each bounded excerpt in a
        # single annotation; the full logs and diff remain in the artifact.
        def notice(label, text):
            escaped = text.replace('%', '%25').replace('\r', '%0D').replace('\n', '%0A')
            print('::notice::' + label + escaped)
        notice('Diagnostic context: ', '\n'.join(excerpts)[:10000])
        notice('Second pass diff: ', '\n'.join(diff.splitlines()[:100])[:12000])
        notice('SDK after Styly: ', '\n'.join(line for line in sdk_after_log.splitlines()
                                                if SDK_DIAGNOSTIC.search(line))[:10000])
        overlap = compare_finding_lines(snapshot, sdk_after_log, native_after_log, native_after['native_findings'])
        report = {'scope': f'{len(SAMPLE)} selected C# files only; not repository-wide parity', 'sample': SAMPLE,
                  'before': {'sdk': sdk_before, 'styly': native_before}, 'styly_format': formatted,
                  'after': {'sdk': sdk_result(sdk_after_code, sdk_after_log), 'styly': native_after},
                  'second_styly_format': second, 'location_comparison': overlap,
                  'note': 'SDK diagnostic lines and Styly changed files/findings are not comparable counts.'}
        text = json.dumps(report, indent=2) + '\n'
        (output / 'report.json').write_text(text, encoding='utf-8')
        print(text)


if __name__ == '__main__':
    main()
