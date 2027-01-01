using System;
using System.Collections.Generic;

namespace OpenZ.Sim
{
    public enum GhilliePhase : byte { Free, Dressing, Concealed, Rising }

    public partial class ZObject
    {
        internal GhilliePhase Ghillie;
        internal const double DiscoveryDelay = 2.5;
        internal double GhillieFlashUntil;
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
        internal double GhillieUntil, GhillieIdle, NextGrabCheck, NextSalvo, NextCoverCheck;
        internal double StillSince = -1;
        internal int StillX, StillY;
        internal Dictionary<int,double> Passes;
        internal Dictionary<int,int> PassingSalvos;
        internal Dictionary<Team,double> Attention;

        internal static bool GhillieVehicle(ZObject t) =>
            t.Kind == ZKind.Vehicle && t.Drivers.Count > 0 &&
            (t.CanBeSnipedFlag || t.IsApc && t.Drivers.Count == 1 && t.Passengers.Count == 0 && ZWorld.ApcSnipeDeviation ||
             t.Type == "crane" && ZWorld.CraneSnipeDeviation && !t.CraneWorking);

        // One exposed-driver attempt per shooter after the ambushed crew spots the squad.
        internal ZObject AmbushedVehicle;
        bool followUpSpent;
        internal bool TakeFollowUp()
        {
            if (followUpSpent) return false;
            followUpSpent = true;
            return true;
        }

        internal bool IsAmbushFollowUp(ZObject target) =>
            !GhillieHidden && target == AmbushedVehicle && World.GhillieEnabled;

        static int GhillieDamage(ZObject t) =>
            t.Type == "jeep" || t.Type == ZHovercraft.Type ? 275 :
            ZBigTanks.Is(t.Type) && t.DriverType == "psycho" ? 252 : 220;

        static double GhillieChance(ZObject t) => t.Type switch
        {
            "jeep" => .65,
            ZHovercraft.Type => .58,
            "heavy" => .555,
            "light" => .62,
            ZMTank.Type => .58,
            ZMechHp.Type => .60,
            ZFlameTank.Type => .61,
            "apc" => .61,
            "crane" => .51,
            ZBigTanks.Mammoth or ZBigTanks.Bizon => t.DriverType == "psycho" ? .81 : .54,
            _ => .70
        };

        internal void ChangeCover(GhilliePhase phase)
        {
            AmbushedVehicle = null;
            followUpSpent = false;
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
            Passes?.Clear();
            PassingSalvos?.Clear();
            Attention?.Clear();
            GhillieMark = -1;
            AmbushTarget = null;
            if (!keepSalvage) SalvageTarget = null;
        }

        bool GhillieProcess(double time)
        {
            // A brief loss of sight or crossing the edge of range must not renew crew shots.
            var seat = AmbushedVehicle;
            if (seat != null && (!World.GhillieEnabled || seat.Destroyed || seat.KillAt >= 0 ||
                seat.Owner == Team.Neutral || seat.Owner == Owner || World.AreAllied(Owner, seat.Owner) ||
                !InWeaponReach(seat, AttackRadius + 16)))
                AmbushedVehicle = null;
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
        readonly List<ZObject> hides = new List<ZObject>();
        const double InitialConcealment = .95, MinimumConcealment = .30, SalvoStep = .10;
        const double QuietSeconds = 5;
        readonly struct SalvoAlarm
        {
            internal readonly int x, y;
            internal readonly Team side;
            readonly double recoveryStart, interval, nextChance;
            internal SalvoAlarm(ZObject shooter, double now, double chance)
            {
                x = shooter.CenterX;
                y = shooter.CenterY;
                side = shooter.Owner;
                interval = Math.Max(ZConst.TICK, shooter.AttackSpeed);
                recoveryStart = now + QuietSeconds;
                nextChance = Math.Max(MinimumConcealment, chance - SalvoStep);
            }

            internal double ChanceAt(double now) => Math.Min(InitialConcealment,
                nextChance + SalvoStep * Math.Max(0, now - recoveryStart) / interval);
        }
        readonly List<SalvoAlarm> alarms = new List<SalvoAlarm>();
        readonly List<(int x, int y, int id, double until)> burned = new List<(int,int,int,double)>();
        readonly Dictionary<Team,(int id,double start,double last)> spotting = new Dictionary<Team,(int,double,double)>();

        static double Range2(ZObject a, int x, int y) =>
            (double)(a.CenterX-x)*(a.CenterX-x) + (double)(a.CenterY-y)*(a.CenterY-y);
        static double Gap(ZObject a, ZObject b) => Math.Sqrt(Range2(a,b.CenterX,b.CenterY));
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
                s.Runner = s.SalvageTarget = null;
                s.GhillieReady = false;
                s.StillSince = -1;
                if (s.GhillieLocked) s.ChangeCover(GhilliePhase.Free);
            }
        }

        bool GhillieCover(ZObject d) => d.Kind == ZKind.MapItem && !d.Destroyed && d.KillAt < 0 &&
            (d.Type == "rock" || d.Type == "hut" || d.Type == DetailPropType || d.Type.StartsWith("map_object",StringComparison.Ordinal) ||
             d.Type == WreckType && (Wrecks.Contains(d) || UnitTesting != null && !d.VehicleWreck && d.IsDestroyableImpass));

