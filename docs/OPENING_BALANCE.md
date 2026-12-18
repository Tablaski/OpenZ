# Experimental Player Balancing

Off by default. The authoritative world surveys equipment once after spawning armies.
No inference service, per-tick work, new network messages or changes to grid files.
Unit restrictions, custom armies and overrides still apply.

## Decision rule

* Use the robot path grid for each independent squad, with terrain costs and speed.
  No squads or more than 12 per seat uses a gate estimate. This omits combat,
  sprinting and assignment contention. Keep unreachable objects and races within
  three grunt-equivalent tiles or 12.5% of the fastest route unchanged.
* Match by model and health. Try the reflection or rotation with the smallest fort
  and local terrain discrepancy. Check the actual capture margin, firing range,
  sight, crossroads, flags, factories and their levels, repair, radar, bridges and
  surrounding equipment. Coverage uses object centres.
* Build time, hit points, territory and travel cost estimate opening value.
  Only accept a smaller estimated gap. Move a pickup by at most four tiles
  within its zone while preserving coverage. Add at most two neutral items per
  disadvantaged seat. Never remove equipment to complete a set. No match means
  no change. Shuttles and fort-threatening candidates are excluded.
* In Skirmish, fill missing turret types only if all seats can fit the common
  inventory without replacing existing guns. Respect turret overrides and explicit
  player extras. For ordinary mobile map entries, fill missing types up to the
  highest count per model across seats. Reserve all placements before spawning,
  with the cap checked per seat. Skip special units and restricted types. Solo
  retains the legacy non-cannon bot cap. Team games compare access to the first
  enemy and aggregate the points of allied seats.
* For duels with one to twelve independent squads per side and up to 128
  initial pickups, use 32 paired speed/delay variants. Assign each squad to
  one reachable target by minimum total travel time. Reject any increase in
  the absolute mean difference in acquisitions. This only tests the opening.
  Coverage tests and the assignment check cannot predict the winner.

## Automated run

Run from the root of a prepared Unity checkout with Python 3.9+, NumPy and SciPy.
Set UNITY to the editor executable if it is outside the Windows Hub installation.
The first command checks the analysis tools without Unity. The second runs a short
integration test. The next two run full paired batches on separate seeds.
Outputs are placed under balance-runs in a new directory per run. The atlas
shows actual engine positions above the independent projection when available.

```sh
python tools/test_opening_balance.py
python tools/run_opening_balance.py --map SM13 --seeds 1 --seconds 30
python tools/run_opening_balance.py --level Skilled --seeds 40 --start 1
python tools/run_opening_balance.py --level Zod --seeds 40 --start 10001
```

## Reproduction

From the repository root with project packages installed, use a fresh Unity batch editor.
Use separate CSV paths. The first Unity command is a smoke test.

```sh
python tools/opening_balance.py --inventory aimaps/Resources/OpenZ/Maps
"$UNITY" -batchmode -nographics -quit -projectPath "$PWD/source" -executeMethod OpenZ.Sim.OpeningBalanceBenchmark.Run -balanceMap SM19F -balanceSeeds 1 -balanceSeconds 30 -balanceCsv "$PWD/smoke.csv"
"$UNITY" -batchmode -nographics -quit -projectPath "$PWD/source" -executeMethod OpenZ.Sim.OpeningBalanceBenchmark.Run -balanceSeeds 40 -balanceStart 1 -balanceLevel Skilled -balanceCsv "$PWD/skilled.csv"
python tools/opening_balance.py skilled.csv
```

Omit the map filter to run all two-fort Red/Blue grids in Resources. The simulated
world uses default skirmish rules, raw maps and equal bots, without rendering.
Each world seed yields four games (off/on, then swapped bot seed inputs and tick
order). Stop after 1,800 simulated seconds. Assert original object identity, health,
ownership, movement bounds and addition cap before ticking. Multi-fort worlds need
separate playtests. Avoid mixing builds.

Report Red score (draws/timeouts worth half), undecided counts, and change in
absolute distance from 50% per map and level. Negative is better. The percentile
bootstrap resamples whole seed blocks. These exploratory intervals are per map,
without multiple-testing correction. Investigate timeouts and setup cost separately.
Before enabling by default, repeat with held-out seeds (e.g. start 10001) and Zod,
inspect individual regressions, and verify team games, replicas and replays.

The companion file ending in .positions.csv records the opening survey once per map,
before neutral changes. It includes shared or isolated equipment, access costs by
seat (100 units per ground tile at grunt speed), the first-arrival margin, weighted
coverage channels and target IDs with zone indices. Access costs approximate
seconds by multiplying by 16 and dividing by 100 times the grunt movement speed.
A blocked route has no finite arrival time. Exclude these files from score analysis.

## Offline atlas

Run `python tools/minimap_balance.py` from the repository root with NumPy and SciPy installed.
The template embeds the catalogue previews, shortest paths, object coordinates and
proposals into OpenZ-Player-Balance.html. The offline review lists owned roster differences and examines additive
candidates using common-speed squads, indicative ranges and simplified obstacles.
It does not run C#, model line of sight or predict win rates. No engine output should
be inferred from its scores. Both planners reject trivial improvements under 5% of
the paired opening total and guard near-mirrored pickups across the shared threshold.


The offline atlas also runs a separate set of 256 travel perturbations on each
map with proposed additions. It measures the mean difference in opening pickups,
excluding combat, flag strategy, reinforcements and production. For the real
first-seed snapshot use --layout path/to/duels.csv.layout.csv. Do not mix the
layout or position CSV files with game result rows.
