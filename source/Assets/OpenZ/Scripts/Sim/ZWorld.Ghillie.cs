using System;
using System.Collections.Generic;

namespace OpenZ.Sim
{
    public enum GhilliePhase : byte { Free, Dressing, Concealed, Rising }

    public partial class ZObject
    {
        internal GhilliePhase Ghillie;
        internal const double DiscoveryDelay = 2.25;
        internal double GhillieFlashUntil;
        // Survivors share one history, including when a wingman takes command.
        internal sealed class GhillieHistory
        {
            internal int Discoveries;
            internal double BlockedUntil;
        }
        internal GhillieHistory SquadGhillie;
        internal double GhillieBlockedUntil => (Leader ?? this).SquadGhillie?.BlockedUntil ?? 0;
        internal bool GhillieFlashing(Team viewer) =>
            GhillieFlashUntil > 0 && viewer == Owner && World.GhillieEnabled &&
            !GhillieLocked && !Destroyed && World.Time < GhillieFlashUntil;

        internal bool ShowGhillieCoat(Team viewer) => GhillieHidden ||
            (GhillieFlashing(viewer) && ((int)((World.Time - GhillieFlashUntil + DiscoveryDelay) * 4) & 1) != 0);
        internal bool GhillieReady;
        internal int GhillieMark = -1;
        public bool GhillieLocked => Ghillie != GhilliePhase.Free;
        public bool GhillieHidden => Ghillie == GhilliePhase.Concealed;
        public bool GhillieHiddenFrom(Team side) => GhillieHidden && side != Owner && !World.AreAllied(side, Owner);
        internal ZObject GhillieFired, AmbushTarget, SalvageTarget, Runner;
        internal int GhillieShots;
        internal double GhillieUntil, GhillieIdle, NextGrabCheck, NextSalvo, NextCoverCheck;
        internal double StillSince = -1;
        internal int StillX, StillY;
        internal Dictionary<int,double> Passes;
        internal Dictionary<Team,double> Attention;

        internal static bool GhillieVehicle(ZObject t) =>
            t.Kind == ZKind.Vehicle && t.Drivers.Count > 0 &&
            (t.CanBeSnipedFlag || t.IsApc && t.Drivers.Count == 1 && t.Passengers.Count == 0 && ZWorld.ApcSnipeDeviation ||
             t.Type == "crane" && ZWorld.CraneSnipeDeviation && !t.CraneWorking);

        // Use the current driver's health, so changing crews never inherits a hit counter.
        static int ProgressiveDriverHit(ZObject t, int first, int last)
        {
            int max = Math.Max(1, t.World.S.Unit(t.DriverType)?.MaxHealth ?? t.Drivers[0]);
            int lost = Math.Clamp(max - t.Drivers[0], 0, max);
            return first + (int)Math.Ceiling((last - first) * (double)lost / max);
        }

        static int GhillieDamage(ZObject t) => t.Type switch
        {
            "jeep" => ProgressiveDriverHit(t, 5, 32),
            ZHovercraft.Type => ProgressiveDriverHit(t, 18, 100),
            _ => ZBigTanks.Is(t.Type) && t.DriverType == "psycho" ? 252 : 220
        };

        int DriverDamageForShot(ZObject t, bool ambush)
        {
            if (ambush) return GhillieDamage(t);
            // Normal eligibility still requires an exposed driver after discovery.
            if (World.GhillieEnabled && Type == "sniper" && t.Kind == ZKind.Vehicle &&
                t.Drivers.Count > 0 && World.KnownGhilliePosition(this))
            {
                if (t.Type == "jeep" || t.IsHovercraft) return GhillieDamage(t);
                if (t.Type == "light" || t.Type == ZMTank.Type || t.Type == "heavy")
                    return ProgressiveDriverHit(t, 40, 100);
            }
            return World.DriverHitDamage(this, t);
        }

        static double GhillieChance(ZObject t) => t.Type switch
        {
            "jeep" => .25,
            ZHovercraft.Type => .30,
            "heavy" => .48,
            "light" => .55,
            ZMTank.Type => .50,
            ZMechHp.Type or ZFlameTank.Type => .50,
            "apc" => .61,
            "crane" => .20,
            ZBigTanks.Mammoth => t.DriverType == "psycho" ? .65 : .43,
            ZBigTanks.Bizon => t.DriverType == "psycho" ? .30 : .20,
            _ => .70
        };

