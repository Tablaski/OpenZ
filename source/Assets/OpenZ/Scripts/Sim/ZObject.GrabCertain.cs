using System;

namespace OpenZ.Sim
{
                 
                                                                                                                                 
                                                          
                                                                                                                                
                                                                                                                               
                                                                                                                     
                                                                                                                               
                                                                                                                               
                                                                                                                                
                                                                                                                      
                                                                                                 
                                                                                                                            
                                                                                                                          
                                                                                                                                
                                                                                                                             
                                                                                                                               
                     
                                                                                                                                  
                                                                                                                               
                                                                                                              
                                                       
                                                                                                                                
                                                                                                                                 
                                                                                              
                                                                                                                                  
                                                                                                                              
                                                                                                                                
                                                                                                                                
                                                                                                                              
                                                                                                                              
                                                                                                                                
                                                                                                                                 
                                                                                                                             
                                                    
                  
    public partial class ZObject
    {
        int grabId = -1; double grabBest, grabIdle, grabSeen, grabWayNext;

        /// <summary>DV84: the target of this unit's own running auto-capture (-1 = none). Checks.</summary>
        public int GrabTargetId => grabId;

        static bool GrabMode(WpMode m) => m == WpMode.Move || m == WpMode.Enter || m == WpMode.PickupGrenades;

        /// <summary>DV84: this unit has just given itself the auto-capture waypoint on t.</summary>
        void GrabNote(ZObject t)
        {
            if (!ZWorld.GrabCertainDeviation || t == null) return;
            grabId = t.Id; grabBest = double.MaxValue; grabIdle = 0; grabSeen = World.Time;
        }

                                                                                                                                  
                                                                                                                                
                                                                                                                          
                                                                                                                                 
                                                                                                                    
                                                                                                                                  
                                                                                                                             
                                                                                                              
        void GrabWatch(double time)
        {
            if (grabId < 0) return;
            if (!ZWorld.GrabCertainDeviation) { grabId = -1; return; }
            double step = time - grabSeen; grabSeen = time;
            var t = World.Get(grabId);
            bool open = t != null && !t.Destroyed && t.KillAt < 0 &&
                        (t.Type == "flag" ? t.Owner != Owner : t.Type == "grenades" ? t.Grenades > 0 && CanPickupGrenades() : t.CanBeEntered());
            if (!open) { grabId = -1; return; }
            int at = -1;
            for (int i = 0; i < Waypoints.Count; i++) if (Waypoints[i].refId == grabId && !Waypoints[i].playerGiven && GrabMode(Waypoints[i].mode)) { at = i; break; }
            if (at < 0) { GrabGiveUp(time); ZWorld.GrabFails++; return; }
            var front = Waypoints[0].mode;
            if (AttackObject != null || Stunned || PathPending || (at > 0 && (front == WpMode.Attack || front == WpMode.Agro || front == WpMode.Dodge)) ||
                (World.Pathing != null && World.Pathing.GrabWaitOk(this))) return;               // fighting, waiting for its path or for its turn: the clock waits (a step aside or back-off in front does not stop it)
            if (at == 0 && cur.gotPfResponse && lastWp.Equals(Waypoints[0]))                    // walking the grab waypoint itself on a known path (cur belongs to it)
            {
                double rem = PathRemaining();
                if (rem < grabBest - ZWorld.GrabProgressPx) { grabBest = rem; grabIdle = 0; return; }   // nearer along its way
                if (rem > grabBest + ZWorld.GrabReplanPx) grabBest = rem;                       // a new, longer plan (a way round): measured from here, no progress counted
            }
            grabIdle += step;
            if (grabIdle < Math.Max(ZWorld.GrabStallSeconds, 2.0 * ZWorld.GrabProgressPx / Math.Max(1.0, RealMoveSpeed))) return;   // (a very slow unit gets the time for twice the distance)
            if (at == 0) KillWP(); else { Waypoints.RemoveAt(at); UpdatedWaypoints = true; }      // (the squad copies the list in this tick's side-effect pass)
            GrabGiveUp(time); ZWorld.GrabStalls++;
        }

        void GrabGiveUp(double time)
        {
            PS.Remember(grabId, time + ZWorld.GrabFailMemory);
            grabId = -1;
        }

