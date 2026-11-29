using System;

namespace OpenZ.Sim
{
    public static class ZFlameTank
    {
        public const string Type = "flame_tank";
        public const double BurstSeconds = 5, CooldownSeconds = 3, PulseSeconds = 0.15;
        public const int DamagePerBarrel = 90, MaximumRange = 144, FullDamageRange = 120;
        public const int BuildSeconds = 267;

        public static double DamageScale(double distance) =>
            1 - 0.40 * Math.Max(0, Math.Min(1, (distance - FullDamageRange) / (MaximumRange - FullDamageRange)));

        internal static void Fill(ZSettings settings)
        {
            var medium = settings.Unit(ZMTank.Type);
            var row = settings.Unit(Type);
            row.name = Type;
            row.move_speed = medium.move_speed;
            row.max_run_time = medium.max_run_time;
            row.health = (medium.health + settings.Unit("heavy").health) / 2;
            row.build_time = BuildSeconds;
            row.attack_radius = MaximumRange;
            row.attack_damage = (2 * DamagePerBarrel + 0.5) / ZConst.MAX_UNIT_HEALTH;
            row.attack_speed = PulseSeconds;
            row.attack_damage_chance = 1;
        }
    }

    public partial class ZObject
    {
        public double FlameBurstStartedAt { get; private set; } = double.NegativeInfinity;
        public double FlameBurstDuration => Math.Max(ZConst.TICK, U?.flame_burst_seconds ?? ZFlameTank.BurstSeconds);
        public double FlameCooldownDuration => Math.Max(0, U?.flame_cooldown_seconds ?? ZFlameTank.CooldownSeconds);
        public double FlamePulseInterval => Math.Max(ZConst.TICK, U?.attack_speed ?? ZFlameTank.PulseSeconds);
        int flamePulseIndex;

        // The cycle advances in simulation time even when a target is lost.
        void FlameTankFire(double time, ZObject target)
        {
            if (Stunned) return;
            if (!CanAttackObject(target)) { Disengage(); return; }
            if (!WithinAttackRadius(target) || LosHoldShot(target)) return;

            double elapsed = time - FlameBurstStartedAt;
            if (elapsed >= FlameBurstDuration + FlameCooldownDuration)
            {
                FlameBurstStartedAt = time;
                flamePulseIndex = 0;
                elapsed = 0;
            }
            double interval = FlamePulseInterval;
            if (elapsed >= FlameBurstDuration || elapsed + 1e-8 < flamePulseIndex * interval) return;
            flamePulseIndex = (int)Math.Floor((elapsed + 1e-8) / interval) + 1;

            double aimX = target.CenterX - CenterX, aimY = target.CenterY - CenterY;
            double aimLength = Math.Sqrt(aimX * aimX + aimY * aimY);
            if (aimLength < 1e-8) return;
            aimX /= aimLength;
            aimY /= aimLength;
            bool moving = !IsZ(BehaviorStepDx) || !IsZ(BehaviorStepDy);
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
                double x = victim.CenterX - CenterX, y = victim.CenterY - CenterY;
                // Building range is measured to its footprint by the normal attack-range check.
                double distance = victim.Kind == ZKind.Building ? ZFlameTank.MaximumRange : Math.Sqrt(x * x + y * y);
                victim.LastFireHit = time;
                victim.LastEnemyHit = time;
                int damage = moving ? (int)Math.Round(Damage * ZFlameTank.DamageScale(distance)) : Damage;
                victim.DamageHealth(damage, Id);
                World.Emit(ZEventType.Hitscan, this, victim, victim.CenterX, victim.CenterY, 0, 0, true, victim != target);
                World.UpdateObjectHealth(victim, Id);
            }
        }
    }
}