        internal void ChangeCover(GhilliePhase phase)
        {
            GhillieFlashUntil = 0;
            Ghillie = phase;
            ClearOrderModes();
            SetStance(phase == GhilliePhase.Concealed || phase == GhilliePhase.Dressing ? ZStance.Prone : ZStance.Stand);
            GhillieReady = false;
            StillSince = -1;
            StopMove();
            Disengage();
            Waypoints.Clear();
            ClearCur();
            if (phase != GhilliePhase.Concealed) ClearAmbush();
        }

        // Discovery delays the next shot without preventing movement or shortening a longer reload.
        internal void SpottedInGhillie()
        {
            if (!GhillieHidden) return;
            GhillieFlashUntil = World.Time + DiscoveryDelay;
            nextDamageTime = Math.Max(nextDamageTime, GhillieFlashUntil);
            Ghillie = GhilliePhase.Free;
            GhillieUntil = 0;
            psDownX = psLastX = CenterX;
            psDownY = psLastY = CenterY;
            psWalk = psSinceTarget = 0;
            psWalked = false;
            if (AttackObject != null && (!CanAttackObject(AttackObject) || !WithinAttackRadius(AttackObject)))
                Disengage();
            ClearAmbush(keepSalvage: true);
        }

        void ClearAmbush(bool keepSalvage = false)
        {
            GhillieFired = null;
            GhillieShots = 0;
            Passes?.Clear();
            Attention?.Clear();
            GhillieMark = -1;
            AmbushTarget = null;
            if (!keepSalvage) SalvageTarget = null;
        }

        bool GhillieProcess(double time)
        {
            if (!GhillieLocked) return false;
            var squad = Leader ?? this;
            if (squad.Destroyed || squad.KillAt >= 0 || !squad.GhillieLocked)
            {
                ChangeCover(GhilliePhase.Free);
                return false;
            }
            StopMove();
            var t = squad.AmbushTarget;
            if (!GhillieHidden || t == null || t.Owner == Team.Neutral || !CanAttackObject(t) ||
                !WithinAttackRadius(t) || squad.NextSalvo > time)
            {
                Disengage();
                return true;
            }
            Engage(t);
            ProcessAttackDamage(time, squad.GhillieMark >= 0);
            return true;
        }

        internal void RunForCrew(ZObject empty)
        {
            ChangeCover(GhilliePhase.Free);
            SquadErrand = empty;
            Waypoints.Add(new ZWaypoint { mode = WpMode.Enter, refId = empty.Id, x = empty.CenterX, y = empty.CenterY, attackTo = false });
            GrabNote(empty);
            PathReissue();
        }

        internal void RecallRunner()
        {
            Waypoints.Clear();
            StopMove();
            PathReissue();
            SquadRunTick(World.Time);
        }
    }

    public sealed partial class ZWorld
    {
        public bool GhillieEnabled;
        internal const int GhillieSetupSeconds = 30;
        readonly List<ZObject> hides = new List<ZObject>();
        const double InitialConcealment = .95, MinimumConcealment = .30;
        const double AlertPerShot = .03, RecoveryPerInterval = .10;
        const double QuietSeconds = 5;
        readonly struct SalvoAlarm
        {
            internal readonly int x, y;
            internal readonly Team side;
            readonly double recoveryStart, interval, nextChance;
            internal SalvoAlarm(ZObject shooter, double now, double chance, int shots)
            {
                x = shooter.CenterX;
                y = shooter.CenterY;
                side = shooter.Owner;
                interval = Math.Max(ZConst.TICK, shooter.AttackSpeed);
                recoveryStart = now + QuietSeconds;
                nextChance = Math.Max(MinimumConcealment, chance - AlertPerShot * shots);
            }

            internal double ChanceAt(double now) => Math.Min(InitialConcealment,
                nextChance + RecoveryPerInterval * Math.Max(0, now - recoveryStart) / interval);
        }
        readonly List<SalvoAlarm> alarms = new List<SalvoAlarm>();
        readonly List<(int x, int y, int id, double until)> burned = new List<(int,int,int,double)>();
        readonly Dictionary<Team,(int id,double start,double last)> spotting = new Dictionary<Team,(int,double,double)>();

