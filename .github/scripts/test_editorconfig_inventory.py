"""Keep the repository's EditorConfig coverage inventory complete and current."""
import re
import unittest
from pathlib import Path


ROOT = Path(__file__).resolve().parents[2]
ROW = re.compile(r'^\| `([^`]*)` \| `([^`]*)` \| `([^`]*)` \| (.+) \|$')


def configured_settings():
    values = {}
    scope = ""
    for raw in (ROOT / '.editorconfig').read_text(encoding='utf-8-sig').splitlines():
        line = raw.strip()
        if not line or line.startswith(('#', ';')):
            continue
        if line.startswith('[') and line.endswith(']'):
            scope = line
        elif '=' in line:
            key, value = (part.strip() for part in line.split('=', 1))
            values[(scope, key)] = value
    return values


def inventoried_settings():
    values = {}
    for line in (ROOT / 'docs/editorconfig-inventory.md').read_text(encoding='utf-8').splitlines():
        match = ROW.fullmatch(line)
        if match:
            scope, key, value, _ = match.groups()
            if (scope, key) in values:
                raise ValueError(f'duplicate inventory row: {scope} {key}')
            values[(scope, key)] = value
    return values


class EditorConfigInventoryTests(unittest.TestCase):
    def test_every_configured_setting_has_a_current_inventory_row(self):
        self.assertEqual(configured_settings(), inventoried_settings())


if __name__ == '__main__':
    unittest.main()