        /// <summary>DV84, ProcessMoveWP of a stoppable move, after the attack-move check: on the player's plain move a squad leader
        /// or a vehicle takes a flag, or (robots, once per order) an empty vehicle, right beside its way (true = the grab waypoint
        /// is now in front).</summary>
        bool GrabOnTheWay(ZWaypoint wp)
        {
            if (!ZWorld.GrabCertainDeviation || !ZWorld.GrabPolicyDeviation || IsMinion || !wp.playerGiven || !wp.attackTo || wp.mode != WpMode.Move) return false;
            double time = World.Time;
            if (time < grabWayNext) return false;
            grabWayNext = time + 0.5;
            if (!World.IsHumanTeam(Owner) || World.CalmStart(Owner) || (World.GameOver && ZWorld.EndFreezeDeviation)) return false;
            if (!CanAttack() || !CanMove || Stunned || HoldPosition || AttackObject != null) return false;
            // An explicit capture is already in progress. Do not send a second member to the very same flag.
            if (wp.refId >= 0)
            {
                var goal = World.Get(wp.refId);
                if (goal != null && goal.Type == "flag" && goal.Owner != Owner) return false;
            }
            int mg = MarchGrabStep(wp); if (mg != 0) return mg == 2;                              // 1.5 DV203 (kit march_grab_r3): one robot of the squad takes a flag (220 px) or an empty gun (80 px) on the way, the rest walk on (Sim/ZObject.MarchGrab.cs)
            ZObject best = null; double bd = double.MaxValue; bool bestEnter = false;
            if (!MarchGrabOwnsFlags) foreach (var f in World.Flags)                             // 1.5 DV203 (kit march_grab_r3): a robot's flags are DV203's look above
            {
                if (f.Owner == Owner) continue;
                double d = Dist(CenterX, CenterY, f.CenterX, f.CenterY);
                if (d > ZWorld.CloseGrabPx || d >= bd || GrabClaimed(f) || PathUnreachable(f) || !CanSee(f) || World.Pathing?.CanAutoFlag(this, f) == false || CloserGrabber(f, false) || AutoFlagWayHeld()) continue;   // DV130: not while the squad is under fire
                best = f; bd = d; bestEnter = false;
            }
            if (IsRobot && !NoAutoEnter && !wp.grabDone)                                         // one robot per squad and order; vehicles only, never a gun
                foreach (var o in World.Objects)
                {
                    if (o.Kind != ZKind.Vehicle || o.Destroyed || o.KillAt >= 0 || !o.CanBeEntered() || o.AutoEnterLocked || o.Type == "apc") continue;
                    double d = Dist(CenterX, CenterY, o.CenterX, o.CenterY);
                    if (d <= ZWorld.CloseGrabPx && OnBridgeApproach(o)) continue;                // never out of a march over a bridge: the squad would stand behind the hull it has just manned
                    if (d > ZWorld.CloseGrabPx || d >= bd || GrabClaimed(o) || PathUnreachable(o) || TeammateEntering(o) || !CanSee(o) || CloserGrabber(o, true)) continue;
                    best = o; bd = d; bestEnter = true;
                }
            if (best == null) return false;
            if (bestEnter)
                for (int i = 0; i < Waypoints.Count; i++)                                        // the mark goes with the order (every leg of it): a new leader of this squad does not start again
                    if (Waypoints[i].playerGiven) { var q = Waypoints[i]; q.grabDone = true; Waypoints[i] = q; }
            Waypoints.Insert(0, new ZWaypoint { mode = bestEnter ? WpMode.Enter : WpMode.Move, refId = best.Id, x = best.CenterX, y = best.CenterY, attackTo = true });
            GrabNote(best);
            CloneMinionWayPoints();
            ZWorld.GrabsOnTheWay++;
            return true;
        }

        /// <summary>DV84: v stands on a bridge or in its approach (the keep-clear area of the deck's vehicle lane, ZLanes.cs).</summary>
        bool OnBridgeApproach(ZObject v)
        {
            var p = World.Pathing;
            if (p == null || !p.Enabled) return false;
            foreach (var L in p.Lanes)
                if (L.Bridge && L.VehicleLane && v.CenterX >= L.KX0 && v.CenterX < L.KX1 && v.CenterY >= L.KY0 && v.CenterY < L.KY1) return true;
            return false;
        }
    }

    public sealed partial class ZPathing
    {
        /// <summary>DV84: o waits its turn at this moment: its bridge turn, a lane, or a queue behind a unit that itself moves or
        /// waits in order. The stuck guard's own tests of an orderly wait (ZStuckGuard.cs Monitor, TrafficWaitOk), with their
        /// own patience. Standing behind a unit that does not move is NOT such a wait (the guard's 2 s for a shove are left
        /// out), nor is a unit nobody holds; a robot held by a gun or an empty hull never counts (ParkedHolder): those are the
        /// shut-in cases the rule is for.</summary>
        internal bool GrabWaitOk(ZObject o)
        {
            if (!Enabled) return false;
            var s = o.PS;
            if (BridgeParked(o) || s.wait == ZPathWait.Bridge) return true;                     // its bridge turn comes (ZBridges.cs)
            if (s.heldBy == null || !TrafficWaitOk(o)) return false;                             // behind nobody, or the guard's own patience is over
            return s.wait == ZPathWait.Lane || ChainHasRoot(o) || CrowdFlowing(o);               // a lane turn, a queue that moves
        }
    }

    public sealed partial class ZWorld
    {
        /// <summary>DV84 switch (see ZObject.GrabCertain.cs). The game turns it on at every start; headless default off.</summary>
        public static bool GrabCertainDeviation = false;
                                                                                                                               
                                                                                                                                
                                           
        public const int GrabProgressPx = 8, GrabReplanPx = 16;
        public const double GrabStallSeconds = 4.0;
        /// <summary>DV84: seconds a unit leaves a target alone after its own auto-capture of it failed or stalled.</summary>
        public const double GrabFailMemory = 20.0;
        /// <summary>DV84: how far a held unit (DV38: one the player has ordered) takes an empty vehicle or gun: Zod's own
        /// auto_grab_vehicle_distance (220 px) with the rule on, DV55's 80 px without it.</summary>
        public int HeldVehicleReach => GrabCertainDeviation ? S.auto_grab_vehicle_distance : CloseGrabPx;
        /// <summary>DV84 statistics (checks): auto-captures that ended without the target taken, that stalled and were dropped,
        /// and grabs started beside the way of a move order.</summary>
        public static int GrabFails, GrabStalls, GrabsOnTheWay;
    }
}
