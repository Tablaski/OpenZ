using System.Collections.Generic;
using OpenZ.Sim;
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                              
                                                                                                                                    
                                                                                                                                     
                                                                                                                                       
                                                                                                                                                                                          
                                                                                                            
                                                                      
                  
    public partial class BS01Stance
    {
        readonly SniperStanceGate steady = new SniperStanceGate();
        bool steadyHeldNudge;

        /// <summary>Per sniper (unit id): lie-downs, get-ups for a walk, get-ups after the last target (Play check).</summary>
        public static readonly Dictionary<int, Vector3Int> SteadyCounts = new Dictionary<int, Vector3Int>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void SteadyStatics() { SteadyCounts.Clear(); SniperStanceGate.ResetCounters(); SniperStanceGate.On = true; }                                                                         

                                                                                                                   
        float SteadyLinger => SniperStanceGate.Linger(linger);

        bool SteadySniper(bool engaged, bool walking, bool throwing, ref string viewState, float animMul, float dt)
        {
            var p = transform.position;
            steady.Step(dt, engaged, walking, obj != null && obj.IsMoving, SniperStanceGate.OrderWalk(obj), p.x, p.z);
            steady.Look(obj);                                                               // K248d: down only where the fight needs no more walking
            bool gated = st == St.Up ? walking || !steady.MayGoDown : steady.MustGetUp(walking);
            bool held = st != St.Up && st != St.GetUp && walking && !gated;
            if (held && !steadyHeldNudge) SniperStanceGate.NudgesHeld++;
            steadyHeldNudge = held;
            var before = st;
            bool own = DriveSniper(engaged, gated, throwing, ref viewState, animMul);
            if (obj != null && before != st)
            {
                SteadyCounts.TryGetValue(obj.Id, out var c);
                if (before == St.Up && st == St.Down) { steady.WentDown(); SniperStanceGate.LieDowns++; c.x++; }
                else if (st == St.GetUp)
                {
                    if (throwing) SniperStanceGate.GetUpsThrow++;
                    else if (gated) { steady.GotUpForWalk(); SniperStanceGate.GetUpsWalk++; c.y++; if (SteadyEnemyInRange()) SniperStanceGate.GetUpsWalkInRange++; }
                    else { SniperStanceGate.GetUpsLinger++; c.z++; }
                }
                SteadyCounts[obj.Id] = c;
            }
            return own;
        }

        /// <summary>An enemy unit inside this sniper's range right now (for the counter of get-ups in the middle of a fight).</summary>
        bool SteadyEnemyInRange()
        {
            var w = ZGame.I ? ZGame.I.World : null;
            if (w == null || obj == null) return false;
            foreach (var o in w.Objects)
                if (o.IsUnit && !o.Destroyed && o.KillAt < 0 && o.Owner != Team.Neutral && o.Owner != obj.Owner && obj.CanAttackObject(o) && obj.WithinAttackRadius(o)) return true;
            return false;
        }
    }
}
