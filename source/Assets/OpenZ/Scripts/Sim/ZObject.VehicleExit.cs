using System;
using System.Collections.Generic;

namespace OpenZ.Sim
{
                 
                                                                                                                                             
                                                                                                                                            
                                         
                                                                                                                                             
                                                                                                                                                
                                
                                                                                                                                                  
                            
                                                                                                                                                
                                                                                                                                              
                                                                                                                                          
                                                                                                                                             
                                                                                                                                            
                                                                                                                                             
                                                                                                                                          
                                                                                                                                          
                                                                                                                                        
                                                                                                                                        
                                                                                                                                             
                                                                                                                                         
                                                                                                                                            
                                                                                              
                                                                                                                                         
                                                                                                                                              
                                                                                                                                            
                                                                                                                                              
                                                                                                                                          
                                                                                                                                               
                                                       
                                                                                                                                                         
                                                                                                                                              
                                                                                                                                                 
                                                                                                                                      
               
                                                                                                                                            
                                                                                                                                             
                                                                                                                                  
                  
    public partial class ZObject
    {
        /// <summary>DV171: a light, medium or heavy tank or the mech: the vehicles a driver enters through a roof hatch with a lid.</summary>
        public bool IsHatchVehicle => Kind == ZKind.Vehicle && HasLid && !IsShuttle && (Type == "light" || Type == ZMTank.Type || Type == "heavy" || Type == ZMTank.Mech || ZBigTanks.Is(Type));   // 1.5 DV180 / DV181: the big tanks' turret hatch

        /// <summary>DV171: sim tick until which nobody climbs into this vehicle by himself (-1 = none).</summary>
        public long DriverOutLockUntilTick = -1;
        /// <summary>DV171: 30 s at Zod's 100 Hz server tick.</summary>
        public const long DriverOutLockTicks = 3000;
        /// <summary>DV171: the vehicle's driver climbed out less than 30 s ago and nobody got in since: no automatic entry.</summary>
        public bool DriverOutLocked => ZWorld.VehicleExitDeviation && DriverOutLockUntilTick >= 0 && World != null && World.TickIndex < DriverOutLockUntilTick;
        /// <summary>DV171: seconds of sim time the lock still holds (0 = none). View and checks.</summary>
        public double DriverOutLockLeftSec => DriverOutLocked ? (DriverOutLockUntilTick - World.TickIndex) * ZConst.TICK : 0.0;

        /// <summary>DV171: the player may let this vehicle's driver out now (why = the reason when not).</summary>
        public bool CanExitDriver(out string why) => CanExitDriver(out why, out _, out _);

                                                                                                                                                   
                                                                      
        public bool CanExitDriver(out string why, out int sx, out int sy)
        {
            sx = sy = -1; why = null;
            if (!ZWorld.VehicleExitDeviation) { why = "off in 'Zod exact'"; return false; }
            if (!IsDriverExitVehicle) { why = "no driver exit"; return false; }                       // 1.6 kit player16_reports cure 4: + the crane (ZWorld.CraneExitDeviation, Sim/ZWorld.PlayerReports16.cs); off = IsHatchVehicle
            if (World == null || Destroyed || KillAt >= 0) { why = "destroyed"; return false; }
            if (RamDoomed) { why = "destroyed"; return false; }                                           // 1.5 DV182: rammed by a Mammoth: no way out (Sim/ZObject.MammothRam.cs)
            if (Owner == Team.Neutral || Drivers.Count == 0) { why = "nobody inside"; return false; }
            if (!World.IsHumanTeam(Owner)) { why = "a computer team's vehicle"; return false; }
            if (CraneExitBusy) { why = ZWorld.DriverWhyCraneWork; return false; }                                // cure 4: a crane at work or in a ruin keeps its driver (DV141's rule; ZObject.CraneExitBusy)
            if (!CanOverwriteWP() || PathInBuildingStage) { why = ZWorld.DriverWhyFactory; return false; }
            if (World.DriverStillClimbing(this)) { why = ZWorld.DriverWhyClimbing; return false; }               // fix round 4: the last driver let out of it is still held on its hull
            return World.DriverExitSpot(this, out sx, out sy, out why);
        }

                                                                                                                                                    
                                                                                                                                                 
                                                                                                                                               
                                                                                             
                                                                                                                                                   
                                                                                                                                               
                                                                                                                                                  
                                                                                                                                                                  
                                             
                                                                                                                                                
                                                                                                                                                         
                                                                                                                              
