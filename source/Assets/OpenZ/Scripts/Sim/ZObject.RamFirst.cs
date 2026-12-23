using System;
using System.Collections.Generic;

namespace OpenZ.Sim
{
                 
                                                                                                                                                  
                                                                                                                                                     
                                                                                                                                               
                                                                                                                                                   
                
                                                                                                                                                  
                                                                                                
                                                                                                                                                  
                                                                                                                                                    
                                                                                               
                                                                                                                                                
                                                                                                                                              
                                                                                                                                               
                                                                                                                                                 
                                                                                       
                                                                                                            
                                                                                                        
                                                                                                
                                                                                                                                                      
                                                                                                                                            
                                                                                                                                             
                                                                                              
                                                                                                                                                    
                                                                                                                                                 
                                                                                                                                                      
                                                                                                                                                   
                                                                                                                                               
                                                                                                                                                    
                                                                                                                                                    
                                                                 
                  
    public partial class ZObject
    {
        /// <summary>The fallback's cool-down (3 s), the longest chase (20 s: from the edge of the Mammoth's range to the ram's start is about 9 s at
        /// its 1 m/s, more when the target steps aside from its shells), the longest stand while it should drive (held by other units, a ram that
        /// does not start: 1 s), and the pause after which a chase of the same target counts as a new one (1 s).</summary>
        public const int RamFirstCoolTicks = 300, RamFirstMaxTicks = 2000, RamFirstHeldTicks = 100, RamFirstGapTicks = 100;

        int rfId = -1, rfIdle, rfCoolId = -1;
        long rfStart, rfLast, rfCoolUntil;

        /// <summary>DV189: the target this big tank drives in on (-1 = none).</summary>
        public int RamFirstTargetId => rfId;
        /// <summary>DV189: every DV189 field of this unit is at its start value (the switch-off check).</summary>
        public bool RamFirstFieldsAtStart => rfId == -1 && rfIdle == 0 && rfCoolId == -1 && rfStart == 0 && rfLast == 0 && rfCoolUntil == 0;

        /// <summary>This unit drives in on RAM-FIRST targets now (see WHO).</summary>
        bool RamFirstUnit() =>
            (Type == ZBigTanks.Mammoth || Type == ZBigTanks.Bizon) && RamUnit() && ram == null && !HoldPosition && !Stunned && !IsMinion && RamMayStart();

        /// <summary>t is a RAM-FIRST target of this big tank (see RAM-FIRST target).</summary>
        public bool RamFirstTarget(ZObject t)
        {
            if (!RamWeightClass(t)) return false;
            if (RamDuelBarred(t, World.TickIndex)) return false;
            var lanes = World.Pathing != null && World.Pathing.Enabled ? World.Pathing : null;
            return lanes == null || !ChargeLaneZoneAt(lanes, t.CenterX, t.CenterY);
        }

        // Keep the last few tiles of a deliberate approach straight. The boost
        // still needs its own 2.4-tile clearance, heading, cooldown and lane tests.
        const int RamCommitGap = RamStartGapPx + 3 * 16;
        // The extra pursuit distance applies only to actual ram choices. The
        // normal shooting radius, sight limits and non-ram targets are unchanged.
        static int RamAggroReach(int radius) => (int)((6L * radius + 2) / 5);
        bool MayPursueRam(ZObject t) => ZWorld.BigTankRamFirstDeviation &&
            ZBigTanks.Is(Type) && RamFirstUnit() && !RamFirstCooled(t) && RamFirstTarget(t);

        bool RamWeightClass(ZObject t) => RamTargetOk(t) &&
            (t.Kind != ZKind.Vehicle || (t.Type != "jeep" && t.Type != ZBigTanks.Light));

        // A vehicle crossing the dry approach strip beside a bridge may be
        // temporarily ineligible for impact. Meet it on our bank. Never enter
        // the strip in pursuit or crowd the space needed to leave the lane.
        bool RamMeetNearSide(ZObject t, out bool wait)
        {
            wait = false;
            var lanes = World.Pathing;
            if (lanes == null || !lanes.Enabled || ChargeLaneZoneAt(lanes, CenterX, CenterY)) return false;
            int room = ZPathing.MinSpacing(this, t) + 3;
            bool approach = false;
            foreach (var lane in lanes.Lanes)
            {
                if (t.CenterX < lane.ZX0 || t.CenterX >= lane.ZX1 ||
                    t.CenterY < lane.ZY0 || t.CenterY >= lane.ZY1) continue;
                bool vertical = lane.Vertical;
                int a = vertical ? CenterY : CenterX, b = vertical ? t.CenterY : t.CenterX;
                int low = vertical ? lane.Y0 : lane.X0, high = vertical ? lane.Y1 : lane.X1;
                if (!(a < low && b < low || a >= high && b >= high)) return false;
                int across = vertical ? CenterX : CenterY;
                int edge0 = vertical ? lane.ZX0 : lane.ZY0;
                int edge1 = vertical ? lane.ZX1 : lane.ZY1;
                int gap = Math.Max(edge0 - across, across - edge1 + 1);
                if (gap <= 0) return false;
                approach = true;
                if (gap <= room) wait = true;
            }
            return approach;
        }

