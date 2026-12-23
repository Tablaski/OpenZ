#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEngine;
using OpenZ.Multiplayer;

namespace OpenZ.Sim
{
    // Run in a fresh batch editor, without changing user preferences or scene files.
    public static class OpeningBalanceBenchmark
    {
        public static void Run()
        {
            string Arg(string key, string fallback)
            {
                var args = Environment.GetCommandLineArgs();
                int i = Array.IndexOf(args, key);
                return i >= 0 && i + 1 < args.Length ? args[i + 1] : fallback;
            }
            int seeds = int.Parse(Arg("-balanceSeeds", "1"));
            int seconds = int.Parse(Arg("-balanceSeconds", "1800"));
            int start = int.Parse(Arg("-balanceStart", "1"));
            var level = (ZBotDifficulty)Enum.Parse(typeof(ZBotDifficulty), Arg("-balanceLevel", "Skilled"));
            if (seeds < 1 || seconds < 1 || seconds > 7200) throw new ArgumentOutOfRangeException();
            var settings = Resources.Load<TextAsset>("OpenZ/default_settings").text;
            var filter = Arg("-balanceMap", "*");
            var maps = Resources.LoadAll<TextAsset>("OpenZ/Maps").Where(m => m.name.EndsWith("_grid") &&
                (filter == "*" || m.name == filter + "_grid")).OrderBy(m => m.name, StringComparer.Ordinal).ToArray();
            if (maps.Length == 0) throw new InvalidOperationException("No matching grid");
            string output = Arg("-balanceCsv", "opening.csv");
            using (var layout = new StreamWriter(output + ".layout.csv", false))
            using (var trace = new StreamWriter(output + ".positions.csv", false))
            using (var csv = new StreamWriter(output, false))
            {
                layout.WriteLine("map,enabled,id,owner,kind,model,x,y,radius,hp,tower");
                trace.WriteLine("map,id,model,x,y,claim,accessBySeat,lead,territory,flags,fort,vehicleFactory,robotFactory,repair,radar,bridge,guns,equipment,junction,targets");
                csv.AutoFlush = true;
                csv.WriteLine("map,level,seed,swap,enabled,winner,ticks,added,moved,turrets,mobiles,setupMs");
                foreach (var map in maps)
                {
                    var data = ZMapData.FromJson(map.text);
                    var owners = data.objects.Where(o => o.Type == "fort_front" || o.Type == "fort_back")
                        .Select(o => ZMapData.ParseOwner(o.owner)).OrderBy(t => t).ToArray();
                    if (!owners.SequenceEqual(new[] { Team.Red, Team.Blue }))
                    {
                        Debug.LogWarning("Skipping non-duel " + map.name);
                        continue;
                    }
                    for (int seed = start; seed < start + seeds; seed++)
                    for (int swap = 0; swap < 2; swap++)
                    for (int enabled = 0; enabled < 2; enabled++)
                    {
                        var w = ZWorld.Create(settings, map.text, seed);
                        var red = new ZBot(w, Team.Red, seed + 101 * swap, level);
                        var blue = new ZBot(w, Team.Blue, seed + 101 * (1 - swap), level);
                        w.Bots.Add(swap == 0 ? red : blue);
                        w.Bots.Add(swap == 0 ? blue : red);
                        var original = w.Objects.Select(o => (o, x:o.LocX, y:o.LocY, hp:o.Health, team:o.Owner)).ToArray();
                        w.SetSkirmishAlliances(new[] { 0, 1 });
                        if (enabled == 1 && seed == start && swap == 0)
                            w.OpeningTrace = row => trace.WriteLine(map.name + "," + row);
                        var timer = System.Diagnostics.Stopwatch.StartNew();
                        w.ConfigureSkirmishRules(new SkirmishRules { FreeForAll = true,
                            PlayerBalancingEnabled = enabled == 1 }, Array.Empty<int>());
                        timer.Stop();
                        w.OpeningTrace = null;
                        if (seed == start && swap == 0)
                        {
                            foreach (var o in w.Objects.Where(o => o.IsUnit && !o.IsMinion && !o.Destroyed))
                                layout.WriteLine($"{map.name},{enabled},{o.Id},{o.Owner},{o.Kind},{o.Type},{o.CenterX},{o.CenterY},{o.AttackRadius},{o.Health},{(o.IsTowerGun ? 1 : 0)}");
                            layout.Flush();
                            trace.Flush();
                        }
                        int moved = 0;
                        foreach (var p in original)
                        {
                            if (w.Get(p.o.Id) != p.o || p.o.Health != p.hp || p.o.Owner != p.team)
                                throw new InvalidOperationException("Lost or changed object on " + map.name);
                            int dx = p.o.LocX - p.x, dy = p.o.LocY - p.y;
                            if (dx == 0 && dy == 0) continue;
                            bool planned = w.IsSm08Layout && enabled == 1 && ZWorld.Sm08Opening.Any(site =>
                                site.type == p.o.Type && site.x == p.o.CenterX && site.y == p.o.CenterY &&
                                site.fromX == p.o.CenterX - dx && site.fromY == p.o.CenterY - dy);
                            if (p.team != Team.Neutral || (!planned && dx * dx + dy * dy > 64 * 64))
                                throw new InvalidOperationException("Illegal move on " + map.name);
                            moved++;
                        }
                        int added = w.Objects.Skip(original.Length).Count(o => o.Owner == Team.Neutral);
                        if (added > 4) throw new InvalidOperationException("Excess additions on " + map.name);
                        int turrets = w.Objects.Skip(original.Length).Count(o => o.IsTowerGun);
                        int mobiles = w.Objects.Skip(original.Length).Count(o => o.Owner != Team.Neutral && !o.IsTowerGun && !o.IsMinion);
                        if (enabled == 0 && (moved + added + turrets + mobiles != 0))
                            throw new InvalidOperationException("Disabled balance changed opening " + map.name);
                        int ticks = 0;
                        while (!w.GameOver && ticks < seconds * 100)
                        {
                            w.Tick(ZConst.TICK);
                            w.Events.Clear();
                            ticks++;
                        }
                        string winner = w.GameOver ? w.Winner.ToString() : "Timeout";
                        csv.WriteLine($"{map.name},{level},{seed},{swap},{enabled},{winner},{ticks},{added},{moved},{turrets},{mobiles},{timer.ElapsedMilliseconds}");
                    }
                }
            }
        }
    }
}
#endif