        public static int DriverOutHoldTicks(string type) => type == ZHovercraft.Type ? 94 : type == "light" ? 145 : type == ZMTank.Type ? 142 : type == "heavy" ? 136 : type == ZMTank.Mech ? 146 : type == ZBigTanks.Mammoth ? ZBigTanks.MammothExitHoldTicks : type == ZBigTanks.Bizon ? ZBigTanks.BizonExitHoldTicks : type == "crane" && ZWorld.CraneExitDeviation ? ZWorld.CraneExitHoldTicks : 0;   // 1.5 DV180 / DV181; 1.6 cure 4: the crane's cab-door exit (Sim/ZWorld.PlayerReports16.cs)

        /// <summary>DV171 (fix round 2): the vehicle this robot climbed out of and the DV132 out moment it got then (-1: none). The hold ends early
        /// only for that hold (an APC's or the shuttle's later hold has another out moment).</summary>
        public int DriverOutFromId = -1; public double DriverOutAt = -1;

        /// <summary>DV171: held now by THIS rule's hold (his out moment is the one ExitDriver gave him; an APC's or the shuttle's later hold has
        /// another). A pure read.</summary>
        public bool DriverOutHeld => DriverOutFromId >= 0 && ExitOutAt >= 0 && Math.Abs(ExitOutAt - DriverOutAt) <= 1e-9;

                                                                                                                                                          
                                                                                                                                               
                                                                                                                                                  
                                                                                                              
        public bool DriverOutTarget => ZWorld.VehicleExitDeviation && (DriverOutHeld || DriverThrownHeld);                                                                                                                                  

                                                                                                                                                  
                                                                                                                                                
                                                                                                                                                      
                                                                                                                                            
                                                                                                                                                
                                                                                                                          
        public bool DriverOutOnHull => DriverOutHeld && World != null && ExitWalking(World.Time);

        /// <summary>DV171 (fix round 2), ExitWalkHold (Sim/ZObject.ExitWalk.cs) every tick this robot is held: true = he is held for climbing out
        /// of a hull that is now destroyed (or dying): the hold ends in this tick (his figure jumps down, the view's HatchBail). A read of the
        /// object list by id: deterministic.</summary>
        internal bool DriverOutHullGone()
        {
            if (DriverOutFromId < 0) return false;
            if (Math.Abs(ExitOutAt - DriverOutAt) > 1e-9) { DriverOutFromId = -1; return false; }               // another hold since (an APC, the shuttle): not this rule's
            var v = World != null ? World.GetAny(DriverOutFromId) : null;
            if (v != null && !v.Destroyed && v.KillAt < 0) return false;
            DriverOutFromId = -1; ZWorld.DriverHoldsCut++;
            return true;
        }

        /// <summary>DV171: the hatch shuts behind him (no pending lid close, no lid roll later) and a DV75 rest ends, as RestStep ends it for an
        /// empty hull; the next driver starts buttoned up.</summary>
        internal void DriverOutReset() { LidOpen = false; doCloseLid = false; RestEnd(-1); }

                                                                                                                                                  
                                                                                                                                                    
                                                                                                                                              
                                                                                                                                      
