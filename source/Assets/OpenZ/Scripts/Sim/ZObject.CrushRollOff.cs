using System;

namespace OpenZ.Sim
{
                 
                                                                                                                                                    
                                                                                                                                                 
                                                                                                                                                  
                                                    
                                                                                                                                                
                                                                                                                                                  
                                                                                                                                              
                                                                                                                                              
                                                                                         
                                                                                                                                         
                                                                                                                                                  
                                                                                                                                                    
                                                                                                                                             
                                                                                                                                                
                                                                                                                                              
                                                                                                                                     
                                                                                                                                   
                                                                                                                                                
                                                                                                                                   
                  
    public partial class ZObject
    {
        /// <summary>How far past the target's centre the drive ends: the target's radius + this (1 m): the Bizon's middle beyond the wreck's far
        /// edge, its front down on the ground on the far side.</summary>
        public const int CrushRollOffPx = 8;
        /// <summary>The longer drive's extra time over CrushMaxTicks (3.5 s: the Bizon crawls at about 9 px/s with the boost).</summary>
        public const int CrushRollOffTicks = 350;

        bool crushRolled;
                                                                                                                                               
                                                                                                                                                  
                                              
        public const int CrushClearPx = 2, CrushBrakePx = 20, CrushBrakeAccelPx = 80, CrushBlastTicks = 30;
        int crushTx, crushTy, crushDirX, crushDirY, crushClear; long crushBest, crushBestTick;
                                                                                                                                
        public int CrushClearPlan => crushRolled ? crushClear : 0;

        /// <summary>CrushDrive's limit: DV183's CrushMaxTicks, + CrushRollOffTicks for a drive DV187 lengthened.</summary>
        int CrushLimitTicks => CrushMaxTicks + (crushRolled ? CrushRollOffTicks : 0);

        /// <summary>CrushImpact, after DV183 set the drive's end on the target's spot: with DV187 it goes on past it (the far side).</summary>
        void CrushRollOffEnd(ZObject t)
        {
            crushRolled = false;
            if (!ZWorld.CrushRollOffDeviation || t == null || World == null) return;
            crushRolled = true;
            crushTx = t.CenterX; crushTy = t.CenterY; crushDirX = t.RamDirX; crushDirY = t.RamDirY; crushBest = long.MinValue; crushBestTick = World.TickIndex;
            RamDrawnBox(Type, out _, out int rear, out _);
            if (rear < 0) rear = ZPathing.Radius(this);
            crushClear = RamDrawnExtent(t, t.RamDirX, t.RamDirY, true) + rear + CrushClearPx;                                                    
            int over = crushClear + CrushBrakePx;                                                                                                  
            crushEndX = t.CenterX + (int)((long)t.RamDirX * over / 1024);
            crushEndY = t.CenterY + (int)((long)t.RamDirY * over / 1024);
            World.CrushRollOffs++;
        }

                                                                                                                                                
                                                                          
        void CrushClearKill(ZObject t, long now)
        {
            long past = ((long)(CenterX - crushTx) * crushDirX + (long)(CenterY - crushTy) * crushDirY) / 1024;
            if (past < crushClear || t.RamDoomTick <= now + CrushBlastTicks) return;
            t.RamDoomTick = now + CrushBlastTicks; World.BizonCrushOnTime++; World.CrushRearClears++;
        }

                                                                                                                                               
                                                                                          
        bool CrushStalled(long now)
        {
            if (!crushRolled) return false;
            long adv = ((long)(CenterX - crushTx) * crushDirX + (long)(CenterY - crushTy) * crushDirY) / 1024;
            if (adv > crushBest) { crushBest = adv; crushBestTick = now; }
            return now - crushBestTick > RamHeldTicks;
        }

                                                                                                                                                
                                                                        
        void CrushRollOffFinish()
        {
            if (!crushRolled || ram == null || World == null) return;
            var t = World.Get(ram.targetId); long now = World.TickIndex;
            if (t != null && t.RamDoomBy == Id && !t.Destroyed && t.KillAt < 0 && t.RamDoomTick > now + CrushBlastTicks) t.RamDoomTick = now + CrushBlastTicks;
        }

                                                                                                                                            
        double CrushBrakeCap()
        {
            if (!crushOn || !crushRolled) return -1.0;
            long left = ((long)(crushEndX - CenterX) * crushDirX + (long)(crushEndY - CenterY) * crushDirY) / 1024;
            if (left < 0) left = 0;
            return Math.Sqrt(2.0 * CrushBrakeAccelPx * left);
        }
    }

    public sealed partial class ZWorld
    {
        /// <summary>DV187 (kit bizon_crush_climb). ZGame turns it on at every start (off in 'Zod exact'); headless default off.</summary>
        public static bool CrushRollOffDeviation = false;

        /// <summary>The parity report and the older counted checks: off while this lives.</summary>
        public static IDisposable CrushRollOffOff() => new CrushRollOffHold();
        sealed class CrushRollOffHold : IDisposable
        {
            readonly bool was = CrushRollOffDeviation;
            public CrushRollOffHold() { CrushRollOffDeviation = false; }
            public void Dispose() { CrushRollOffDeviation = was; }
        }

                                                                                                                                                             
        public int CrushRollOffs, CrushRearClears;
    }
}
