using System.Linq;

namespace OpenZ.Sim
{
    public sealed partial class ZWorld
    {
        // Match the effective opening. A closed seat or a changed grid invalidates the plan.
        internal uint OpeningKey()
        {
            uint key = 2166136261;
            void Mix(int value) => key = unchecked((key ^ (uint)value) * 16777619);
            Mix(Map.width); Mix(Map.height);
            foreach (int tile in Map.classes) Mix(tile);
            foreach (var o in Objects)
            {
                if (!o.IsUnit && !o.IsFort && !o.IsBridge && o.Type != "flag" && !o.IsDestroyableImpass && o.Kind != ZKind.Building) continue;
                foreach (char c in o.Type) Mix(c);
                Mix((int)o.Owner); Mix(o.LocX); Mix(o.LocY);
                Mix(o.Destroyed ? 1 : 0);
                if (!o.IsUnit) continue;
                Mix(o.IsMinion ? 1 : 0); Mix(o.IsTowerGun ? 1 : 0);
                if (o.IsRobot) Mix(o.MoveSpeed);
                if (o.CanBeEntered()) Mix(o.Health);
            }
            return key;
        }

        readonly struct Placement
        {
            internal readonly string Type;
            internal readonly int Owner, X, Y, Health, FromX, FromY;
            internal readonly bool Tower;
            internal Placement(string type, int owner, int x, int y, int health, bool tower, int fromX, int fromY)
            {
                Type = type; Owner = owner; X = x; Y = y; Health = health;
                Tower = tower; FromX = fromX; FromY = fromY;
            }
        }

        internal bool OpeningPlanApplied => openingSurveyed;

        // Use the authored seats, before the lobby removes closed forts.
        internal bool IsOpeningDuel => Map.objects
            .Where(o => o.Type == "fort_front" || o.Type == "fort_back")
            .Select(o => ZMapData.ParseOwner(o.owner)).Where(team => team != Team.Neutral)
            .Distinct().Take(3).Count() == 2;

        // Resolve every source before applying anything. Unreviewed or unmatched layouts stay unchanged.
        internal bool TryOpeningPlan(bool preserveTurrets = false)
        {
            if (Time != 0 || DuelIsReplica || openingSurveyed || !IsOpeningDuel) return false;
            if (ApprovedOpenings.Count == 0 || !ApprovedOpenings.TryGetValue((Map.file, OpeningKey()), out var plan)) return false;
            var sources = new ZObject[plan.Length];
            for (int i = 0; i < plan.Length; i++)
            {
                var p = plan[i];
                if (!DuelAllowsUnit(p.Type) || (skirmishRules != null && !skirmishRules.Allows(p.Type))) return false;
                if (preserveTurrets && p.Tower) return false;
                if (p.FromX < 0) continue;
                sources[i] = Objects.FirstOrDefault(o => o.CanBeEntered() && p.Owner == 0 && o.Type == p.Type &&
                    o.CenterX == p.FromX && o.CenterY == p.FromY && o.Health == p.Health);
                if (sources[i] == null) return false;
            }
            for (int i = 0; i < plan.Length; i++)
            {
                var p = plan[i];
                var unit = sources[i];
                if (unit != null)
                {
                    unit.SetCords(p.X, p.Y);
                    unit.ZoneIndex = GetZoneIndex(p.X, p.Y);
                    unit.InitRealMoveSpeed(Map);
                }
                else if (ZBuildLists.IsRobot(p.Type)) CreateRobotGroup(p.Type, p.X, p.Y, (Team)p.Owner);
                else
                {
                    unit = CreateObject(ZBuildLists.IsCannon(p.Type) ? "cannon" : "vehicle", p.Type, p.X, p.Y, (Team)p.Owner);
                    if (p.Tower) unit.Ejectable = false;
                    if (p.Owner == 0) unit.Health = p.Health;
                }
            }
            openingSurveyed = true;
            return true;
        }
    }
}