        internal bool DriverOutEnterToWalk(ZObject v)
        {
            bool any = false;
            for (int i = 0; i < Waypoints.Count; i++)
            {
                var wp = Waypoints[i];
                if (wp.mode != WpMode.Enter || wp.refId != v.Id) continue;
                FallbackGoal(v, wp, out int gx, out int gy);
                Waypoints[i] = new ZWaypoint { mode = WpMode.Move, refId = -1, x = gx, y = gy, attackTo = false, playerGiven = wp.playerGiven };
                if (i == 0) { PS.ClearPending(); foreach (var m in Minions) m?.PS.ClearPending(); }        // a fresh order starts clean (as EnterFallback)
                any = true;
            }
            if (any && Minions.Count > 0) CloneMinionWayPoints();
            return any;
        }
    }

    public sealed partial class ZWorld
    {
        /// <summary>DV171 EXIT DRIVER for tanks and the mech (Sim/ZObject.VehicleExit.cs). View/ZGame.cs: on at every start, off in 'Zod
        /// exact'; headless default off (every Zod row, every older counted check and the bot tools as before).</summary>
        public static bool VehicleExitDeviation = false;
        /// <summary>DV171 statistics (checks): drivers let out; EXIT orders on a hatch vehicle refused.</summary>
        public int DriverExits, DriverExitsRefused;
        /// <summary>DV171 + DV132 statistics (checks, all worlds): drivers given a getting-out hold; holds ended early because the hull was destroyed.</summary>
        public static int DriverHoldsSet, DriverHoldsCut;
                                                                                                                                             
                                                                                                                                            
                                                                                                                                               
                                                                                                                                               
                                                                                                                                                
                                                                                                                                                
                                                                                                                                           
                                                                                                                                          
                                                                                                                                             
                                                                                          
        public const int DriverExitRingMin = 26, DriverExitRingStep = 16, DriverExitSearchPx = 96;
        /// <summary>DV171: the spot order of each ring: S, SE, SW, E, W, NE, NW, N (+y is toward the RTS camera: the side the player sees).</summary>
        public static readonly int[] DriverExitDx = { 0, 1, -1, 1, -1, 1, -1, 0 }, DriverExitDy = { 1, 1, 1, 0, 0, -1, -1, -1 };
        public static int DriverExitRing1(string type) => Math.Max(DriverExitRingMin, ZPathing.VehicleRadiusOf(type) + 10);
        /// <summary>DV171: a robot's spacing radius by type (ZPathing.Radius for a robot of that type).</summary>
        public static int DriverRadiusOf(string type) => type == ZEvilZod.Type ? ZEvilZod.BodyRadius : type == "tough" || type == ZElectro.Type ? ZPathing.ToughRadius : ZPathing.RobotRadius;
        /// <summary>DV171: CanExitDriver's reasons that the HUD's tooltip names.</summary>
        public const string DriverWhyRoom = "no free ground beside the hatch", DriverWhyBridge = "on a bridge", DriverWhyFactory = "leaving the factory or in the repair bay",
                            DriverWhyClimbing = "the last driver is still getting out";

                                                                                                                                                 
                                                                                                                                                
                                                                                                                                          
        public bool DriverStillClimbing(ZObject v)
        {
            if (v == null) return false;
            foreach (var o in Objects)
                if (o.Kind == ZKind.Robot && o.DriverOutFromId == v.Id && !o.Destroyed && o.KillAt < 0 && o.DriverOutHeld && o.ExitWalking(Time)) return true;
            return false;
        }

        readonly List<ZObject> dxNear = new List<ZObject>(), dxBlocks = new List<ZObject>(), dxFlags = new List<ZObject>();
        readonly byte[] dxRoom = new byte[8];                                                                                                                          

                                                                                                                                              
        public bool DriverExitSpot(ZObject v, out int cx, out int cy) => DriverExitSpot(v, out cx, out cy, out _);

                                                                                                                                            
                                                                                                                                               
                                                                                                                                               
                                                                                                                                          
                                                                                                                                          
                                                                                                                                             
                                                                                                                                            
                                             