        // A mutual attack remains a head-on encounter even after the
        // simultaneous-impact tie break. Only RamDuelStart may award a hit.
        bool RamCloseApproach(ZObject t, out bool wait)
        {
            wait = false;
            return RamWeightClass(t) && RamWithin(this, t, RamCommitGap) &&
                (RamDuelMutual(t) || RamMeetNearSide(t, out wait));
        }

        bool RamApproachOrder(int index, int gap)
        {
            if (Waypoints.Count <= index) return false;
            var wp = Waypoints[index];
            if (wp.mode != WpMode.Attack && wp.mode != WpMode.Agro) return false;
            var t = World.Get(wp.refId);
            return t != null && RamWithin(this, t, gap) && !RamFirstCooled(t) &&
                (RamFirstTarget(t) || RamCloseApproach(t, out _)) && WithinAttackRadius(t) && !PathUnreachable(t);
        }

        bool RamKeepApproach()
        {
            if (!ZWorld.BigTankRamFirstDeviation || !RamSwitchOn) return false;
            if (HoldPosition && RamUnit()) return true;
            return RamFirstUnit() && RamApproachOrder(0, RamCommitGap);
        }

        // When our existing line skims the mouth of a crossing on the
        // same bank, keep driving along the rim rather than swinging into
        // the traffic lane. This is a steering hint for ordinary movement.
        // RamWayClear remains the authority for starting and staying boosted.
        void RamFollowBank(ZObject t, ref int x, ref int y)
        {
            var lanes = World.Pathing;
            if (lanes == null || !lanes.Enabled || !RamWithin(this, t, RamCommitGap)) return;
            foreach (var lane in lanes.Lanes)
            {
                bool vertical = lane.Vertical;
                int a = vertical ? CenterY : CenterX, b = vertical ? y : x;
                int u = vertical ? CenterX : CenterY, v = vertical ? x : y;
                int edge0 = vertical ? lane.ZX0 : lane.ZY0;
                int edge1 = vertical ? lane.ZX1 : lane.ZY1;
                // Only an approach across the lane, never along it.
                if (Math.Abs(v - u) <= Math.Abs(b - a) ||
                    !(v < edge0 && u >= edge0 || v >= edge1 && u < edge1)) continue;
                if (u < edge0 - RamStartGapPx || u > edge1 + RamStartGapPx) continue;
                int lo = vertical ? lane.ZY0 : lane.ZX0;
                int hi = vertical ? lane.ZY1 : lane.ZX1;
                bool near = a < lo && a >= lo - 5 && b >= lo && b < (vertical ? lane.Y0 : lane.X0);
                bool far = a >= hi && a < hi + 5 && b < hi && b >= (vertical ? lane.Y1 : lane.X1);
                if (!near && !far) continue;
                if (vertical) y = a; else x = a;
                return;
            }
        }

        bool RamFirstCooled(ZObject t) => t != null && t.Id == rfCoolId && World.TickIndex < rfCoolUntil;

        long RamFirstD2(ZObject t) { long dx = t.CenterX - CenterX, dy = t.CenterY - CenterY; return dx * dx + dy * dy; }

                                                                                                                                                
                                                                                                                                            
        bool RamFirstPassive(bool engageOnly, bool closeOnly = false)
        {
            if (!ZWorld.BigTankRamFirstDeviation) return false;
            if (engageOnly || Waypoints.Count != 0 || CrocWary || World.CalmStart(Owner) || !RamFirstUnit()) return false;
            ZObject best = null; long bd = long.MaxValue;
            var all = World.Objects;
            for (int i = 0; i < all.Count; i++)
            {
                var o = all[i];
                if (closeOnly && (o == null || !RamWithin(this, o, RamCommitGap))) continue;
                if (!RamFirstTarget(o) || RamFirstCooled(o) || !CanAttackObject(o)) continue;
                if (closeOnly && (!WithinAttackRadius(o) || PathUnreachable(o) || !RamWayClear(o))) continue;
                long d2 = RamFirstD2(o);
                if (d2 >= bd) continue;
                if (!WithinAttackRadius(o) && !(WithinAgroRadius(o) && !PathUnreachable(o))) continue;
                best = o; bd = d2;
            }
            if (best == null) return false;
            Engage(best);
            Waypoints.Add(new ZWaypoint { mode = WpMode.Agro, refId = best.Id, x = best.CenterX, y = best.CenterY });
            World.RamFirstPicks++;
            return true;
        }

