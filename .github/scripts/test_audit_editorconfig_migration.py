"""Test that a partial or broken audit cannot masquerade as a comparison."""
import importlib.util
import tomllib
import unittest
from unittest.mock import patch
from pathlib import Path

SCRIPT = Path(__file__).with_name('audit_editorconfig_migration.py')
spec = importlib.util.spec_from_file_location('migration_audit', SCRIPT)
audit = importlib.util.module_from_spec(spec)
spec.loader.exec_module(audit)


class AuditTests(unittest.TestCase):
    def test_sample_profile_and_expected_paths_stay_in_sync(self):
        profile = tomllib.loads(audit.PROFILE.read_text(encoding='utf-8'))
        self.assertEqual(tuple(profile['include']), audit.SAMPLE)
        self.assertTrue(all((audit.ROOT / name).is_file() for name in audit.SAMPLE))

    @patch.object(audit, "SAMPLE", ("a", "b", "c"))
    def test_native_check_distinguishes_findings_from_failed_runs(self):
        result = audit.styly_result(1, 'Done. 3 files checked, 2 would change, 1 unchanged, 0 failed.\n1 native check finding(s).')
        self.assertEqual(result['formatting_changes'], 2)
        self.assertEqual(audit.styly_result(1, 'Done. 3 files checked, 0 would change, 3 unchanged, 0 failed.\n1 native check finding(s).')['exit_code'], 1)
        for code, output in [(0, 'Done. 3 files checked, 1 would change, 2 unchanged, 0 failed.'),
                             (1, 'Done. 3 files checked, 1 would change, 1 unchanged, 1 failed.'),
                             (1, 'Done. 3 files checked, 0 would change, 3 unchanged, 0 failed.\n0 native check finding(s).'),
                             (1, 'error: workspace failed'), (1, 'Done. 2 files checked, 1 would change, 1 unchanged, 0 failed.')]:
            with self.subTest(code=code, output=output), self.assertRaises(RuntimeError):
                audit.styly_result(code, output)

    @patch.object(audit, "SAMPLE", ("a", "b", "c"))
    def test_format_requires_a_complete_successful_batch(self):
        self.assertEqual(audit.format_result(0, 'Done. 3 files checked, 2 changed, 1 unchanged, 0 failed.')['files_changed'], 2)
        for code, output in [(1, 'Done. 3 files checked, 2 changed, 1 unchanged, 0 failed.'),
                             (1, 'Done. 3 files checked, 2 would change (not written), 0 unchanged, 1 failed.'),
                             (0, 'Done. 2 files checked, 1 changed, 1 unchanged, 0 failed.')]:
            with self.subTest(code=code, output=output), self.assertRaises(RuntimeError):
                audit.format_result(code, output)

    @patch.object(audit, "SAMPLE", ("a.cs", "b.cs"))
    def test_coarse_location_matching_counts_duplicates_and_unmatched_findings(self):
        base = Path('/snapshot')
        sdk = ('/snapshot/a.cs(4,2): warning IDE0042: example\n'
               '/snapshot/a.cs(4,3): warning IDE0042: second\n'
               '/snapshot/b.cs(5,4): warning IDE0305: example')
        native = ('/snapshot/a.cs(4,1): warning: Consider deconstructing this tuple declaration.\n'
                  '/snapshot/b.cs(6,1): warning: Consider a collection expression for this Enumerable.ToArray return; review enumeration, allocation and runtime type semantics.')
        result = audit.compare_finding_lines(base, sdk, native, 2)['rules']
        self.assertEqual(result['IDE0042']['same_file_and_line'], 1)
        self.assertEqual(result['IDE0042']['sdk_unmatched_locations'][0]['count'], 1)
        self.assertEqual(result['IDE0305']['same_file_and_line'], 0)
        self.assertEqual(result['IDE0305']['native_unmatched_locations'][0]['line'], 6)
        with self.assertRaises(RuntimeError):
            audit.compare_finding_lines(base, sdk, native, 3)

    def test_sdk_failure_cannot_be_mistaken_for_drift(self):
        self.assertEqual(audit.sdk_result(0, 'Complete.')['diagnostic_lines'], 0)
        self.assertEqual(audit.sdk_result(2, 'C.cs(1,1): error WHITESPACE: Fix whitespace.\nC.cs(2,1): error IDE0044: Add readonly.')['diagnostic_lines'], 2)
        for code, output in [(2, 'workspace could not load'), (2, 'error IDE0044: example\nerror MSB1234: project load failed'), (1, 'error IDE0044: example'), (0, 'error IDE0044: example')]:
            with self.subTest(code=code, output=output), self.assertRaises(RuntimeError):
                audit.sdk_result(code, output)


if __name__ == '__main__':
    unittest.main()