        public bool DriverExitSpot(ZObject v, out int cx, out int cy, out string why)
        {
            cx = cy = -1; why = DriverWhyRoom;
            if (v == null || Path == null || Path.WidthPix <= 0) return false;
            int hx = v.CenterX, hy = v.CenterY, rr = DriverRadiusOf(v.DriverType);
            int fx = hx, fy = hy;                                                                   // the hull's robot region: its centre tile, else the first robot tile of its 2 x 2 box
            if (!Path.TilePassable(hx >> 4, hy >> 4, true))
                for (int k = 0; k < 4; k++)
                {
                    int tx = (v.LocX >> 4) + (k & 1), ty = (v.LocY >> 4) + (k >> 1);
                    if (Path.TilePassable(tx, ty, true)) { fx = tx * 16 + 8; fy = ty * 16 + 8; break; }
                }
            dxNear.Clear(); dxBlocks.Clear(); dxFlags.Clear();
            int reach = DriverExitSearchPx + 8;
            foreach (var o in Objects)                                                              // collected once, in object order
            {
                if (o == v || o.Destroyed || o.KillAt >= 0) continue;
                bool flag = o.Kind == ZKind.MapItem && o.Type == "flag";
                if (o.Kind == ZKind.Building || flag)
                {
                    if (o.IsBridge)
                    {   // the hull on the deck (or part of it): refused; a bridge beside the hull: its wall tiles count in the room test below
                        if (o.LocX < v.LocX + v.WidthPix && v.LocX < o.LocX + o.WidthPix && o.LocY < v.LocY + v.HeightPix && v.LocY < o.LocY + o.HeightPix) { why = DriverWhyBridge; return false; }
                        continue;
                    }
                    if (o.LocX < hx + reach && o.LocX + o.WidthPix > hx - reach && o.LocY < hy + reach && o.LocY + o.HeightPix > hy - reach) (flag ? dxFlags : dxBlocks).Add(o);   // fix round 3: a flag is walkable, it stops only a spot on it
                    continue;
                }
                if (!o.IsUnit || o.ShuttleAirborne || o.IsFortDefender) continue;
                if (Math.Abs(o.CenterX - hx) <= reach && Math.Abs(o.CenterY - hy) <= reach) dxNear.Add(o);
            }
            int r1 = DriverExitRing1(v.Type);
            Array.Clear(dxRoom, 0, dxRoom.Length);
            for (int ring = 0; ring < 2; ring++)
            {
                int r = r1 + ring * DriverExitRingStep;
                for (int k = 0; k < DriverExitDx.Length; k++)
                {
                    if (dxRoom[k] == 0) dxRoom[k] = DriverRoomFree(hx, hy, r1, DriverExitDx[k], DriverExitDy[k]) ? (byte)1 : (byte)2;
                    if (dxRoom[k] == 2) continue;                                                    // fix round 3: a wall, cliff or building on this side of the hull (his climb down needs that room)
                    int sx = hx + DriverExitDx[k] * r, sy = hy + DriverExitDy[k] * r;
                    if (ring > 0 && !DriverGroundFree(hx + DriverExitDx[k] * r1 - 8, hy + DriverExitDy[k] * r1 - 8, 16, 16)) continue;   // a second-ring spot: nothing but units between it and the hull
                    if (DriverSpotFree(sx, sy, rr, fx, fy)) { cx = sx; cy = sy; why = null; return true; }
                }
            }
            return false;
        }

                                                                                                                                                  
                                                                                                                                             
                                                                                                                               
                                                                                     
        bool DriverRoomFree(int hx, int hy, int r1, int dx, int dy)
        {
            int x0 = dx > 0 ? hx : hx - r1, x1 = dx < 0 ? hx : hx + r1, y0 = dy > 0 ? hy : hy - r1, y1 = dy < 0 ? hy : hy + r1;
            return DriverGroundFree(x0, y0, x1 - x0, y1 - y0);
        }

                                                                                                                                                  
                                                                                                                                             
                                             
        bool DriverGroundFree(int x, int y, int w, int h)
        {
            if (Path.WithinImpassable(x, y, w, h, out _, out _, true)) return false;
            foreach (var b in dxBlocks)
                if (x < b.LocX + b.WidthPix && x + w > b.LocX && y < b.LocY + b.HeightPix && y + h > b.LocY) return false;
            return true;
        }

