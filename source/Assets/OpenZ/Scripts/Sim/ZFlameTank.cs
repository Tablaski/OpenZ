using System;

namespace OpenZ.Sim
{
    public static class ZFlameTank
    {
        public const string Type = "flame_tank";
        public const double BurstSeconds = 5, CooldownSeconds = 3, PulseSeconds = 0.15;
        public const int PulseDamage = 225;
        const double MediumRangeFactor = 1.05;
        public const int BuildSeconds = 280;

        internal static double FiringDuration(double seconds) => seconds == 0 ? 0 : Math.Max(ZConst.TICK, seconds);

        internal static double SustainedDps(int damage, double interval, double burst, double cooldown)
        {
            if (burst == 0 || cooldown == 0) return damage / interval;
            return damage * Math.Ceiling(burst / interval - 1e-8) / (burst + cooldown);
        }

        internal static void Fill(ZSettings settings)
        {
            var medium = settings.Unit(ZMTank.Type);
            var row = settings.Unit(Type);
            row.name = Type;
            row.move_speed = medium.move_speed;
            row.max_run_time = medium.max_run_time;
            row.health = medium.health;
            row.build_time = BuildSeconds;
            row.attack_radius = (int)Math.Round(medium.attack_radius * MediumRangeFactor, MidpointRounding.AwayFromZero);
            row.attack_damage = (PulseDamage + 0.5) / ZConst.MAX_UNIT_HEALTH;
            row.attack_speed = PulseSeconds;
            row.attack_damage_chance = 1;
        }
    }

    public partial class ZObject
    {
        public double FlameBurstStartedAt { get; private set; } = double.NegativeInfinity;
        public double FlameBurstDuration => ZFlameTank.FiringDuration(U?.flame_burst_seconds ?? ZFlameTank.BurstSeconds);
        public double FlameCooldownDuration => Math.Max(0, U?.flame_cooldown_seconds ?? ZFlameTank.CooldownSeconds);
        public double FlamePulseInterval => Math.Max(ZConst.TICK, U?.attack_speed ?? ZFlameTank.PulseSeconds);
        double flamePulseIndex;
        // The duel replica carries these presentation values from the authority.
        public double FlameLastFiringAt { get; private set; } = double.NegativeInfinity;
        public double FlameHeat { get; private set; }
        public double FlameHeatCooldown { get; private set; }

        public bool FlameFiringAt(double time) => Math.Abs(time - FlameLastFiringAt) < ZConst.TICK * 0.5;

        public double FlameHeatAt(double time)
        {
            if (FlameFiringAt(time)) return FlameHeat;
            double cooldown = FlameHeatCooldown;
            return cooldown > 0 ? FlameHeat * Math.Max(0, 1 - (time - FlameLastFiringAt) / cooldown) : 0;
        }

        // The cycle advances in simulation time even when a target is lost.
        void FlameTankFire(double time, ZObject target)
        {
            if (Stunned) return;
            if (!CanAttackObject(target)) { Disengage(); return; }
            if (!WithinAttackRadius(target) || LosHoldShot(target)) return;

            double burst = FlameBurstDuration, cooldown = FlameCooldownDuration;
            bool continuous = burst == 0 || cooldown == 0;
            double elapsed = time - FlameBurstStartedAt;
            if (double.IsPositiveInfinity(elapsed) || (!continuous && elapsed + 1e-8 >= burst + cooldown))
            {
                FlameBurstStartedAt = time;
                flamePulseIndex = 0;
                elapsed = 0;
            }
            if (!continuous && elapsed + 1e-8 >= burst) return;

            double heatSeconds = burst == 0 ? ZFlameTank.BurstSeconds : burst;
            FlameHeat = Math.Min(1, FlameHeatAt(time - ZConst.TICK) + ZConst.TICK / heatSeconds);
            FlameLastFiringAt = time;
            FlameHeatCooldown = cooldown;

            double interval = FlamePulseInterval;
            if (elapsed + 1e-8 < flamePulseIndex * interval) return;
            flamePulseIndex = Math.Floor((elapsed + 1e-8) / interval) + 1;

            double aimX = target.CenterX - CenterX, aimY = target.CenterY - CenterY;
            double aimLength = Math.Sqrt(aimX * aimX + aimY * aimY);
            if (aimLength < 1e-8) return;
            aimX /= aimLength;
            aimY /= aimLength;
            GroundFireShot(target);
            Burn(target);
            int robots = target.IsRobot ? 1 : 0;
            for (int i = 0; i < World.Objects.Count; i++)
            {
                if (robots >= 4) break;
                var other = World.Objects[i];
                if (!other.IsRobot || other == target || other.Owner == Team.Neutral ||
                    !CanAttackObject(other) || !WithinAttackRadius(other) || LosHoldShot(other)) continue;

                double x = other.CenterX - CenterX, y = other.CenterY - CenterY;
                double along = x * aimX + y * aimY;
                double across = Math.Abs(x * aimY - y * aimX);
                if (along <= 0 || along > aimLength + 8 || across > 4 + 0.09 * along) continue;
                Burn(other);
                ++robots;
            }

            void Burn(ZObject victim)
            {
                victim.LastFireHit = time;
                victim.LastEnemyHit = time;
                victim.DamageHealth(Damage, Id);
                World.Emit(ZEventType.Hitscan, this, victim, victim.CenterX, victim.CenterY, 0, 0, true, victim != target);
                World.UpdateObjectHealth(victim, Id);
            }
        }
    }
}

