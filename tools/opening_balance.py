"""Inventory map risks or summarize paired Unity benchmark runs. Python 3.9+."""
import argparse
import collections
import csv
import json
import pathlib
import random
import statistics


def inventory(folder):
    result = collections.Counter()
    for path in sorted(folder.glob('*.json')):
        grid = json.loads(path.read_text(encoding="utf-8-sig"))
        if "objects" not in grid:
            continue
        objects = grid["objects"]
        forts = {o["owner"] for o in objects if o["kind"].startswith("building:fort_")
                 and o["owner"] != "neutral"}
        if len(forts) < 2:
            continue
        items = collections.Counter(o["kind"] for o in objects if o["owner"] == "neutral"
                                    and o["kind"].startswith(("cannon:", "vehicle:"))
                                    and o["health_percent"] > 0)
        remainder = sum(n % len(forts) for n in items.values())
        result.update(maps=1, pickups=sum(items.values()), nondivisible_maps=int(remainder > 0),
                      remainder=remainder, guns=sum(n for k, n in items.items() if k.startswith("cannon:")))
        if remainder:
            print(path.stem, "unpaired by type:", remainder)
    if not result:
        raise ValueError("No map grids")
    print(dict(result))


def report(paths):
    groups = collections.defaultdict(lambda: collections.defaultdict(dict))
    for path in paths:
        with path.open(encoding="utf-8-sig", newline="") as stream:
            for r in csv.DictReader(stream):
                runs = groups[r["map"], r["level"]][int(r["seed"])]
                cell = int(r["enabled"]), int(r["swap"])
                if cell in runs or cell not in {(0, 0), (0, 1), (1, 0), (1, 1)}:
                    raise ValueError(f"Duplicate/invalid run: {r}")
                runs[cell] = r
    if not groups:
        raise ValueError("No duels")
    for key, runs in sorted(groups.items()):
        if any(len(block) != 4 for block in runs.values()):
            raise ValueError(f"Incomplete paired seed for {key}")
        blocks = []
        undecided = [0, 0]
        for block in runs.values():
            pair = []
            for enabled in (0, 1):
                outcomes = [block[enabled, swap]["winner"] for swap in (0, 1)]
                undecided[enabled] += sum(o not in ("Red", "Blue") for o in outcomes)
                pair.append(statistics.mean({"Red": 1, "Blue": 0, "Timeout": .5, "Neutral": .5}[o]
                                            for o in outcomes))
            blocks.append(pair)
        n = len(blocks)
        off, on = map(statistics.mean, zip(*blocks))
        gap = abs(on - .5) - abs(off - .5)
        status = "insufficient data"
        ci = ""
        if n >= 30:
            rng = random.Random(37)
            deltas = []
            for _ in range(2000):
                a, b = zip(*rng.choices(blocks, k=n))
                deltas.append(abs(sum(b)/n - .5) - abs(sum(a)/n - .5))
            deltas.sort()
            low, high = deltas[49], deltas[1950]
            ci = f" bootstrap95=[{low:+.1%},{high:+.1%}]"
            status = "inconclusive"
            if low > 0 or undecided[1] > undecided[0]:
                status = "review regression"
            elif high < 0 and max(undecided) <= .2*n:
                status = "candidate for holdout"
        print(*key, f"seeds={n} redScore={off:.1%}->{on:.1%} deltaBias={gap:+.1%}"
              f" undecided={undecided[0]}->{undecided[1]} of {2*n}{ci} {status}")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--inventory", type=pathlib.Path)
    parser.add_argument("csv", nargs="*", type=pathlib.Path)
    args = parser.parse_args()
    if args.inventory:
        inventory(args.inventory)
    if args.csv:
        report(args.csv)
    if not args.inventory and not args.csv:
        parser.error("Provide --inventory DIR or benchmark CSV files")