        bool DriverSpotFree(int sx, int sy, int rr, int fx, int fy)
        {
            int x0 = sx - 8, y0 = sy - 8;
            if (x0 < 8 || y0 < 8 || sx + 8 > Path.WidthPix - 8 || sy + 8 > Path.HeightPix - 8) return false;
            if (Path.WithinImpassable(x0, y0, 16, 16, out _, out _, true)) return false;
            if (!Path.ShouldBeAbleToMoveTo(fx, fy, sx, sy, true)) return false;
            if (Map != null && (LavaAtPx(x0, y0) || LavaAtPx(x0 + 15, y0) || LavaAtPx(x0, y0 + 15) || LavaAtPx(x0 + 15, y0 + 15))) return false;
            foreach (var b in dxBlocks)
                if (x0 < b.LocX + b.WidthPix && x0 + 16 > b.LocX && y0 < b.LocY + b.HeightPix && y0 + 16 > b.LocY) return false;
            foreach (var b in dxFlags)                                                              // fix round 3: never on a flag (a driver captures none just by climbing out)
                if (x0 < b.LocX + b.WidthPix && x0 + 16 > b.LocX && y0 < b.LocY + b.HeightPix && y0 + 16 > b.LocY) return false;
            foreach (var o in dxNear)
            {
                long min = rr + ZPathing.Radius(o), dx = o.CenterX - sx, dy = o.CenterY - sy;
                if (dx * dx + dy * dy < min * min) return false;
            }
            return true;
        }

        /// <summary>DV171, EJECT_VEHICLE on a hatch vehicle (ZWorld.Eject): the gun's eject (zserver_events.cpp:631-731 as ZWorld.Eject does it)
        /// with the driver on the free spot beside the hull, then the 30 s lock and (fix round 2) DV132's getting-out hold while ZWorld.ExitWalkHoldOn. Refused (false, nothing changed): the switch off, not the
        /// team's own vehicle, a computer team, no free spot, on its factory / repair-bay exit move.</summary>
        internal bool ExitDriver(Team team, ZObject v)
        {
            if (v == null || team == Team.Neutral || v.Owner != team || !IsHumanTeam(team) || !v.CanExitDriver(out _, out int sx, out int sy)) { DriverExitsRefused++; return false; }
            var hp = new List<int>(v.Drivers);
            var leader = CreateRobotGroup(v.DriverType, sx - 8, sy - 8, team, hp.Count);
            var squad = new List<ZObject> { leader }; squad.AddRange(leader.Minions);
            foreach (var m in squad) m.SetCords(sx - (m.WidthPix >> 1), sy - (m.HeightPix >> 1));
            CrewOut(v, squad);                                                      // veterancy_v1 DV12: the rank goes with him
            HeroCrewOut(v, squad, hp, false);                                       // DV108: a hero comes out as himself (Sim/ZHeroSquad.cs)
            for (int i = 0; i < squad.Count; i++)
            {
                squad[i].Health = Math.Min(squad[i].MaxHealth, hp[i]);
                Emit(ZEventType.Created, squad[i], v);                              // the view: out through the hatch (View/BoardingView.VehicleExit.cs)
            }
            v.Drivers.Clear(); v.ResetDamageInfo(); v.Waypoints.Clear(); v.StopMove();
            v.DriverOutReset();                                                     // the lid shut first: Disengage then draws no lid roll
            v.Disengage(); v.ClearOrderModes();
            Emit(ZEventType.Ejected, v, leader);
            ResetObjectTeam(v, Team.Neutral);
            v.UnmannedStop(false);                                                  // DV79 (when on): nothing left of its order, path or target
            DropAttacksOnEmptied(v, true);                                                                                                                                                                                          
                                                                                                                                                         
                                                                                                                                                 
                                                                                                                                                  
                                                                                                                                              
                                                                                          
                                                                                                                                             
                                                                                                                                           
                                                                                                                                              
                                                                                                                                           
                                                                                                                                          
            v.DriverOutLockUntilTick = TickIndex + ZObject.DriverOutLockTicks;      // nobody climbs in by himself for 30 s
            DriverOutCrewsWalk(v);                                                  // fix round 5: an L17 start crew already on its way to v walks to the spot next to it instead (DV59's walk)
            if (ExitWalkHoldOn)
            {   // fix round 2, DV132's hold: his figure is still on the hull or in the air (no step, no shot; fix round 4: a target all the same, DriverOutTarget) until it lands (vehicle_exit_jump)
                double outAt = Time + ZObject.DriverOutHoldTicks(v.Type) * ZConst.TICK;
                foreach (var m in squad) { m.ExitOutAt = outAt; m.DriverOutFromId = v.Id; m.DriverOutAt = outAt; ExitWalksSet++; }
                DriverHoldsSet++;
            }
            DriverExits++;
            return true;
        }

                                                                                                                                           
                                                                                                                                                      
                                                                                                                                             
                                                                                                                                             
                                      
        public static bool DriverOutCrewWalkOn = true;
        /// <summary>DV171 fix round 5 statistics (checks): start crews whose ENTER an EXIT turned into a walk.</summary>
        public int DriverOutCrewWalks;
        readonly HashSet<int> l17CrewIds = new HashSet<int>();

                                                                                                                                                       
                                                                                                                                                
                                                                                                                                                 
                                                                                                                                                
                                                                                                                                                   
                                                                                    
