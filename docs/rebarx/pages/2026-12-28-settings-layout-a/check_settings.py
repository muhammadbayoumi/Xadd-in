"""Check the study's contract against the column test, the actual table and the approved catalog.

They are read as they were at the study's baseline: the code goes on, and the study does not follow it.
The name keeps it out of CI's own run, whose checkout does not hold that commit.
"""
import json
import re
import subprocess
import unittest
from collections import Counter
from pathlib import Path
from xml.etree import ElementTree


HERE = Path(__file__).resolve().parent
BASELINE = '723e5d27'
REBARX = 'modules/rebarx/'


def at_baseline(path):
    shown = subprocess.run(['git', 'show', BASELINE + ':' + path], cwd=HERE, capture_output=True, check=True)
    return shown.stdout.decode('utf-8-sig').replace('\r\n', '\n')


DATA = (HERE / 'data.js').read_text(encoding='utf-8')
ROWS = [json.loads(line.strip().rstrip(',')) for line in DATA.splitlines()
        if line.lstrip().startswith('{"name":')]
TABLES = at_baseline(REBARX + 'mbi.rebarx.project/RebarXTables.cs')
SCHEMA = TABLES.split('Settings = Add(', 1)[1].split('PileTypes = Add(', 1)[0]
TEST = at_baseline('tests/RebarX.UI.Tests/TableDefinitionTests.cs')
SPEC = TEST.split('[PileTables.Settings] = new[]', 1)[1].split('},', 1)[0]


class LayoutTest(unittest.TestCase):
    def test_each_column_once_with_the_same_kind_unit_and_choices(self):
        columns = [line.split(' | ') for line in re.findall(r'^\s*"([^"]+)"', SPEC, re.M)]
        names = [col[0] for col in columns]
        self.assertIn('Spiral and rings 75 mm from head', names)
        placed = [r['name'] for r in ROWS if r['type'] != 'Fixed']
        expected = names if 'Legal owner' in names else names + ['Legal owner']
        self.assertEqual(Counter(placed), Counter(expected))
        self.assertEqual(len(set(placed)), len(placed))
        for name, kind, required, unit, *choices in columns:
            row = next(r for r in ROWS if r['name'] == name)
            with self.subTest(name=name):
                self.assertEqual(row['type'], kind)
                self.assertEqual(row.get('unit', ''), unit)
                self.assertEqual(row.get('required', False), required == 'required')
                self.assertEqual(row.get('choices', []), choices[0].split('; ') if choices else [])

    def test_actual_table_size_and_debug_switch(self):
        # Count constructors independently of the snapshot test. Match the table
        # factory's first argument to the build switch, then look up its header.
        block = SCHEMA.split('new Column[]', 1)[1].split('});', 1)[0]
        cols = re.findall(r'^\s*(?:Number|Option<\w+>|Text|Flag|new Column)\((?:PileTables\.)?(\w+)', block, re.M)
        names = re.findall(r'^\s*"([^"|]+) \| ', SPEC, re.M)
        # LegalOwnerColumn may be inlined when the project starts saving it.
        if re.search(r'^\s*LegalOwnerColumn\b', block, re.M):
            names.remove('Legal owner')
        self.assertEqual(len(cols), len(names))
        gated = TABLES.split('[PileTables.Settings] = new HashSet<string>', 1)[1].split('}', 1)[0]
        debug = set(re.findall(r'PileTables\.(\w+)', gated))
        self.assertEqual({name for c, name in zip(cols, names) if c in debug},
                         {r['name'] for r in ROWS if r.get('debug')})

    def test_legal_owner_and_fixed_rows(self):
        names = [r['name'] for r in ROWS]
        owner = ROWS[names.index('Project') + 1]
        self.assertEqual(owner['name'], 'Legal owner')
        self.assertIn('Legal owner', DATA.split('id: "title"', 1)[1].split('] }', 1)[0])
        roles = re.findall(r'case PartyRole\.\w+: return "([^"]+)";', TABLES)
        self.assertEqual(6, len(roles))
        self.assertEqual(roles, owner['choices'])
        self.assertEqual('Contractor', owner['blank'])
        self.assertEqual({'Minimum lap', 'Steel density, ρ', 'Bar mass, μ'},
                         {r['name'] for r in ROWS if r['type'] == 'Fixed'})

    def test_joint_catalog_is_not_the_project_dropdown(self):
        field = ElementTree.fromstring(at_baseline(REBARX + 'mbi.rebarx.project/Settings/Approved.xml')).find('field[@id="joint"]')
        details = json.JSONDecoder().raw_decode(DATA.split('const details = ', 1)[1])[0]
        self.assertEqual(field.attrib['decision'], 'D1.7')
        self.assertEqual([dict(id=x.get('id'), label=x.get('label'), scope=x.get('applicability'))
                          for x in field.findall('option')], details)
        row = next(r for r in ROWS if r['name'] == 'Spiral at a cage joint')
        self.assertFalse({x['label'] for x in details if x['scope'] == 'conditional'} & set(row['choices']))

    def test_every_warning_rule_once_including_the_protected_list(self):
        source = at_baseline(REBARX + 'mbi.rebarx.core/Issues.cs')
        rules = source.split('public static class PileRules', 1)[1].split('\n    }', 1)[0]
        ids = re.findall(r'public const string \w+ = "([^"]+)"', rules)
        text = (HERE / 'warnings.js').read_text(encoding='utf-8')
        rows = json.JSONDecoder().raw_decode(text.split('const warningRules = ', 1)[1])[0]
        self.assertEqual(60, len(ids))
        self.assertEqual(Counter(ids), Counter(r['rule'] for r in rows))
        self.assertEqual(7, len({r['group'] for r in rows}))
        self.assertTrue(all(r['title'] and r['when'] for r in rows))
        always = 'V-01 V-02 V-03 V-04 Z-02 Z-05 Z-08 F-01 K-01 K-07 K-08 P-01 P-02 C-01 C-02 C-03 C-06'
        self.assertEqual(set(always.split()), {r['rule'] for r in rows if r.get('always')})
        self.assertEqual({'K-04', 'K-05', 'K-06', 'K-11', 'P-08'},
                         {r['rule'] for r in rows if r.get('info')})

    def test_all_colour_roles_match_the_pinned_packs(self):
        packs = at_baseline('platform/mbi.platform/DesignSystem/Generated/OxygenTokens.g.cs')
        styles = (HERE / 'oxygen.css').read_text(encoding='utf-8')
        themes = re.findall(r'data-theme="([^"]+)"\] \{([^}]+)', styles)
        self.assertEqual(4, len(themes))
        for name, declarations in themes:
            pack = packs.split('"' + name + '"', 1)[1].split('new ThemeColors(', 1)[1].split(')', 1)[0]
            for role, colour in re.findall(r'--(\w+): #([A-F0-9]+);', declarations):
                argb = (colour[6:] or 'FF') + colour[:6]
                self.assertIn(role + ': 0x' + argb, pack)


if __name__ == '__main__':
    unittest.main()
