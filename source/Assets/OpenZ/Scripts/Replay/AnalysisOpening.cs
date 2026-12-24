using System;
using System.Collections.Generic;
using OpenZ.Sim;

namespace OpenZ.Replay
{
    // OZDM stores object positions but not the bots' opening classifications. Estimate the
    // race once from the first sample, independently of later captures, orders and fog changes.
    internal static class AnalysisOpening
    {
        internal static int[] Estimate(AnalysisRecording data, ZSettings settings)
        {
            var map = data.Map;
            int width = map.width, height = map.height;
            int[] result = new int[map.zones?.Count ?? 0];
            Array.Fill(result, -1);
            if (settings == null || result.Length == 0 || data.Frames[0].gameTime > 1) return result;
            var battle = data.Info.battle;
            if (battle?.customUnitStats != null)
                foreach (var row in battle.customUnitStats)
                    if (row?.name != null) settings.Units[row.name] = row;

            var runners = new Dictionary<(int owner, bool robot, int speed), List<int>>();
            var flags = new Dictionary<int, int>();
            var sides = new HashSet<int>();
            foreach (var u in data.Frames[0].objects)
            {
                if (u.destroyed || (uint)u.x >= width*16 || (uint)u.y >= height*16) continue;
                int tile = u.y/16 * width + u.x/16;
                if (u.type == "flag" && u.owner == 0)
                {
                    int zone = data.ZoneAt(u.x,u.y);
                    if (zone >= 0) flags[zone] = tile;
                }
                if (!u.mobile || u.owner is < 1 or > 8 || u.type == null || ZBuildLists.IsCannon(u.type)) continue;
                int speed = settings.Unit(u.StatsType)?.move_speed ?? 0;
                if (speed <= 0) continue;
                var key = (u.owner,ZBuildLists.IsRobot(u.StatsType),speed);
                if (!runners.TryGetValue(key,out var starts)) runners.Add(key, starts = new());
                starts.Add(tile);
                sides.Add(u.owner);
            }
            // Bound work for oversized imports. Missing evidence is not a disputed flag.
            if (flags.Count == 0 || sides.Count < 2 || (long)width*height*runners.Count > 12000000) return result;
            var allies = new bool[9,9];
            if (battle?.seats != null)
                foreach (var seat in battle.seats)
                    if (seat?.allies != null && Enum.TryParse(seat.team,true,out Team team) && (uint)team <= 8)
                        foreach (var friend in seat.allies)
                            if (Enum.TryParse(friend,true,out Team other) && (uint)other <= 8)
                                allies[(int)team,(int)other] = true;

            foreach (var seat in battle?.seats ?? Array.Empty<DebugBattleSeat>())
                if (seat != null && Enum.TryParse(seat.team,true,out Team side) && side >= Team.Red && side <= Team.Black &&
                    !sides.Contains((int)side)) return result;
            var times = new Dictionary<int,double[]>();
            foreach (int zone in flags.Keys)
            {
                var eta = new double[9];
                Array.Fill(eta, double.PositiveInfinity);
                times.Add(zone, eta);
            }
            // One multi-source walk per team and movement profile, shared by every flag.
            var distance = new double[width*height];
            var queue = new Queue<int>();
            var queued = new bool[distance.Length];
            foreach (var pair in runners)
            {
                var (owner, robot, speed) = pair.Key;
                Array.Fill(distance,double.PositiveInfinity);
                foreach (int start in pair.Value)
                {
                    if (queued[start]) continue;
                    distance[start] = 0;
                    queued[start] = true;
                    queue.Enqueue(start);
                }
                double Cost(int tile) => (ZClass)map.classes[tile] switch
                {
                    ZClass.Road => 16 / ZConst.ROAD_SPEED,
                    ZClass.Ground => 16,
                    ZClass.Water when robot => 16 / ZConst.WATER_SPEED,
                    _ => double.PositiveInfinity
                };
                while (queue.Count > 0)
                {
                    int from = queue.Dequeue(), x = from % width, y = from / width;
                    queued[from] = false;
                    for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        if ((dx == 0 && dy == 0) || (uint)(x+dx) >= width || (uint)(y+dy) >= height) continue;
                        bool diagonal = dx != 0 && dy != 0;
                        if (diagonal && (!double.IsFinite(Cost(from+dx)) || !double.IsFinite(Cost(from+dy*width)))) continue;
                        int to = from + dx + dy*width;
                        double next = distance[from] + Cost(to) * (diagonal ? 1.41421356 : 1);
                        if (next >= distance[to]) continue;
                        distance[to] = next;
                        if (queued[to]) continue;
                        queued[to] = true;
                        queue.Enqueue(to);
                    }
                }
                foreach (var flag in flags)
                {
                    var eta = times[flag.Key];
                    eta[owner] = Math.Min(eta[owner],distance[flag.Value]/speed);
                }
            }
            foreach (var pair in times)
            {
                var eta = pair.Value;
                int first = 0;
                for (int i = 1; i < eta.Length; i++)
                    if (eta[i] < eta[first]) first = i;
                if (first == 0) continue;
                double rival = double.PositiveInfinity;
                foreach (int i in sides)
                    if (i != first && !allies[first,i]) rival = Math.Min(rival,eta[i]);
                result[pair.Key] = rival - eta[first] > ZAi2026.RushContestWindow ? first : 0;
            }
            return result;
        }
    }
}