        static double Range2(ZObject a, int x, int y) =>
            (double)(a.CenterX-x)*(a.CenterX-x) + (double)(a.CenterY-y)*(a.CenterY-y);
        static double Gap(ZObject a, ZObject b) => Math.Sqrt(Range2(a,b.CenterX,b.CenterY));
        internal bool CanMarkGhillieTarget(ZObject sniper, ZObject target) =>
            GhillieEnabled && sniper.GhillieHidden && EnemyOf(sniper,target) &&
            target.IsUnit && sniper.CanAttackObject(target) &&
            Range2(sniper,target.CenterX,target.CenterY) <= 4.0 * sniper.AttackRadius * sniper.AttackRadius;
        static bool LiveSniper(ZObject o) => o != null && o.Type == "sniper" && o.IsRobot &&
            !o.Destroyed && o.KillAt < 0 && !o.IsFortDefender;
        public void SetTestingGhillie(bool enabled)
        {
            if (UnitTesting == null || GhillieEnabled == enabled) return;
            GhillieEnabled = enabled;
            spotting.Clear();
            if (enabled) return;
            hides.Clear();
            alarms.Clear();
            burned.Clear();
            foreach (var s in UnitObjects)
            {
                if (!LiveSniper(s)) continue;
                if (s.Runner?.SquadErrand != null) s.Runner.RecallRunner();
                s.GhillieFlashUntil = 0;
                s.SquadGhillie = null;
                s.Runner = s.SalvageTarget = null;
                s.GhillieReady = false;
                s.StillSince = -1;
                if (s.GhillieLocked) s.ChangeCover(GhilliePhase.Free);
            }
        }

        bool GhillieCover(ZObject d) => d.Kind == ZKind.MapItem && !d.Destroyed && d.KillAt < 0 &&
            (d.Type == "rock" || d.Type == "hut" || d.Type == DetailPropType || d.Type.StartsWith("map_object",StringComparison.Ordinal) ||
             d.Type == WreckType && (Wrecks.Contains(d) || UnitTesting != null && !d.VehicleWreck && d.IsDestroyableImpass));

        internal bool KnownGhilliePosition(ZObject s)
        {
            foreach (var b in burned)
                if (b.id == s.Id && b.until > Time && Range2(s,b.x,b.y) <= 160*160) return true;
            return false;
        }

        bool CoverAt(ZObject s)
        {
            // Match the normal sniper stance. A prone mesh would be submerged here.
            var terrain = Map.ClassAt(s.CenterX >> 4, s.CenterY >> 4);
            if (terrain == ZClass.Water || terrain == ZClass.DeepWater) return false;
            // The re-entry timer follows the Sniper. Only driver damage depends on the old position.
            if (s.GhillieBlockedUntil > Time) return false;
            foreach (var d in Objects)
            {
                if (!GhillieCover(d)) continue;
                int x = Math.Max(0, Math.Abs(d.CenterX-s.CenterX)-d.WidthPix/2);
                int y = Math.Max(0, Math.Abs(d.CenterY-s.CenterY)-d.HeightPix/2);
                if (x*x+y*y <= 16*16) return true;
            }
            return false;
        }

        void Phase(ZObject s,GhilliePhase phase)
        {
            s.ChangeCover(phase);
            s.GhillieUntil = Time + (phase == GhilliePhase.Dressing ? 3 : 1.5);
            s.GhillieIdle = Time;
            foreach (var m in s.Minions)
                if (LiveSniper(m) && m != s.Runner && !m.SquadReturning && m.SquadErrand == null) m.ChangeCover(phase);
        }

