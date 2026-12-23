using System;

namespace OpenZ.Sim
{
                 
                                                                                                                                               
                                                                                                       
                                                                                                                                                     
                                                                                                                                                     
                                                                                                                                                   
                                                                                                                                             
                                                                                                
                                                                                                                                            
                                                                                                                                                   
                                                                                                                               
                                                                                                                                                
                                                                                                                                                
                                                                                                                                                  
                                                                                                                                               
                                                                                                                                        
                                                                                                                                                 
                                                                                                                                          
                                             
                                                                                                                      
                                                                                                                                                   
                                                                                                                        
                  
    public partial class ZObject
    {
                                                                                                                                              
                                                                                                           
        public const int CrushFallbackTicks = 400;
        /// <summary>The longest drive over the target after the contact (6.5 s: the contact to its centre is about 50 px at x 1.35 its speed),
        /// then its order goes on.</summary>
        public const int CrushMaxTicks = 650;

        bool crushOn; int crushEndX, crushEndY; long crushStartTick;

        /// <summary>DV183: this vehicle was crushed by a Bizon (its view squashes it flat and breaks it under the tracks).</summary>
        public bool RamCrushed;
        /// <summary>DV183: this Bizon is driving over the target it crushed.</summary>
        public bool Crushing => ram != null && crushOn;

        /// <summary>A Bizon (the crush machine) rather than a Mammoth (the ram).</summary>
        public bool IsCrusher => Kind == ZKind.Vehicle && Type == ZBigTanks.Bizon;

        /// <summary>The ram / crush rules are on for this tank's type (DV182 + DV180 for the Mammoth, DV183 + DV181 for the Bizon).</summary>
        bool RamSwitchOn => Type == ZBigTanks.Mammoth ? ZWorld.MammothRamDeviation && ZWorld.MammothDeviation
                          : Type == ZBigTanks.Bizon && ZWorld.BizonCrushDeviation && ZWorld.BizonDeviation;

                                                                                                                                                      
        bool RamKindOk(ZObject t) => t.Kind == ZKind.Vehicle || (IsCrusher && CrushGunOk(t));

                                                                                                                                                        
        static bool CrushGunOk(ZObject t) => t.Kind == ZKind.Cannon && !t.IsTowerGun && !t.IsFortDefender && t.StandLevel == ZWorld.HighLevelGround;

        /// <summary>The centre distance at which the target is crushed: the Bizon's radius + a third of the target's (its front two thirds across).</summary>
        int CrushKillGap(ZObject t) => ZPathing.Radius(this) + ZPathing.Radius(t) / 3;

        /// <summary>RamWayClear: how far the centre's run must be drivable: to the contact point (both tanks; the Bizon's roll-over beyond it is
        /// stopped by any other unit's room, never driven through).</summary>
        long RamReach(long len, ZObject t)
        {
            long r = len - (ZPathing.Radius(this) + ZPathing.Radius(t));
            return r < 0 ? 0 : r;
        }

        /// <summary>RamStep, on front contact (instead of the Mammoth's RamImpact): the target crushed and held, the drive over it begins.</summary>
        void CrushImpact(ZObject t, long now)
        {
            long dx = t.CenterX - CenterX, dy = t.CenterY - CenterY, len = RamIsqrt(dx * dx + dy * dy);
            if (len <= 0) len = 1;
            int ra = ZPathing.Radius(this);
            t.RamDoomBy = Id; t.RamDoomTick = now + CrushFallbackTicks; t.RamHitTick = now; t.RamCrushed = true;
            t.RamDirX = (int)(dx * 1024 / len); t.RamDirY = (int)(dy * 1024 / len);
            t.RamHitX = CenterX + (int)(dx * ra / len); t.RamHitY = CenterY + (int)(dy * ra / len);
            t.RamDoomStop();
            crushOn = true; crushStartTick = now; crushEndX = t.CenterX; crushEndY = t.CenterY; ram.noMoveTicks = 0;
            CrushRollOffEnd(t);                                                          // 1.5 DV187 (kit bizon_crush_climb): the drive goes on past the wreck to the far side (Sim/ZObject.CrushRollOff.cs)
            World.BizonCrushHits++;
            World.Emit(ZEventType.BizonCrush, this, t, t.RamHitX, t.RamHitY, 1f, CrushFallbackTicks, true);   // the contact (the view: the crumple, the climb, the squash, the line)
        }