        /// <summary>CheckAttackTo (the attack-move pick), after its random draw: the nearest RAM-FIRST choice instead, if there is one.</summary>
        ZObject RamFirstPrefer(List<ZObject> choices, ZObject drawn)
        {
            if (!ZWorld.BigTankRamFirstDeviation || !RamFirstUnit()) return drawn;
            ZObject best = null; long bd = long.MaxValue;
            for (int i = 0; i < choices.Count; i++)
            {
                var o = choices[i];
                if (!RamFirstTarget(o) || RamFirstCooled(o)) continue;
                long d2 = RamFirstD2(o);
                if (d2 < bd) { best = o; bd = d2; }
            }
            if (best == null) return drawn;
            if (best != drawn) World.RamFirstPrefers++;
            return best;
        }

        /// <summary>ProcessAttackWP / ProcessAgroWP: a RAM-FIRST target inside its gun range: drive straight in, the gun on it. True = this tick
        /// is done (it drove, or it stood held); false = the old way this tick (out of range, not a RAM-FIRST target, the cool-down, a fallback).</summary>
        bool RamFirstStep(ZObject t, double dt, bool attackWp)
        {
            if (!ZWorld.BigTankRamFirstDeviation) return false;
            if (!RamFirstUnit() || RamFirstCooled(t)) return false;
            bool wait = false;
            if (!RamFirstTarget(t) && !RamCloseApproach(t, out wait)) return false;
            if (!WithinAttackRadius(t)) return false;
            long now = World.TickIndex;
            if (rfId != t.Id || now - rfLast > RamFirstGapTicks) { rfId = t.Id; rfStart = now; rfIdle = 0; World.RamFirstChases++; }
            rfLast = now;
            if (now - rfStart > RamFirstMaxTicks) { RamFirstGiveUp(t, attackWp); World.RamFirstEndsTime++; return false; }
            if (PathUnreachable(t)) { RamFirstGiveUp(t, attackWp); World.RamFirstEndsWay++; return false; }
            Engage(t);                                                                   // the gun keeps its normal shooting on the way
            if (wait) { StopMove(); return true; }
            int x = t.CenterX, y = t.CenterY;
            RamFollowBank(t, ref x, ref y);
            SetTarget(x, y);
            double tile = World.Map.TileWalkSpeed(CenterX, CenterY);
            if (World.Pathing != null) tile = World.Pathing.SafeTileSpeed(this, tile);
            RealMoveSpeed = MoveSpeed * tile * DamagedSpeed() * RunSpeed();
            SetVelocity();
            World.RamFirstDriveTicks++;
            int lx = LocX, ly = LocY; double xo = XOver, yo = YOver;
            if (!ProcessMove(dt, true, out _, out _)) { RamFirstGiveUp(t, attackWp); World.RamFirstEndsBlocked++; return true; }
            if (LocX != lx || LocY != ly || XOver != xo || YOver != yo) rfIdle = 0;                                // it drove (as RamStep's own test)
            else if (++rfIdle > RamFirstHeldTicks) { RamFirstGiveUp(t, attackWp); World.RamFirstEndsHeld++; }      // held by other units / the ram never starting
            return true;
        }

        /// <summary>The chase is given up: the old behaviour for the cool-down (it stops; an ATTACK order plans its approach afresh).</summary>
        void RamFirstGiveUp(ZObject t, bool attackWp)
        {
            rfCoolId = t.Id; rfCoolUntil = World.TickIndex + RamFirstCoolTicks; rfId = -1;
            StopMove();
            if (attackWp) ClearCur();
            World.RamFirstGiveUps++;
        }
    }

    public sealed partial class ZWorld
    {
        /// <summary>DV189 RAM FIRST (Sim/ZObject.RamFirst.cs). ZGame turns it on at every start (off in 'Zod exact'); headless default off.</summary>
        public static bool BigTankRamFirstDeviation = false;

        /// <summary>The parity report and the older counted checks: off while this lives.</summary>
        public static IDisposable RamFirstOff() => new RamFirstOffHold();
        sealed class RamFirstOffHold : IDisposable
        {
            readonly bool was = BigTankRamFirstDeviation;
            public RamFirstOffHold() { BigTankRamFirstDeviation = false; }
            public void Dispose() { BigTankRamFirstDeviation = was; }
        }

        /// <summary>Statistics (the counted check): idle picks, attack-move picks changed, chases started, ticks driven in, give-ups and why.</summary>
        public int RamFirstPicks, RamFirstPrefers, RamFirstChases, RamFirstDriveTicks, RamFirstGiveUps, RamFirstEndsTime, RamFirstEndsWay, RamFirstEndsHeld, RamFirstEndsBlocked;
    }
}
