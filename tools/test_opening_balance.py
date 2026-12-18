import contextlib
import io
from pathlib import Path
from tempfile import TemporaryDirectory
import unittest
from atlas_inventory import inventories,read_layout
from opening_balance import report


class OpeningTests(unittest.TestCase):
    def setUp(self):
        self.temp=TemporaryDirectory()
        self.addCleanup(self.temp.cleanup)
        self.file=Path(self.temp.name)/'sample.csv'

    def layout(self,rows):
        self.file.write_text('map,enabled,id,owner,kind,model,x,y,radius,hp,tower\n'+rows)
        return read_layout(self.file)

    def test_inventory(self):
        units=[dict(x=0,y=0,kind='building:fort_front',owner='blue',health_percent=100,ot=2),
               dict(x=1,y=0,kind='cannon:gun',owner='blue',health_percent=100,ot=3),
               dict(x=1,y=8,kind='cannon:gun',owner='blue',health_percent=100,ot=3),
               dict(x=4,y=1,kind='robot:sniper',owner='red',health_percent=100,ot=5)]
        self.assertEqual(inventories({'objects':units}),[[['gun'],[]],[[],['sniper']]])

    def test_changes(self):
        a='SM13_grid,0,1,Neutral,Cannon,gun,32,32,140,99,0\n'
        b='SM13_grid,1,1,Neutral,Cannon,gun,96,32,140,99,0\n'
        c='SM13_grid,1,2,Red,Robot,grunt,80,40,80,50,0\n'
        result=self.layout(a+b+c)['SM13'][1]
        self.assertTrue(result[1]['new'])
        self.assertEqual(result[0]['old'],[2,2])
        for bad in (a+c,a+b+b,a+b.replace('96','97'),a+b.replace('99','98'),a+b.replace('Neutral','Red')):
            with self.assertRaises(ValueError):self.layout(bad)

    def test_draws_and_pairs(self):
        rows=['map,level,seed,swap,enabled,winner']
        for seed in range(32):
            for swap in range(2):
                rows += [f'A,Skilled,{seed},{swap},0,Red',f'A,Skilled,{seed},{swap},1,Timeout']
        self.file.write_text('\n'.join(rows))
        buf=io.StringIO()
        with contextlib.redirect_stdout(buf):report([self.file])
        self.assertIn('review regression',buf.getvalue())
        for bad in (rows[:-1],rows+rows[-1:]):
            self.file.write_text('\n'.join(bad))
            with self.assertRaises(ValueError):report([self.file])


if __name__=='__main__':
    unittest.main()
