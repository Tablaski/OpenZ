using System;

namespace OpenZ.Sim
{
    public sealed partial class ZWorld
    {
        /// <summary>Normal production seconds of surviving offensive mobile units; a robot squad is counted once.</summary>
        public double MilitaryValue(Team team)
        {
            if (team < Team.Red || team > (Map.skirmish ? Team.Black : Team.Blue)) return 0;
            double value = 0;
            foreach (var unit in Objects)
                if (unit.Owner == team && IsMilitaryValueUnit(unit))
                    value += MilitaryCost(unit);
            return value;
        }

        double MilitaryCost(ZObject unit) => Math.Max(0, S.Unit(unit.Type)?.build_time ?? 0);

        // HUD only. Keep the underlying production and victory rules independent of this estimate.
        internal struct ForceStats
        {
            public bool Out;
            public double Power, Sites, Flags, FortHealth, Status;

            public double Score(ForceStats total, int players)
            {
                if (Out || players == 0) return 0;
                // A missing category gives no player an advantage.
                double Share(double own, double sum) => sum > 0 ? own / sum : 1.0 / players;
                return 50 * Share(Power, total.Power) + 25 * Share(Sites, total.Sites)
                    + 15 * Share(Flags, total.Flags) + 10 * Share(FortHealth, total.FortHealth);
            }
        }

        internal void ReadForceStats(ForceStats[] seats, int count, bool power, bool status)
        {
            int players = 0;
            for (int i = 0; i < count; i++)
            {
                seats[i] = new ForceStats { Out = SkirmishEliminated((Team)(i + 1)) };
                if (!seats[i].Out) players++;
            }
            if (!power && !status) return;
            ForceStats total = default;
            foreach (var unit in Objects)
            {
                int index = (int)unit.Owner - 1;
                if ((uint)index >= (uint)count || seats[index].Out || unit.Destroyed) continue;
                ref var seat = ref seats[index];
                if (IsMilitaryValueUnit(unit))
                    seat.Power += MilitaryCost(unit);
                else if (status && unit.IsProducer)
                {
                    seat.Sites++;
                    if (unit.IsFort && unit.MaxHealth > 0) seat.FortHealth += (double)unit.Health / unit.MaxHealth;
                }
                else if (status && unit.Type == "flag") seat.Flags++;
            }
            if (!status) return;
            for (int i = 0; i < count; i++)
            {
                total.Power += seats[i].Power;
                total.Sites += seats[i].Sites;
                total.Flags += seats[i].Flags;
                total.FortHealth += seats[i].FortHealth;
            }
            for (int i = 0; i < count; i++) seats[i].Status = seats[i].Score(total, players);
        }

        static bool IsMilitaryValueUnit(ZObject unit) => unit.IsMobile && !unit.Destroyed && !unit.IsMinion &&
            !unit.IsFortDefender && unit.Type != "crane" && unit.CanAttack();
    }

    public static class ZForceComparison
    {
        public static double Share(double own, double other) => own + other > 0 ? own / (own + other) : .5;

        /// <summary>Signed lead relative to the smaller army, so both sides show the same gap.</summary>
        public static double RelativePercent(double own, double other)
        {
            if (own == other) return 0;
            double smaller = Math.Min(own, other);
            if (smaller <= 0) return own > other ? double.PositiveInfinity : double.NegativeInfinity;
            return (own > other ? 1 : -1) * (Math.Max(own, other) / smaller - 1) * 100;
        }
    }
}
