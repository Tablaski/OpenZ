using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                                 
                                                                                                                                           
                                                                                                                         
                                                                                                                                              
                                                                                                                                               
                                                                                                                                          
                                                                                                                                             
                                                                                                                                      
                                                                                                                                            
                                                                                                         
                                                           
                            
                                                                                                                                            
                                                                                                                                                  
                                                                                                                                                
                                                                                                                                              
                                                                                                                                             
                                                                                                                               
                                                                            
               
                  
    public partial class UnitView
    {
        /// <summary>Off = as before (a reaction runs on through a held death and may start on a robot dead in the rules).</summary>
        public static bool DeathWinsOn = true;
                                                                                                                                                 
                                                                                                                                               
                                                                                                                                                
                                                                      
        public static int DeathWinsRefused, DeathWinsDropped, DeathWinsFrozen, DeathWinsFrozenThrown, DeathWinsFrozenHeld, DeathWinsFrozenEarly, ReactFrozenFrames, ReactsStarted;

                                                                                                                                                  
                                                                                                                               
        public struct FrozenDeath { public int id, kind, eventFrame, thrownFrame; public float eventAt, wave, thrownAt; }
        public static readonly System.Collections.Generic.List<FrozenDeath> DeathWinsLog = new System.Collections.Generic.List<FrozenDeath>();

        bool reactFrozen; float reactFreezeT, frozenEventAt; int frozenEventFrame;

        /// <summary>The rules have him dead, or his death waits for its drawn moment.</summary>
        bool DeadForReaction => Obj != null && (Obj.Destroyed || Obj.KillAt >= 0) || deathHoldUntil > Time.time;

                                                                                                                                                
                               
        bool DeathWinsRefuses()
        {
            if (DeathWinsOn && DeadForReaction) { DeathWinsRefused++; return true; }
            reactFrozen = false;
            ReactsStarted++;
            return false;
        }

        /// <summary>Sync: the step the hit reaction takes this frame (ApplyReaction's dt): dt as before; once frozen at his death event 0 (the
        /// reaction's own offset and turn kept, nothing advances: his body still); a knockdown frozen in its blast arc runs on to its landing
        /// first (never held in the air). Safety: frozen but no longer dead nor held (never seen): it runs on.</summary>
        float ReactStep(float dt)
        {
            if (!reactFrozen) return dt;
            if (!DeadForReaction && death == Death.None) { reactFrozen = false; return dt; }
            if (reactT < reactFreezeT - 1e-4f) return Mathf.Min(dt, reactFreezeT - reactT);
            ReactFrozenFrames++;
            return 0f;
        }

        /// <summary>CombatView.Death, for this robot's death event, BEFORE its hold (which stays): a reaction still waiting for its front is
        /// dropped; one being drawn is frozen where it is (a knockdown in its blast arc: at its landing).</summary>
        public void DeathWinsNow()
        {
            if (!DeathWinsOn || reactKind == 0 || death != Death.None) return;
            if (reactT < 0f) { EndReaction(); DeathWinsDropped++; return; }
            if (reactFrozen) return;
            reactFrozen = true; DeathWinsFrozen++;
            reactFreezeT = reactKind == 3 && reactT < flyEnd ? Mathf.Min(flyEnd + 0.001f, lieEnd - 0.001f) : reactT;
            frozenEventAt = Time.time; frozenEventFrame = Time.frameCount;
        }

                                                                                                                                             
                                                                     
        void DeathWinsEnd()
        {
            if (!reactFrozen) return;
            reactFrozen = false; DeathWinsFrozenThrown++;
            float held = deathHoldUntil - frozenEventAt;                                                                                                                         
            float wave = held > 0.5f + 0.015f ? held - 0.5f : 0f;
            if (wave > 0f) { DeathWinsFrozenHeld++; if (Time.frameCount == frozenEventFrame) DeathWinsFrozenEarly++; }
            if (DeathWinsLog.Count >= 64) DeathWinsLog.RemoveAt(0);
            DeathWinsLog.Add(new FrozenDeath { id = Obj != null ? Obj.Id : -1, kind = reactKind, eventFrame = frozenEventFrame, eventAt = frozenEventAt, wave = wave, thrownFrame = Time.frameCount, thrownAt = Time.time });
        }

                                                                                                                                                 
                                                                                               
        public bool ReactingAny => reactKind != 0 && reactT >= 0f;
        public bool ReactFrozenNow => reactFrozen && reactKind != 0 && reactT >= reactFreezeT - 1e-4f;
        public bool ReactAndDeathBoth => reactKind != 0 && death != Death.None;

                                                              
        public static void DeathWinsStatsReset()
        {
            DeathWinsRefused = DeathWinsDropped = DeathWinsFrozen = DeathWinsFrozenThrown = DeathWinsFrozenHeld = DeathWinsFrozenEarly = ReactFrozenFrames = ReactsStarted = 0;
            DeathWinsLog.Clear();
        }
    }
}
