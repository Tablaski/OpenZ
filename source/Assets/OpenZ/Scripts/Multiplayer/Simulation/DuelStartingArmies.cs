using System;
using System.Linq;
using OpenZ.Multiplayer;

namespace OpenZ.Sim
{
    public static class DuelMissionDefaults
    {
        public static string[] OutsideUnits() => new[] { "", "", "", "" };
        internal static string[] FortTurrets() => new[] { "howitzer", "missile_cannon", "", "" };

        public static DuelArmySettings Create()
        {
            var army = new DuelArmySettings { FortTurrets = FortTurrets() };
            army.StartingUnits.AddRange(OutsideUnits());
            return army;
        }

        public static bool IsOutsidePreset(string[] units) => units != null && units.Length == 4 &&
            units.All(type => type == "" || Array.IndexOf(DuelRules.AllowedExtras, type) >= 0);

        public static void ApplyOutsidePreset(DuelRules rules, string[] units)
        {
            if (!IsOutsidePreset(units)) throw new ArgumentException("Invalid four-slot starting army.");
            rules.Common.StartingUnits.Clear();
            rules.Common.StartingUnits.AddRange(units.Select(type => rules.Allows(type) ? type : ""));
        }
    }

    public sealed partial class ZWorld
    {
        public void DuelApplyStartingArmies()
        {
            if (duelRules == null || DuelIsReplica || Time != 0) throw new InvalidOperationException("Fresh authoritative duel required.");
            // Match the authored grid first. Lobby armies then replace the owned contingent.
            if (duelRules.PlayerBalancingEnabled) TryOpeningPlan();
            foreach (var o in Objects.ToArray())
                if (o.IsUnit && (o.Owner != Team.Neutral || !DuelAllowsUnit(o.IsHero ? "heroes" : o.Type))) DeleteObject(o);
            for (int seat = 0; seat < 2; seat++)
            {
                Team team = seat == 0 ? Team.Red : Team.Blue;
                var army = duelRules.EffectiveFor(seat);
                var fort = Objects.First(o => o.IsFort && o.Owner == team);
                PlaceFortTurrets(fort, army.FortTurrets, MAX_UNITS_PER_TEAM, explicitOverride: true);
                int budget = army.StartingUnits.Sum(StartingUnitCount);
                if (budget + army.FortTurrets.Count(t => !string.IsNullOrEmpty(t)) > MAX_UNITS_PER_TEAM)
                    throw new InvalidOperationException("Starting army exceeds the 70 unit limit.");
                foreach (string type in army.StartingUnits)
                {
                    if (ZBuildLists.IsCannon(type))
                    {
                        PlaceFortTurrets(fort, new[] { type }, 1);
                        continue;
                    }
                    if (type == ShuttleType || type == "heroes")
                    {
                        if (AddHeadStart(team, type).Count != 1)
                            throw new InvalidOperationException("Not enough space in front of the fort.");
                        continue;
                    }
                    // Reuse the game's placement search, then replace its vehicle placeholder for robots/guns.
                    var placed = AddHeadStart(team, "jeep");
                    if (placed.Count != 1) throw new InvalidOperationException("Not enough space in front of the fort.");
                    var marker = placed[0]; int x = marker.LocX, y = marker.LocY;
                    DeleteObject(marker);
                    if (ZBuildLists.IsRobot(type)) CreateRobotGroup(type, x, y, team);
                    else CreateObject("vehicle", type, x, y, team);
                }
            }
            ApplyStartingMissileRule();
            Events.Clear();
        }

        int StartingUnitCount(string type) => type == "heroes" ? ZHeroSquads.Get(ZHeroSquads.AlanBrad).Members.Length :
            ZBuildLists.IsRobot(type) ? Math.Max(1, S.Unit(type)?.group_amount ?? 1) : 1;