        bool GhillieOrder(Team side, ZObject s, IList<ZWaypoint> orders, out bool ok)
        {
            ok = false;
            var wp = orders.Count == 0 ? ZWaypoint.Cleared : orders[0];
            if (wp.mode == WpMode.GhillieObserve)
            {
                if (!GhillieEnabled) return true;
                var target = Get(wp.refId);
                if (target == null || !target.GhillieHiddenFrom(side) || orderSight.TryGetValue(side,out var sight) && !sight.Sight.CanSee(target.CenterX,target.CenterY))
                {
                    spotting.Remove(side);
                    return true;
                }
                if (!spotting.TryGetValue(side,out var v) || v.id != target.Id || Time-v.last > .35)
                    v = (target.Id,Time,Time);
                spotting[side] = (target.Id,v.start,Time);
                if (Time-v.start >= 1.5) RevealGhillie(target.Leader ?? target);
                ok = true;
                return true;
            }
            if (wp.mode == WpMode.Ghillie)
            {
                if (!GhillieEnabled || !LiveSniper(s)) return true;
                if (s.GhillieHidden || s.Ghillie == GhilliePhase.Dressing)
                    Phase(s,GhilliePhase.Rising);
                else if (s.GhillieReady && !s.Stunned && !s.IsMoving && s.StillX == s.CenterX && s.StillY == s.CenterY && CoverAt(s))
                    Phase(s,GhilliePhase.Dressing);
                else return true;
                ok = true;
                return true;
            }
            if (!s.GhillieLocked)
            {
                if (s.SalvageTarget != null && side == s.Owner) s.SalvageTarget = null;
                return false;
            }
            if (s.GhillieHidden)
            {
                var t = Get(wp.refId);
                if (wp.mode == WpMode.Attack && CanMarkGhillieTarget(s,t))
                    s.GhillieMark = t.Id;
                else if (orders.Count == 0 || wp.mode == WpMode.Move || wp.mode == WpMode.ForceMove)
                    s.GhillieMark = -1;
                else return true;
                s.AmbushTarget = null;
                ok = true;
            }
            return true;
        }

        bool EnemyOf(ZObject s,ZObject t) => t != null && !t.Destroyed && t.KillAt < 0 &&
            t.Owner != Team.Neutral && s.Owner != t.Owner && !AreAllied(s.Owner,t.Owner) && !HiddenFromOrders(s.Owner,t);

        void RevealGhillie(ZObject origin)
        {
            foreach (var s in Objects)
            {
                if (!s.GhillieHidden || s.IsMinion || s.Owner != origin.Owner || Gap(s,origin)>48) continue;
                var history = s.SquadGhillie ??= new ZObject.GhillieHistory();
                history.Discoveries++;
                history.BlockedUntil = Time + 60.0 * (1 + history.Discoveries);
                void RevealMember(ZObject member)
                {
                    // The damage window stays local and fixed even on subsequent discoveries.
                    burned.Add((s.CenterX,s.CenterY,member.Id,Time+120));
                    member.SquadGhillie = history;
                    member.GhillieReady = false;
                    member.SpottedInGhillie();
                }
                RevealMember(s);
                foreach (var m in s.Minions)
                    if (LiveSniper(m)) RevealMember(m);
            }
        }

        void GhillieTick(double dt)
        {
            if (!GhillieEnabled) return;
            hides.Clear();
            for (int i=burned.Count-1;i>=0;i--) if (burned[i].until <= Time) burned.RemoveAt(i);
            for (int i=alarms.Count-1;i>=0;i--) if (alarms[i].ChanceAt(Time) >= InitialConcealment) alarms.RemoveAt(i);
            foreach (var s in UnitObjects)
            {
                if (!LiveSniper(s) || s.IsMinion) continue;
                if (UnitTesting != null && UnitTesting.Held(s)) continue;
                CheckRunner(s);
                if (!s.GhillieLocked)
                {
                    bool moved = s.IsMoving || s.StillX != s.CenterX || s.StillY != s.CenterY;
                    if (s.StillSince < 0 || moved)
                    {
                        s.StillSince = Time;
                        s.StillX = s.CenterX;
                        s.StillY = s.CenterY;
                        s.GhillieReady = false;
                    }
                    if (Time < s.GhillieBlockedUntil || Time-s.StillSince < GhillieSetupSeconds || Time<s.NextCoverCheck) continue;
                    s.NextCoverCheck = Time+.5;
                    s.GhillieReady = !s.Stunned && s.Runner == null && s.SquadErrand == null && !s.SquadReturning && CoverAt(s);
                    if (s.GhillieReady && s.Waypoints.Count == 0 && GhillieBotControls(s.Owner) && AmbushSite(s))
                        SendWaypoints(s.Owner,s,new[]{new ZWaypoint { mode = WpMode.Ghillie }},true);
                    continue;
                }
                if (!s.GhillieHidden && s.GhillieUntil <= Time)
                    Phase(s,s.Ghillie == GhilliePhase.Dressing ? GhilliePhase.Concealed : GhilliePhase.Free);
                if (!s.GhillieHidden) continue;
                if (Detected(s,dt)) { RevealGhillie(s); continue; }
                hides.Add(s);
                AimGhillie(s);
                if (s.AmbushTarget != null || s.Runner != null || s.SalvageTarget != null) s.GhillieIdle = Time;
                else if (GhillieBotControls(s.Owner) && Time-s.GhillieIdle >= 30)
                    SendWaypoints(s.Owner,s,new[]{new ZWaypoint { mode = WpMode.Ghillie }},true);
            }
        }

