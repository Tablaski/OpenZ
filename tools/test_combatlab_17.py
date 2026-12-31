"""Regression tests against the checked-in AI references. All bands below are synthetic."""
import io
from pathlib import Path
import unittest
import zlib

import combatlab_17 as lab


class CombatLab17Test(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        sim = Path(__file__).resolve().parents[1] / 'source/Assets/OpenZ/Scripts/Sim'
        cls.roster, cls.source, cls.data = lab.read_tables(sim)

    def test_coverage(self):
        lab.audit(self.roster, self.data)

    def test_offsets(self):
        def pair(a, b, count):
            return a * (2 * count - a + 1) // 2 + b - a

        def team(a, b):
            return pair(self.roster.index(a), self.roster.index(b), lab.GROUP)

        count = 0
        for (a, b, c, d, placement), offset in lab.groups(self.roster):
            other = team(c, d)
            match = (lab.GROUP * lab.PAIRS + pair(team(a, b), other, lab.PAIRS)
                     if b else self.roster.index(a) * lab.PAIRS + other)
            self.assertEqual(offset, lab.START + match * 6 + int(placement))
            count += 1
        self.assertEqual(count, lab.STRIDE)

    def merge(self, rows):
        csv = io.StringIO(','.join(lab.FIELDS) + '\n' + rows)
        return lab.merge(self.roster, self.source, self.data, csv)

    def test_roundtrip(self):
        empty = self.data.copy()
        empty[lab.START + lab.STRIDE:lab.START + 2 * lab.STRIDE] = bytes([255]) * lab.STRIDE
        keys = list(lab.pending(self.roster, empty, False))
        self.assertEqual(len(keys), 77292)
        self.assertTrue(all(lab.NEW.intersection(k[:4]) and k[:2] != k[2:4] for k in keys))
        key = keys[0]
        offset = dict(lab.groups(self.roster))[key] + lab.STRIDE
        row = ','.join(key) + ',7,2,test\n'
        candidate = lab.merge(self.roster, self.source, empty,
                              io.StringIO(','.join(lab.FIELDS) + '\n' + row))
        empty[offset] = 0x27
        self.assertEqual(zlib.decompress(lab.blob(candidate, 'Payload'), -15), empty)
        self.assertEqual(lab.blob(candidate, 'HitAndRunLosses'), lab.blob(self.source, 'HitAndRunLosses'))

    def test_reject_invalid(self):
        prefix = 'hovercraft,,grunt,generalbike,0,'
        valid = prefix + '7,2,test\n'
        for rows in (valid * 2, prefix + '9,2,test', prefix + '7,2,', prefix + ',,', 'x,,,z,0,7,2,test'):
            with self.assertRaises(ValueError):
                self.merge(rows)


if __name__ == '__main__':
    unittest.main()
