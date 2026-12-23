using System;

namespace OpenZ.Sim
{
                 
                                                                                                                                                  
                                                                                                                                                 
                                                                                                                                            
                          
                            
                                                                                                                                                   
                                                         
                                                                                                                                                   
                                                                                                                                              
                                                                                                                                             
                                                                                                                                                 
                                                                                                                                               
                                                                                                                       
                                                                                                                                             
                                                                                                                                               
                              
                                                                                                                
               
                                                                                                                                
                                                                                                                                               
                                                                                                                                  
                  
    public partial class ZObject
    {
        /// <summary>DV196: the next tick this Mammoth looks at its gun's target during a ram.</summary>
        long ramFightNext;

        /// <summary>DV196: this Mammoth is in a ram (its ram running, or a vehicle it doomed not yet destroyed).</summary>
        public bool RamFightOn => ZWorld.RamFightDeviation && Type == ZBigTanks.Mammoth && Kind == ZKind.Vehicle && World != null && !Destroyed && (ram != null || RamFightVictimLive());

        bool RamFightVictimLive()
        {
            var all = World.Objects;
            for (int i = 0; i < all.Count; i++) { var o = all[i]; if (o != null && o.RamDoomBy == Id && !o.Destroyed) return true; }
            return false;
        }

        /// <summary>RamFireDrop (after DV188's drop of a barred target): the target look of a Mammoth in a ram (see the class notes).</summary>
        void RamFightStep()
        {
            if (!ZWorld.RamFightDeviation || Type != ZBigTanks.Mammoth || Kind != ZKind.Vehicle || World == null) return;
            long now = World.TickIndex;
            if (now < ramFightNext) return;
            ramFightNext = now + RamLookTicks;
            if (!RamFightOn || !CanAttack() || Owner == Team.Neutral || Drivers.Count == 0 || RamDoomed || KillAt >= 0) return;
            World.RamFightLooks++;
            var a = AttackObject;
            if (a != null && !a.Destroyed && a.KillAt < 0 && CanAttackObject(a) && WithinAttackRadius(a)) return;   // on a live target it may fire at: kept
            var pick = RamFightPick();
            if (pick == null) { if (a != null) { Disengage(); World.RamFightDrops++; } return; }              // none in range: no target, the fire held
            if (pick != a) { Engage(pick); World.RamFightPicks++; }
        }

        /// <summary>CheckPassiveEngage's own pick (engage only): an enemy unit in gun range it may fire at (DV188 leaves the rammed / doomed out);
        /// an exposed driver first, else the first one (object order).</summary>
        ZObject RamFightPick()
        {
            ZObject inRange = null;
            foreach (var o in World.NearUnits(CenterX, CenterY, NbPassiveReach(false), World.Objects))
            {
                if (!o.IsUnit || o.Destroyed || o.KillAt >= 0 || o.Owner == Team.Neutral || o.Owner == Owner || !CanAttackObject(o) || !WithinAttackRadius(o)) continue;
                if (!PrefersExposed || o.CanBeSniped()) return o;
                inRange ??= o;
            }
            return inRange;
        }
    }

    public sealed partial class ZWorld
    {
        /// <summary>DV196 (Sim/ZObject.RamFight.cs). ZGame turns it on at every start (off in 'Zod exact'); headless default off.</summary>
        public static bool RamFightDeviation = false;

        /// <summary>The parity report and the older counted checks: off while this lives.</summary>
        public static IDisposable RamFightOff() => new RamFightOffHold();
        sealed class RamFightOffHold : IDisposable
        {
            readonly bool was = RamFightDeviation;
            public RamFightOffHold() { RamFightDeviation = false; }
            public void Dispose() { RamFightDeviation = was; }
        }

        /// <summary>Statistics (the counted check, the Play check): looks during rams, next targets engaged, targets dropped with none in range.</summary>
        public int RamFightLooks, RamFightPicks, RamFightDrops;
    }
}