        void L17CrewSent(ZObject crew)
        {
            if (crew == null) return;
            l17CrewIds.Add(crew.Id);
            foreach (var m in crew.Minions) if (m != null) l17CrewIds.Add(m.Id);
        }

        /// <summary>DV171 final fix, SEND_WAYPOINTS (ZWorld.SendWaypoints, one line, once the order is taken): any new order replaces the list, so the
        /// start crew's ENTER is gone: the leader and his squad leave the record. Every order the player gives goes this way (right-click, queued
        /// orders, STOP, HOLD POSITION, PATROL), and so does an automatic one that replaces the list; L17CrewsTick's own order comes before its
        /// L17CrewSent. Nothing else is touched.</summary>
        void L17CrewForget(ZObject o)
        {
            if (l17CrewIds.Count == 0 || o == null) return;
            l17CrewIds.Remove(o.Id);
            foreach (var m in o.Minions) if (m != null) l17CrewIds.Remove(m.Id);
        }

        /// <summary>DV171 final fix, DeleteObject (ZWorld.cs, one line): a robot that got into a vehicle (RobotEnterObject: its object goes) or died
        /// leaves the record.</summary>
        void L17CrewGone(ZObject o) { if (l17CrewIds.Count > 0 && o != null) l17CrewIds.Remove(o.Id); }

        /// <summary>DV171 final fix, checks (counted L6): the robot is in the start crews' record now; how many are.</summary>
        public bool L17CrewNoted(int id) => l17CrewIds.Contains(id);
        public int L17CrewsNoted => l17CrewIds.Count;

                                                                                                                                                       
                                                                                                                                           
                                                                                                                                                   
                                                                                                                                                
                                                                                                                                             
                                                      
        void DriverOutCrewsWalk(ZObject v)
        {
            if (!DriverOutCrewWalkOn || l17CrewIds.Count == 0 || v == null) return;
            foreach (var o in Objects)
                if (o.Kind == ZKind.Robot && !o.IsMinion && !o.Destroyed && o.KillAt < 0 && l17CrewIds.Contains(o.Id) && o.DriverOutEnterToWalk(v)) { DriverOutCrewWalks++; L17CrewForget(o); }
        }
    }
}
