import unittest

from resolve_release_version import resolve_version


class ResolveReleaseVersionTests(unittest.TestCase):
    def test_date_is_not_incremented(self):
        self.assertEqual(resolve_version('2026.12.7'), '2026.12.7')

    def test_same_day_rebuild_reuses_version(self):
        self.assertEqual(resolve_version('2026.12.7'), resolve_version('2026.12.7'))

    def test_explicit_version_is_preserved(self):
        self.assertEqual(resolve_version('2026.11.30'), '2026.11.30')

    def test_normalizes_leading_zeroes(self):
        self.assertEqual(resolve_version('2026.01.02'), '2026.1.2')

    def test_invalid_input(self):
        with self.assertRaises(ValueError):
            resolve_version('invalid')


if __name__ == '__main__':
    unittest.main()