        System.Collections.Generic.List<ZObject> PlaceFortTurrets(ZObject fort, string[] types, int budget, bool explicitOverride = false)
        {
            if (NoFortMissiles && Array.IndexOf(types, "missile_cannon") >= 0)
                types = Array.ConvertAll(types, type => DuelRules.StartingAtFort(type, true, DuelAllowsUnit));
            var added = new System.Collections.Generic.List<ZObject>();
            if (!explicitOverride)
                budget = System.Math.Min(budget, ZObject.MAX_STORED_CANNONS - CannonsInZone(fort));
            var turrets = OrderedFortTurrets(types).Take(budget).ToArray();
            if (turrets.Length == 0) return added;
            fort.GetCreationMovePoint(out _, out int gateY);
            var mounts = FortTurretMounts(Map, fort.LocX, fort.LocY, gateY < fort.LocY,
                Objects.Where(bridge => bridge.IsBridge && !bridge.Destroyed)
                    .Select(bridge => (bridge.LocX, bridge.LocY, bridge.WidthPix, bridge.HeightPix)));
            foreach (var mount in mounts)
            {
                if (added.Count == turrets.Length) break;
                if (GetZoneIndex(mount.x, mount.y) != fort.ZoneIndex || Objects.Any(o => o.IsUnit && !o.Destroyed &&
                    WithinSelection(o, mount.x, mount.x + 32, mount.y, mount.y + 32))) continue;
                var gun = CreateObject("cannon", turrets[added.Count], mount.x, mount.y, fort.Owner);
                gun.Ejectable = false;
                added.Add(gun);
            }
            return added;
        }

        internal static IOrderedEnumerable<string> OrderedFortTurrets(string[] types) =>
            types.Where(type => !string.IsNullOrEmpty(type)).OrderByDescending(FortTurretPower);

        internal static int FortTurretPower(string type) => type == "missile_cannon" ? 4 :
            type == "howitzer" ? 3 : type == "gun" ? 2 : 1;

        internal static (int x, int y)[] FortTurretMounts(ZMapData map, int fortX, int fortY, bool facesNorth,
            System.Collections.Generic.IEnumerable<(int x, int y, int width, int height)> bridges)
        {
            int frontY = facesNorth ? fortY : fortY + 48;
            int rearY = facesNorth ? fortY + 48 : fortY;
            int left = fortX + 16, right = fortX + 112;
            var mounts = new[] { (x: left, y: frontY), (x: right, y: frontY), (x: left, y: rearY), (x: right, y: rearY) };
            var distances = Enumerable.Repeat(long.MaxValue, mounts.Length).ToArray();
            void Compare(int x, int y, int width, int height)
            {
                for (int i = 0; i < mounts.Length; i++)
                {
                    long cx = mounts[i].x + 16, cy = mounts[i].y + 16;
                    long dx = Math.Max(0, Math.Max(x - cx, cx - (x + width)));
                    long dy = Math.Max(0, Math.Max(y - cy, cy - (y + height)));
                    distances[i] = Math.Min(distances[i], dx * dx + dy * dy);
                }
            }
            for (int y = 0; y < map.height; y++)
                for (int x = 0; x < map.width; x++)
                    if (map.ClassAt(x, y) == ZClass.Road) Compare(x * ZConst.TILE, y * ZConst.TILE, ZConst.TILE, ZConst.TILE);
            foreach (var (x, y, width, height) in bridges)
                Compare(x, y, width, height);
            if (distances[1] < distances[0]) (mounts[0], mounts[1]) = (mounts[1], mounts[0]);
            if (distances[3] < distances[2]) (mounts[2], mounts[3]) = (mounts[3], mounts[2]);
            return mounts;
        }

        public void DuelResetReplica()
        {
            if (!DuelIsReplica) throw new InvalidOperationException("Replica required.");
            Objects.Clear(); Flags.Clear(); byId.Clear(); graveyard.Clear(); graveOrder.Clear(); Events.Clear();
        }

        public void DuelSurrender(int seat)
        {
            if (DuelIsReplica || duelRules == null || GameOver || (seat != 0 && seat != 1)) return;
            Team loser = seat == 0 ? Team.Red : Team.Blue;
            foreach (var fort in Objects.Where(o => o.IsFort && o.Owner == loser).ToArray())
                if (!fort.Destroyed) SurrenderFort(fort);
            GameOver = true; Winner = loser == Team.Red ? Team.Blue : Team.Red;
            Events.Add(new ZEvent { type = ZEventType.GameOver, value = (float)Winner });
            if (EndFreezeDeviation) FreezeAfterGameOver();
        }
    }
}
