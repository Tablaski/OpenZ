namespace OpenZ.Sim
{
    /// <summary>WINZ proximity probes, transposed to the fork's unit centres and fort origins.</summary>
    internal sealed class AdaptiveMusicForts
    {
        readonly ZObject[] forts = new ZObject[9];
        readonly AdaptiveFortProbe[] attacks = new AdaptiveFortProbe[9], defenses = new AdaptiveFortProbe[9];
        readonly bool[,] allied = new bool[9, 9];
        int firstX = 560, firstY = 128, secondX = 560, secondY = 1248;
        bool campaignLocations;

        internal void Prepare(ZWorld world)
        {
            System.Array.Clear(forts, 0, forts.Length);
            ZObject first = null, second = null;
            foreach (var o in world.Objects)
            {
                if (!o.IsFort) continue;
                int team = (int)o.Owner;
                if (team > 0 && team < forts.Length && !o.Destroyed && forts[team] == null) forts[team] = o;
                if (first == null || Before(o, first)) { second = first; first = o; }
                else if (second == null || Before(o, second)) second = o;
            }
            // Campaign coordinates are map anchors, not live ownership queries.
            // WINZ 0x450019/0x450086 scans the first then the lower fort anchor.
            if (!campaignLocations && first != null && second != null)
            {
                firstX = first.LocX; firstY = first.LocY;
                secondX = second.LocX; secondY = second.LocY;
                campaignLocations = true;
            }
            if (!world.HasDuelRules && !(world.Map?.skirmish ?? false)) return;
            System.Array.Clear(attacks, 0, attacks.Length);
            System.Array.Clear(defenses, 0, defenses.Length);
            for (int seat = 1; seat < forts.Length; seat++)
                if (forts[seat] != null)
                    for (int other = 1; other < forts.Length; other++)
                        allied[seat, other] = seat == other || world.AreAllied((Team)seat, (Team)other);
            // One unit-order pass supplies every listener. A unit/fort distance
            // is shared by offense and defense; alliances are resolved per seat,
            // rather than repeatedly for each unit in every listener's scan.
            foreach (var unit in world.Objects)
            {
                if (!Active(unit)) continue;
                int owner = (int)unit.Owner;
                if (owner <= 0 || owner >= forts.Length) continue;
                var ours = forts[owner];
                for (int seat = 1; seat < forts.Length; seat++)
                {
                    var fort = forts[seat];
                    if (fort == null) continue;
                    bool defense = defenses[seat].Threat == AdaptiveFortThreat.None && !allied[seat, owner];
                    bool attack = ours != null && attacks[owner].Threat == AdaptiveFortThreat.None &&
                        (fort.LocX != ours.LocX || fort.LocY != ours.LocY);
                    if (!(defense || attack) || !Near(unit, fort.LocX, fort.LocY, out int distance)) continue;
                    if (defense) defenses[seat] = new AdaptiveFortProbe(AdaptiveFortThreat.Defense, distance);
                    if (attack) attacks[owner] = new AdaptiveFortProbe(AdaptiveFortThreat.Attack, distance);
                }
            }
        }

        static bool Before(ZObject a, ZObject b) => a.LocY < b.LocY || a.LocY == b.LocY && a.LocX < b.LocX;
        static bool Active(ZObject unit) => unit.IsUnit && !unit.Destroyed && unit.Owner != Team.Neutral;
        static bool Near(ZObject unit, int x, int y, out int squared)
        {
            long dx = (long)unit.CenterX - (x + 80), dy = (long)unit.CenterY - (y + 80);
            long distance = dx * dx + dy * dy;
            squared = distance <= 197 * 197 ? (int)distance : 0;
            return distance <= 197 * 197;
        }

        internal AdaptiveFortProbe Read(ZWorld world, Team listener)
        {
            if (!world.HasDuelRules && !(world.Map?.skirmish ?? false))
            {
                foreach (var unit in world.Objects)
                    if (Active(unit) && unit.Owner == Team.Red && Near(unit, firstX, firstY, out int distance))
                        return new AdaptiveFortProbe(AdaptiveFortThreat.Attack, distance);
                foreach (var unit in world.Objects)
                    if (Active(unit) && unit.Owner == Team.Blue && Near(unit, secondX, secondY, out int distance))
                        return new AdaptiveFortProbe(AdaptiveFortThreat.Defense, distance);
                return default;
            }
            int seat = (int)listener;
            if (seat <= 0 || seat >= forts.Length || forts[seat] == null) return default;
            return defenses[seat].Threat != AdaptiveFortThreat.None ? defenses[seat] : attacks[seat];
        }
    }
}