        // Both bot generations use the same optional ambush orders, outside their planners.
        bool GhillieBotControls(Team owner)
        {
            foreach (var bot in Bots)
                if (!bot.Ignored && bot.Team == owner) return true;
            return false;
        }

        bool AmbushSite(ZObject s)
        {
            foreach (var t in UnitObjects)
                if (EnemyOf(s,t) && CrewTarget(t) && s.WithinAttackRadius(t)) return true;
            for (int x=Math.Max(0,(s.CenterX-s.AttackRadius)>>4); x<Map.width && x<=(s.CenterX+s.AttackRadius)>>4;x++)
                for (int y=Math.Max(0,(s.CenterY-s.AttackRadius)>>4); y<Map.height && y<=(s.CenterY+s.AttackRadius)>>4;y++)
                    if (Map.ClassAt(x,y)==ZClass.Road && Range2(s,x*16+8,y*16+8)<=s.AttackRadius*s.AttackRadius) return true;
            return false;
        }

        static double PassiveChance(double d) => d<=8 ? .6 : d<=16 ? .6-(d-8)*.05 :
            d<=24 ? .2-(d-16)*.01875 : Math.Max(0,(32-d)*.00625);

        static double DriverDetection(ZObject observer, double chance)
        {
            if (observer.Kind != ZKind.Vehicle || observer.Drivers.Count == 0 ||
                string.IsNullOrEmpty(observer.DriverType) || observer.DriverType == "grunt")
                return chance;
            return Math.Min(1, chance * (observer.DriverType == "sniper" ? 1.60 : 1.15));
        }

        bool Detected(ZObject s,double dt)
        {
            s.Passes ??= new Dictionary<int,double>();
            // A single random threshold per pass makes approach speed irrelevant.
            foreach (var t in UnitObjects)
            {
                if (!t.IsMobile) continue;
                if (Range2(s,t.CenterX,t.CenterY)>=32*32) { s.Passes.Remove(t.Id); continue; }
                if (!EnemyOf(s,t)) continue;
                double d = Gap(s,t);
                // Reuse the threshold until this unit leaves proximity.
                if (!s.Passes.TryGetValue(t.Id,out var roll)) s.Passes[t.Id] = roll = Rng.Roll();
                if (roll < DriverDetection(t,PassiveChance(d))) return true;
            }
            foreach (var bot in Bots)
            {
                if (bot.Ignored || bot.Team == s.Owner || AreAllied(bot.Team,s.Owner)) continue;
                int n=0;
                foreach (var ally in UnitObjects)
                    if (ally.Owner == bot.Team && ally.IsMobile && !ally.IsMinion && !ally.Destroyed &&
                        ally.KillAt < 0 && Range2(s,ally.CenterX,ally.CenterY)<=144*144 && ++n==6) break;
                if (n<2) { s.Attention?.Remove(bot.Team); continue; }
                double median = bot.Difficulty switch
                {
                    ZBotDifficulty.Zod => 6,
                    ZBotDifficulty.Skilled or ZBotDifficulty.Hard => 12,
                    ZBotDifficulty.Alright or ZBotDifficulty.Normal => 25,
                    _ => 45
                };
                s.Attention ??= new Dictionary<Team,double>();
                if (!s.Attention.TryGetValue(bot.Team,out double left))
                    left = -Math.Log(Math.Max(1e-12,1-Rng.Roll())) / Math.Log(2);
                left -= dt*(n-1)/(5*median);
                if (left<=0) return true;
                s.Attention[bot.Team] = left;
            }
            return false;
        }