        /// <summary>RamStep while crushing: straight on over the target to its spot, the boost on; the kill when the front is two thirds across.
        /// True = it drove (or stood held) this tick (the orders wait).</summary>
        bool CrushDrive(ZObject t, double dt, long now)
        {
            if (now - crushStartTick > CrushLimitTicks) { CrushFinish("time"); return false; }   // 1.5 DV187 (kit bizon_crush_climb): + CrushRollOffTicks for the longer drive (Sim/ZObject.CrushRollOff.cs)
            if (t != null && t.RamDoomBy == Id && !t.Destroyed && t.KillAt < 0 && t.RamDoomTick > now + 1)
            {
                if (crushRolled) CrushClearKill(t, now);                                                                                                                                           
                else
                {
                    long kx = t.CenterX - CenterX, ky = t.CenterY - CenterY, kg = CrushKillGap(t);
                    if (kx * kx + ky * ky <= kg * kg) { t.RamDoomTick = now + 1; World.BizonCrushOnTime++; }   // squashed under the front: destroyed next tick
                }
            }
            if (CenterX == crushEndX && CenterY == crushEndY) { CrushFinish("over"); return false; }
            int lx = LocX, ly = LocY; double xo = XOver, yo = YOver;
            if (RamChainBlocks()) { CrushFinish("held"); return false; }               // 1.5 DV195 (kit ram_chain_n24_n25): the next target at its room on the way: on to it in this tick (Sim/ZObject.RamChain.cs)
            SetTarget(crushEndX, crushEndY);
            double tile = World.Map.TileWalkSpeed(CenterX, CenterY);
            if (World.Pathing != null) tile = World.Pathing.SafeTileSpeed(this, tile);
            RealMoveSpeed = MoveSpeed * tile * DamagedSpeed() * RunSpeed();
            SetVelocity();
            World.BizonCrushDriveTicks++;
            if (!ProcessMove(dt, true, out _, out _) && !(CenterX == crushEndX && CenterY == crushEndY)) { CrushFinish("blocked"); return true; }
            bool moved = LocX != lx || LocY != ly || XOver != xo || YOver != yo;
            if (!moved) { if (++ram.noMoveTicks >= RamHeldTicks || RamChainReady() /* 1.5 DV195: the next target holds it: on to it now */) CrushFinish("held"); return true; }
            ram.noMoveTicks = 0;
            if (CenterX == crushEndX && CenterY == crushEndY) CrushFinish("over");
            else if (CrushStalled(now)) CrushFinish("held");                                                                                                                
            return true;
        }

        /// <summary>The drive over the target is over: the ram's end with a hit (its waypoint goes, the order goes on, the cool-down).</summary>
        void CrushFinish(string why)
        {
            CrushRollOffFinish();                                                                                                                                                                                      
            crushOn = false;
            World.NoteCrushEnd(why);
            RamEnd("hit", true);
        }
    }

    public sealed partial class ZWorld
    {
        /// <summary>DV183 the BIZON CRUSH (Sim/ZObject.BizonCrush.cs). ZGame turns it on at every start (off in 'Zod exact'); headless default off.</summary>
        public static bool BizonCrushDeviation = false;

        /// <summary>The parity report and the older counted checks: off while this lives.</summary>
        public static IDisposable BizonCrushOff() => new BizonCrushOffHold();
        sealed class BizonCrushOffHold : IDisposable
        {
            readonly bool was = BizonCrushDeviation;
            public BizonCrushOffHold() { BizonCrushDeviation = false; }
            public void Dispose() { BizonCrushDeviation = was; }
        }

        /// <summary>Statistics (the counted check): crush starts, contacts, kills, kills at the front's pass (not the fallback), ticks driven over
        /// a target, and the drive's ends by reason.</summary>
        public int BizonCrushStarts, BizonCrushHits, BizonCrushKills, BizonCrushOnTime, BizonCrushDriveTicks, BizonCrushEndsOver, BizonCrushEndsBlocked,
                   BizonCrushEndsHeld, BizonCrushEndsTime;

        internal void NoteCrushEnd(string why)
        {
            switch (why)
            {
                case "over": BizonCrushEndsOver++; break;
                case "blocked": BizonCrushEndsBlocked++; break;
                case "held": BizonCrushEndsHeld++; break;
                case "time": BizonCrushEndsTime++; break;
            }
        }
    }
}
