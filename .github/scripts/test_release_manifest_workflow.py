"""Exercise the actual manifest Bash step with mocked GitHub/git transports."""
import hashlib
import json
import os
from pathlib import Path
import shutil
import subprocess
import tempfile
import textwrap
import unittest

from test_update_scoop_manifests import SAMPLE_MANIFEST


@unittest.skipUnless(shutil.which("bash"), "requires Bash")
class ManifestWorkflowTests(unittest.TestCase):
    def run_manifest(self, mismatch=False):
        scripts = Path(__file__).resolve().parent
        workflow = (scripts.parent / "workflows/release.yml").read_text()
        step = workflow.split("      - name: Update the Scoop manifest\n", 1)[1]
        script = textwrap.dedent(step.split("        run: |\n", 1)[1])
        for expression, value in {
            "${{ github.event_name }}": "workflow_dispatch",
            "${{ github.event.release.tag_name }}": "",
            "${{ inputs.version }}": "",
            "${{ github.repository }}": "Vraxo/Styly",
        }.items():
            script = script.replace(expression, value)
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            (root / "bucket").mkdir()
            (root / "bucket/styly.json").write_text(SAMPLE_MANIFEST)
            target = root / ".github/scripts"
            target.mkdir(parents=True)
            shutil.copy(scripts / "update_scoop_manifests.py", target)
            bin_dir = root / "bin"
            bin_dir.mkdir()
            (bin_dir / "gh").write_text(textwrap.dedent('''\
                #!/usr/bin/env python3
                import hashlib, os, pathlib, sys
                args = sys.argv[1:]
                if args[:2] == ['release', 'download']:
                    name = args[args.index('--pattern') + 1]
                    directory = pathlib.Path(args[args.index('--dir') + 1])
                    data = b'rebuilt release ZIP'
                    if name.endswith('.sha256'):
                        data = (('0' * 64) if os.environ['MISMATCH'] == '1'
                                else hashlib.sha256(data).hexdigest()).encode()
                    (directory / name).write_bytes(data)
                elif args[:2] == ['pr', 'list']:
                    print('0')
                elif args[:2] == ['pr', 'create']:
                    print('Created manifest repair PR')
                else:
                    sys.exit(3)
                '''))
            (bin_dir / "git").write_text(textwrap.dedent('''\
                #!/bin/sh
                echo "$*" >> "$TEST_GIT_LOG"
                if [ "$1" = diff ]; then exit 1; fi
                if [ "$1" = ls-remote ]; then exit 2; fi
                exit 0
                '''))
            for command in bin_dir.iterdir():
                command.chmod(0o755)
            env = dict(os.environ, PATH=f"{bin_dir}{os.pathsep}{os.environ['PATH']}",
                       BUILT_VERSION="2026.12.7", MISMATCH="1" if mismatch else "0",
                       TEST_GIT_LOG=str(root / "git.log"))
            result = subprocess.run(["bash", "-e", "-c", script], cwd=root, env=env,
                                    text=True, capture_output=True)
            manifest = json.loads((root / "bucket/styly.json").read_text())
            log = (root / "git.log").read_text() if (root / "git.log").exists() else ""
            return result, manifest, log

    def test_replacement_updates_hash_and_opens_hash_specific_pr(self):
        result, manifest, git_log = self.run_manifest()
        self.assertEqual(result.returncode, 0, result.stdout + result.stderr)
        digest = hashlib.sha256(b"rebuilt release ZIP").hexdigest()
        self.assertEqual(manifest['version'], '2026.12.7')
        self.assertEqual(manifest['architecture']['64bit']['hash'], digest)
        self.assertIn(f"manifest-bump-v2026.12.7-{digest[:12]}", git_log)
        self.assertIn('Created manifest repair PR', result.stdout)

    def test_mismatched_sidecar_stops_before_editing_or_pushing(self):
        result, manifest, git_log = self.run_manifest(mismatch=True)
        self.assertNotEqual(result.returncode, 0)
        self.assertIn('ZIP and sidecar hashes differ', result.stderr)
        self.assertEqual(manifest['version'], '2026.12.4')
        self.assertEqual(git_log, '')
