# Experimental Player Balancing

On by default in Skirmish, Multiplayer and Solo with AI 2026. Solo with AI 1996 defaults to off.
Saved choices take priority. The authoritative world surveys equipment once after spawning armies.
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
The standalone HTML opens on SM17V2. It scans Unity grid resources, reads the
C# catalogues and separates superseded maps. Maps without previews use a
terrain diagram. SM17, SM17V2 and L17 have separate identities.
Restore official Unity resources under source/Assets/OpenZ/Resources/OpenZ/Maps
and use `--require-complete` to fail on missing official grids. Otherwise the
report names them. Locally installed portfolio content is outside this scan.

Each active seat competes independently. Access uses a common reference
speed, approximate ranges and terrain costs. Dedicated pickups need a lead
of more than three weighted tiles and 12.5% over the next arrival.
The report compares owned inventories before game options. Fort markers
show the beneficiary of a theoretical roster addition. No grid is modified.

A 32-trial screen precedes a separate set of 256 travel perturbations on
each map with pickups. Each squad targets at most one pickup. Compare the
highest and lowest mean acquisitions and reject batches that widen this gap.
These estimates omit combat, alliances, actual sight lines and production.
Use --layout path/to/duels.csv.layout.csv for real first-seed positions.
Use game results separately to evaluate win rates.
Run `python -m unittest discover -s tools -p 'test_minimap*.py'` for coverage checks.