        bool CoverAt(ZObject s)
        {
            // Match the normal sniper stance. A prone mesh would be submerged here.
            var terrain = Map.ClassAt(s.CenterX >> 4, s.CenterY >> 4);
            if (terrain == ZClass.Water || terrain == ZClass.DeepWater) return false;
            foreach (var b in burned)
                if (b.id == s.Id && b.until > Time && Range2(s,b.x,b.y) <= 160*160) return false;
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
                if (wp.mode == WpMode.Attack && EnemyOf(s,t) && t.IsUnit && s.CanAttackObject(t))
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
                burned.Add((s.CenterX,s.CenterY,s.Id,Time+120));
                foreach (var m in s.Minions) if (m != null) burned.Add((s.CenterX,s.CenterY,m.Id,Time+120));
                s.SpottedInGhillie();
                foreach (var m in s.Minions)
                    if (LiveSniper(m)) m.SpottedInGhillie();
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
                    if (Time-s.StillSince < 30 || Time<s.NextCoverCheck) continue;
                    s.NextCoverCheck = Time+.5;
                    s.GhillieReady = !s.Stunned && s.Runner == null && s.SquadErrand == null && !s.SquadReturning && CoverAt(s);
                    if (s.GhillieReady && s.Waypoints.Count == 0 && HasModernBot(s.Owner) && AmbushSite(s))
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
                else if (HasModernBot(s.Owner) && Time-s.GhillieIdle >= 30)
                    SendWaypoints(s.Owner,s,new[]{new ZWaypoint { mode = WpMode.Ghillie }},true);
            }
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
                if (roll < PassiveChance(d)) return true;
            }
            foreach (var bot in Bots)
            {
                if (bot.Ignored || !ZAiDifficulty.IsModern(bot.Difficulty) || bot.Team == s.Owner || AreAllied(bot.Team,s.Owner)) continue;
                int n=0;
                foreach (var ally in UnitObjects)
                    if (ally.Owner == bot.Team && ally.IsMobile && !ally.IsMinion && !ally.Destroyed &&
                        ally.KillAt < 0 && Range2(s,ally.CenterX,ally.CenterY)<=144*144 && ++n==6) break;
                if (n<2) { s.Attention?.Remove(bot.Team); continue; }
                double median = bot.Difficulty switch { ZBotDifficulty.Zod => 6, ZBotDifficulty.Skilled => 12,
                    ZBotDifficulty.Alright => 25, _ => 45 };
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
            if (marked == null || marked.Destroyed || marked.KillAt>=0 || marked.Owner==Team.Neutral ||
                marked.Owner==s.Owner || AreAllied(marked.Owner,s.Owner)) s.GhillieMark=-1;
            s.AmbushTarget=null;
            double best=double.MaxValue;
            foreach (var t in UnitObjects)
            {
                if (!s.WithinAttackRadius(t) || !EnemyOf(s,t) || !s.CanAttackObject(t))
                {
                    s.PassingSalvos?.Remove(t.Id);
                    continue;
                }
                bool driving = t.Kind == ZKind.Vehicle && (t.Dx != 0 || t.Dy != 0);
                if (!driving) s.PassingSalvos?.Remove(t.Id);
                if (s.GhillieMark >= 0)
                {
                    if (t.Id!=s.GhillieMark) continue;
                }
                else
                {
                    if (!CrewTarget(t) && !Capturing(s,t)) continue;
                    if (driving)
                    {
                        if ((t.CenterX-s.CenterX)*t.Dx+(t.CenterY-s.CenterY)*t.Dy<0) continue;
                        if (s.PassingSalvos != null && s.PassingSalvos.TryGetValue(t.Id, out int fired) && fired >= 3) continue;
                    }
                }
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

        void FinishGhillieSalvos()
        {
            if (!GhillieEnabled) return;
            foreach (var s in hides)
            {
                var t=s.GhillieFired;
                s.GhillieFired=null;
                if (t==null || !s.GhillieHidden) continue;
                s.NextSalvo = Time + s.AttackSpeed;
                if (t.Kind == ZKind.Vehicle && (t.Dx != 0 || t.Dy != 0))
                {
                    s.PassingSalvos ??= new Dictionary<int,int>();
                    s.PassingSalvos.TryGetValue(t.Id, out int fired);
                    s.PassingSalvos[t.Id] = fired + 1;
                }
                if (t.CanBeEntered()) { s.SalvageTarget=t; s.NextGrabCheck=Time; }
                double stay = LocalConcealment(s);
                alarms.Add(new SalvoAlarm(s, Time, stay));
                double d=Gap(s,t);
                foreach (var e in UnitObjects)
                    if (e.IsMobile && EnemyOf(s,e)) d=Math.Min(d,Gap(s,e));
                double penalty=d<=8 ? 1 : d<=16 ? 1-(d-8)*.075 : Math.Max(0,(32-d)*.025);
                if (Rng.Roll()>=stay-penalty) RevealGhillie(s);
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
