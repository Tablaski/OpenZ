"""Audit OpenZ 1.7 CombatLab references and exchange road group cells as CSV.

Run python tools/combatlab_17.py --pending road.csv to list unmeasured
formations involving either new vehicle. Use --all-road for the entire roster.
Rows follow GroupReference's canonical side order. Placement is the native
FormationPlacement index (0..5). Supply CombatLab's final two win bands
(0..10) and a run id for each measured row, then use --measured results.csv
--output candidate.cs. Review the candidate before replacing the data file.
No simulator or statistical estimator is implemented here.
"""
import argparse
import base64
import csv
from itertools import combinations_with_replacement, product
from pathlib import Path
import re
import textwrap
import zlib

NEW = {'hovercraft', 'generalbike'}
FIELDS = 'a1 a2 b1 b2 placement a_band b_band run_id'.split()
SOLO = 33
GROUP = 23
PAIRS = GROUP * (GROUP + 1) // 2
START = 6 * SOLO**2 + 18 * GROUP**2
STRIDE = 6 * (GROUP * PAIRS + PAIRS * (PAIRS + 1) // 2)
MISSING = 255


def require(test, message):
    if not test:
        raise ValueError(message)


def blob(source, name):
    block = source.split('const string ' + name + ' =', 1)[1].split(';', 1)[0]
    return base64.b64decode(''.join(re.findall(r'"([^"]*)"', block)), validate=True)


def read_tables(sim):
    reference = (sim / 'ZAi2026.DuelReference.cs').read_text(encoding='utf-8-sig')
    source = (sim / 'ZAi2026.CombatTables.Data.cs').read_text(encoding='utf-8-sig')
    reader = (sim / 'ZAi2026.CombatTables.cs').read_text(encoding='utf-8-sig')
    require('MobileRoster = 19' in reader and 'GroupRoster = MobileRoster + 4' in reader
            and 'SoloRoster = GroupRoster + 10' in reader, 'Unexpected roster layout')
    names = re.findall(r'"([^"]+)" => (\d+),', reference.split('static int DuelTypeIndex')[1].split('};')[0])
    roster = [name for name, index in sorted(names, key=lambda x: int(x[1]))]
    require(len(set(roster)) == SOLO and set(map(str, range(SOLO))) == {i for _, i in names}
            and set(roster[17:19]) == NEW, 'Invalid 1.7 unit indices')
    for table in ('duelResults', 'hitAndRunMatchups'):
        block = reference.split(table + ' = {')[1].split('};')[0]
        rows = re.findall(r'{([^}]+)},\s*// (\S+)', block)
        require([name for _, name in rows] == roster, table + ' row order')
        for i, (values, name) in enumerate(rows):
            cells = list(map(int, values.split(',')))
            require(len(cells) == SOLO, table + ' width')
            if table == 'duelResults':
                require(all((v == -128) == (i == j) for j, v in enumerate(cells)
                            if name in NEW or roster[j] in NEW), 'Missing duel ' + name)
            else:
                require(all(0 <= v <= 25700 and v % 256 <= 100 for v in cells), 'Invalid HNR ' + name)
    require(len(blob(source, 'HitAndRunLosses')) == (3 * SOLO**2 + 7) // 8, 'HNR flags')
    data = bytearray(zlib.decompress(blob(source, 'Payload'), -15))
    require(len(data) == START + 3 * STRIDE, 'Unexpected payload length')
    return roster, source, data


def groups(roster):
    pairs = list(combinations_with_replacement(roster[:GROUP], 2))
    matchups = list(product([(name, '') for name in roster[:GROUP]], pairs))
    matchups.extend(combinations_with_replacement(pairs, 2))
    for i, (left, right) in enumerate(matchups):
        for placement in range(6):
            yield left + right + (str(placement),), START + i * 6 + placement


def audit(roster, data):
    water = set(roster[:7] + ['bizon', 'hovercraft'])
    for terrain, label in enumerate(('ground', 'road', 'water')):
        allowed = water if terrain == 2 else set(roster)
        for mode, i, j in product(range(2), range(SOLO), range(SOLO)):
            a, b = roster[i], roster[j]
            if {a, b} <= allowed and NEW.intersection((a, b)):
                cell = data[((terrain * 2 + mode) * SOLO + i) * SOLO + j]
                require((cell >> 4) + (cell & 15) <= 10, f'{label} solo {mode} {a} {b}')
        for state, i, j in product((0, 1, 2, 3), range(19), range(GROUP)):
            a, b = roster[i], roster[j]
            if {a, b} <= allowed and NEW.intersection((a, b)):
                crippled, band = int(state > 0), max(0, state - 1)
                page = (crippled * 3 + terrain) * 3 + band
                cell = data[6 * SOLO**2 + (page * GROUP + i) * GROUP + j]
                require(cell <= 10, f'{label} escape {state} {a} {b}')
        total = missing = 0
        for key, index in groups(roster):
            if not NEW.intersection(key[:4]) or not set(key[:4]) <= allowed | {''}:
                continue
            total += 1
            cell = data[index + terrain * STRIDE]
            if cell == MISSING:
                missing += 1
            else:
                require((cell >> 4) + (cell & 15) <= 10, str(key))
        print(f'{label}: solo/HNR and escape OK, group slots {total-missing}/{total}')
        require(terrain == 1 or not missing, label + ' group coverage')


def pending(roster, data, all_road):
    for key, index in groups(roster):
        # GroupReference deliberately bypasses identical pairs.
        if key[:2] == key[2:4]:
            continue
        if (all_road or NEW.intersection(key[:4])) and data[index + STRIDE] == MISSING:
            yield key


def merge(roster, source, data, stream):
    rows = csv.DictReader(stream)
    require(rows.fieldnames == FIELDS, 'Unexpected CSV header')
    offsets = {key: i + STRIDE for key, i in groups(roster)}
    updated = data.copy()
    runs = set()
    for row in rows:
        key = tuple(row[k] for k in FIELDS[:5])
        require(None not in row and key in offsets, f'Invalid formation at {rows.line_num}')
        index = offsets[key]
        require(updated[index] == MISSING, f'Duplicate or measured {key}')
        a, b = int(row['a_band']), int(row['b_band'])
        run = (row['run_id'] or '').strip()
        require(min(a, b) >= 0 and a + b <= 10 and re.fullmatch(r'[A-Za-z0-9._-]+', run),
                f'Invalid bands or run id at {rows.line_num}')
        updated[index] = a | (b << 4)
        runs.add(run)
    require(runs, 'No measurements')
    encoder = zlib.compressobj(9, zlib.DEFLATED, -15)
    encoded = base64.b64encode(encoder.compress(updated) + encoder.flush()).decode()
    before, tail = source.split('const string Payload =', 1)
    before = before.replace(' Road groups pending.', '')
    note = '// Road group runs: ' + ', '.join(sorted(runs))
    result = before + note + '\n        const string Payload =\n' + ' +\n'.join(
        '            "' + chunk + '"' for chunk in textwrap.wrap(encoded, 112))
    result += ';' + tail.split(';', 1)[1]
    require(zlib.decompress(blob(result, 'Payload'), -15) == updated, 'Round trip failed')
    return result


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--sim', type=Path, default=Path(__file__).resolve().parents[1] / 'source/Assets/OpenZ/Scripts/Sim')
    mode = parser.add_mutually_exclusive_group()
    mode.add_argument('--pending', type=Path)
    mode.add_argument('--measured', type=Path)
    parser.add_argument('--output', type=Path)
    parser.add_argument('--all-road', action='store_true')
    args = parser.parse_args()
    if bool(args.measured) != bool(args.output) or args.all_road and not args.pending:
        parser.error('Pair --measured with --output and --all-road with --pending')
    roster, source, data = read_tables(args.sim)
    audit(roster, data)
    if args.pending:
        with args.pending.open('x', newline='', encoding='utf-8') as out:
            writer = csv.writer(out)
            writer.writerow(FIELDS)
            writer.writerows(key + ('', '', '') for key in pending(roster, data, args.all_road))
    if args.measured:
        with args.measured.open(encoding='utf-8-sig', newline='') as stream:
            candidate = merge(roster, source, data, stream)
        with args.output.open('x', encoding='utf-8') as out:
            out.write(candidate)


if __name__ == '__main__':
    main()
