"""Exercise the release upload step without publishing a real release."""
import os
from pathlib import Path
import shutil
import subprocess
import tempfile
import textwrap
import unittest


@unittest.skipUnless(shutil.which("bash"), "requires Bash")
class ReleasePublishWorkflowTests(unittest.TestCase):
    def run_publish(self, existing, draft=False):
        workflow = (Path(__file__).resolve().parent.parent / "workflows/release.yml").read_text()
        step = workflow.split("      - name: Create or replace release assets\n", 1)[1]
        script = textwrap.dedent(step.split("        run: |\n", 1)[1].split("\n  manifest:", 1)[0])
        script = script.replace("${{ steps.ver.outputs.version }}", "2026.12.14")
        script = script.replace("${{ steps.pack.outputs.name }}", "styly-2026.12.14-win-x64")
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            gh = root / "gh"
            gh.write_text(textwrap.dedent('''\
                #!/usr/bin/env python3
                import os, pathlib, sys
                args = sys.argv[1:]
                root = pathlib.Path(os.environ['TEST_DIR'])
                with (root / 'calls').open('a') as log:
                    log.write(' '.join(args) + '\\n')
                if args[:2] == ['release', 'list']:
                    print(os.environ['EXISTING'])
                elif args[:2] == ['release', 'view']:
                    draft = os.environ['DRAFT'] == '1' and not (root / 'published').exists()
                    invert = 'if .isDraft then' in ' '.join(args)
                    print('true' if draft != invert else 'false')
                elif args[:2] == ['release', 'edit']:
                    (root / 'published').touch()
                elif args[:2] not in (['release', 'create'], ['release', 'upload']):
                    sys.exit(2)
                '''))
            gh.chmod(0o755)
            env = dict(os.environ, PATH=f"{root}{os.pathsep}{os.environ['PATH']}",
                       TEST_DIR=str(root), EXISTING="1" if existing else "0",
                       DRAFT="1" if draft else "0", GITHUB_OUTPUT=str(root / "output"))
            result = subprocess.run(["bash", "-e", "-c", script], cwd=root, env=env,
                                    text=True, capture_output=True)
            calls = (root / "calls").read_text() if (root / "calls").exists() else ""
            output = (root / "output").read_text() if (root / "output").exists() else ""
            return result, calls, output

    def test_new_release_is_published_and_manifest_job_is_enabled(self):
        result, calls, output = self.run_publish(existing=False)
        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertIn('release create v2026.12.14', calls)
        self.assertNotIn('--draft', calls)
        self.assertIn('published=true', output)

    def test_existing_draft_is_published_after_upload(self):
        result, calls, output = self.run_publish(existing=True, draft=True)
        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertLess(calls.index('release upload'), calls.index('release edit'))
        self.assertIn('release edit v2026.12.14 --draft=false', calls)
        self.assertIn('published=true', output)

    def test_existing_published_release_keeps_notes_and_is_not_republished(self):
        result, calls, output = self.run_publish(existing=True)
        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertIn('release upload', calls)
        self.assertNotIn('release edit', calls)
        self.assertIn('published=true', output)