        bool CrewTarget(ZObject t) => (ZObject.GhillieVehicle(t) || t.Kind == ZKind.Cannon && t.CanBeSniped()) && !SnipeHeld(t);

        bool Capturing(ZObject s,ZObject t)
        {
            if (!t.IsRobot || t.PathMode != WpMode.Enter || t.Waypoints.Count==0 ||
                t.SquadErrand==null && (t.IsMinion || t.Minions.Count!=0)) return false;
            var empty=Get(t.Waypoints[0].refId);
            return empty != null && empty.CanBeEntered() && s.WithinAttackRadius(empty);
        }

        void AimGhillie(ZObject s)
        {
            var marked = s.GhillieMark < 0 ? null : Get(s.GhillieMark);
            if (s.GhillieMark >= 0 && !CanMarkGhillieTarget(s,marked)) s.GhillieMark=-1;
            s.AmbushTarget=null;
            double best=double.MaxValue;
            foreach (var t in UnitObjects)
            {
                if (!s.WithinAttackRadius(t) || !EnemyOf(s,t) || !s.CanAttackObject(t))
                    continue;
                if (s.GhillieMark >= 0)
                {
                    if (t.Id!=s.GhillieMark) continue;
                }
                else if (!CrewTarget(t) && !Capturing(s,t)) continue;
                double distance=Gap(s,t);
                if (distance<best) { best=distance; s.AmbushTarget=t; }
            }
        }

        double LocalConcealment(ZObject shooter)
        {
            double chance = InitialConcealment;
            foreach (var alarm in alarms)
                if (alarm.side == shooter.Owner && Range2(shooter, alarm.x, alarm.y) <= 160 * 160)
                    chance = Math.Min(chance, alarm.ChanceAt(Time));
            return chance;
        }

        static double GhillieSalvoPenalty(ZObject shooter, ZObject target, double distance)
        {
            double close = distance <= 8 ? 1 : distance <= 16 ? 1 - (distance - 8) * .075 :
                Math.Max(0, (32 - distance) * .025);
            double proximity = Math.Max(0, 1 - distance / Math.Max(1, shooter.AttackRadius));
            // Only the closing component of the target's actual velocity contributes.
            double x = shooter.CenterX - target.CenterX, y = shooter.CenterY - target.CenterY;
            double dot = x * target.Dx + y * target.Dy;
            double speed2 = target.Dx * target.Dx + target.Dy * target.Dy;
            double facing2 = dot > 0 ? dot * dot / ((x * x + y * y) * speed2) : 0;
            // A lateral approach gives the three main tanks less spotting help from proximity.
            double proximityWeight = target.Type == "light" || target.Type == ZMTank.Type || target.Type == "heavy"
                ? .20 + .10 * facing2 : .50;
            return Math.Max(close, proximityWeight * proximity + .1875 * facing2);
        }

        // Two shots give the reference detection chance. Combine the actual shots
        // with one random draw so a miss still exposes the squad.
        static double SalvoConcealment(double stay, double penalty, int shots)
        {
            double remain = Math.Max(0, stay - penalty);
            return shots == 2 ? remain : Math.Pow(remain, .5 * shots);
        }

        static double SalvoRemaining(ZObject target, double stay, double concealment)
        {
            double risk = 1 - concealment;
            double remaining = concealment - (DriverDetection(target, risk) - risk);
            // Open seats notice repeated volleys faster. A fresh position has no extra risk.
            if (target.Type == "jeep" || target.IsHovercraft) remaining *= 1 - (InitialConcealment - stay);
            return remaining;
        }

