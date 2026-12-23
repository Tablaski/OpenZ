"""Run from the root with python -m unittest discover -s tools -p 'test_minimap*.py'."""
from pathlib import Path
import unittest
from atlas_catalog import discover
from minimap_balance import run
from atlas_inventory import inventories
import json,re

class CoverageTests(unittest.TestCase):
    def test_resources(self):
        entries,missing=discover()
        active={m['id'] for m in entries if not m['archive']}
        self.assertIn('SM17V2',active)
        self.assertTrue({'L02','L07','L10','L16','L17','L18'} <= active.union(missing))
        self.assertEqual(len(entries),len({m['id'] for m in entries}))
        for resource in Path('aimaps/Resources/OpenZ/Maps').glob('*_grid.json'):
            self.assertIn(resource.name.removesuffix('_grid.json'),active)

    def test_teams(self):
        grids={m['id']:m for m in discover()[0]}
        for key,seats in [('SM17V2',2),('SMP03M10',3),('SMP04M08',4),('SMP08M01',8)]:
            with self.subTest(key=key):
                m=run(grids[key])
                self.assertEqual(len(m['teams']),seats)
                self.assertEqual(len(m['before']),seats)
                self.assertLessEqual(m['test'][1],m['test'][0])
                self.assertLessEqual(max(m['after'])-min(m['after']),max(m['before'])-min(m['before']))
                for o in m['items']:
                    self.assertEqual(len(o['t']),seats)
                    if o['s']<0:self.assertNotIn('peer',o)
                for o in m['add']:
                    self.assertNotEqual(o['s'],m['items'][o['src']]['s'])
                    self.assertEqual(o['k'],m['items'][o['src']]['k'])
                if key=='SM17V2':
                    self.assertEqual(len(m['items']),23)
                    self.assertEqual(m['inventory'],inventories(json.loads(grids[key]['grid'].read_text())))
                    self.assertTrue(any(o['k']=='howitzer' and o['s']==0 for o in m['add']))

    def test_template(self):
        html=Path(__file__).with_name('minimap_balance.html').read_text(encoding='utf-8')
        markup,script=html.split('<script>')
        ids=re.findall('id="([^"]+)"',markup)
        self.assertEqual(len(ids),len(set(ids)))
        self.assertFalse(set(re.findall(r"\$\('([^']+)'\)",script))-set(ids))