        void FinishGhillieSalvos()
        {
            if (!GhillieEnabled) return;
            foreach (var s in hides)
            {
                var t=s.GhillieFired;
                s.GhillieFired=null;
                int shots=s.GhillieShots;
                s.GhillieShots=0;
                if (t==null || shots==0 || !s.GhillieHidden) continue;
                s.NextSalvo = Time + s.AttackSpeed;
                if (t.CanBeEntered()) { s.SalvageTarget=t; s.NextGrabCheck=Time; }
                double stay = LocalConcealment(s);
                alarms.Add(new SalvoAlarm(s, Time, stay, shots));
                double d=Gap(s,t);
                foreach (var e in UnitObjects)
                    if (e.IsMobile && EnemyOf(s,e)) d=Math.Min(d,Gap(s,e));
                double concealment = SalvoConcealment(stay,GhillieSalvoPenalty(s,t,d),shots);
                if (Rng.Roll()>=SalvoRemaining(t,stay,concealment)) RevealGhillie(s);
            }
        }

        static double SegmentDistance(ZObject from, ZObject to,int x,int y)
        {
            double u=to.CenterX-from.CenterX,v=to.CenterY-from.CenterY;
            double a=x-from.CenterX,b=y-from.CenterY;
            double p=Math.Min(1,Math.Max(0,(a*u+b*v)/Math.Max(1,u*u+v*v)));
            return Math.Sqrt((a-p*u)*(a-p*u)+(b-p*v)*(b-p*v));
        }

        bool SafeRun(ZObject r,ZObject t)
        {
            if (!Path.DirectPathPossible(r.CenterX,r.CenterY,t.CenterX,t.CenterY,true,false)) return false;
            foreach (var e in UnitObjects)
                if (e.IsUnit && EnemyOf(r,e) && e.CanAttack() &&
                    SegmentDistance(r,t,e.CenterX,e.CenterY)<=e.AttackRadius+e.DamageRadius+r.WidthPix/2) return false;
            foreach (var m in missiles)
                if (SegmentDistance(r,t,m.x,m.y)<=m.radius+r.WidthPix/2) return false;
            foreach (var m in newMissiles)
                if (SegmentDistance(r,t,m.x,m.y)<=m.radius+r.WidthPix/2) return false;
            return true;
        }

        void CheckRunner(ZObject s)
        {
            var t=s.SalvageTarget;
            var runner=s.Runner;
            if (runner!=null)
            {
                if (!LiveSniper(runner) || runner.Leader!=s) { s.Runner=null; return; }
                if (runner.SquadErrand!=null)
                {
                    if (!runner.SquadErrand.CanBeEntered() || !SafeRun(runner,runner.SquadErrand)) runner.RecallRunner();
                    return;
                }
                if (runner.SquadReturning) return;
                s.Runner=null;
                if (s.GhillieHidden && Gap(s,runner) <= ZPathing.RegroupDistance && runner.Waypoints.Count == 0) runner.ChangeCover(GhilliePhase.Concealed);
            }
            if (t==null || Time<s.NextGrabCheck) return;
            if (!s.GhillieHidden && (s.GhillieLocked || s.Waypoints.Count != 0 || s.HoldPosition))
            {
                s.SalvageTarget=null;
                return;
            }
            s.NextGrabCheck=Time+.5;
            if (!t.CanBeEntered() || t.KillAt>=0 || !s.WithinAttackRadius(t)) { s.SalvageTarget=null; return; }
            if (t.AutoEnterLocked || s.GhillieMark>=0 && s.GhillieMark!=t.Id) return;
            foreach (var m in s.Minions)
                if (LiveSniper(m) && m.GhillieHidden == s.GhillieHidden && !m.Stunned && !m.SquadReturning && m.SquadErrand==null && m.Waypoints.Count==0 && SafeRun(m,t))
                {
                    s.Runner=m;
                    m.RunForCrew(t);
                    return;
                }
            if (!s.GhillieHidden && s.Minions.Count==0 && !s.Stunned && SafeRun(s,t))
            {
                s.SalvageTarget=null;
                s.Waypoints.Add(new ZWaypoint { mode=WpMode.Enter,refId=t.Id,x=t.CenterX,y=t.CenterY });
            }
        }
    }
}
