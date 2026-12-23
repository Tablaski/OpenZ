using System.Collections.Generic;
using OpenZ.Sim;
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                            
                  
                            
                                                                                                                                         
                                                                                                                                       
                                                                                                                                          
                                                                                                                                            
                                                                                                                                          
                                                                                              
                                                                                                                                           
                                                                                                                                            
                                                                                                                                          
                                                                                                                                      
                                                                                                                                          
                                                                                                                                        
                                                   
                                                                                                                                         
                          
               
                                                                                                                       
                  
    public partial class OpenZDamageStates
    {
        /// <summary>On: a living shuttle's damage step runs after its drawn pose (OzShipSmokeLate). Off: the old path (a test switch).</summary>
        public static bool ShipDrawnPose = true;
                                                                                                    
        public static int ShipLateSteps, ShipLateFrames;

        readonly List<int> shipLate = new List<int>(4);
        OzShipSmokeLate shipLateRunner;

        /// <summary>TickUnits hook (a living shuttle, after its hit flash and gear check): true = its step waits for the drawn pose.</summary>
        bool ShipDefer(int id)
        {
            if (!ShipDrawnPose) return false;
            if (!shipLateRunner)
            {
                shipLateRunner = GetComponent<OzShipSmokeLate>();
                if (!shipLateRunner) shipLateRunner = gameObject.AddComponent<OzShipSmokeLate>();
            }
            if (!shipLateRunner.enabled) shipLateRunner.enabled = true;
            if (!shipLate.Contains(id)) shipLate.Add(id);
            return true;
        }

        /// <summary>OzShipSmokeLate (LateUpdate 205): the deferred shuttles, each on its drawn pose.</summary>
        public void ShipLate()
        {
            if (shipLate.Count == 0) return;
            if (!Enabled || !isActiveAndEnabled || game == null || game.World == null) { shipLate.Clear(); return; }
            float now = Time.time; var fx = OpenZFxPlayer.I; bool fxOn = fx && fx.isActiveAndEnabled;
            ShipLateFrames++;
            for (int i = 0; i < shipLate.Count; i++)
            {
                int id = shipLate[i];
                if (!game.Views.TryGetValue(id, out var v) || !v || !units.TryGetValue(id, out var u)) continue;
                var o = v.Obj;
                if (o == null || !o.IsShuttle || o.MaxHealth <= 0 || o.Destroyed || v.Dying || o.KillAt >= 0) continue;   // killed this frame: TickUnits takes it next frame
                ShipStep(id, v, o, u, now, fx, fxOn);
            }
            shipLate.Clear();
        }

        /// <summary>TickUnits' own lines for a living vehicle (the stage, the stillness, the char; then K393's tick), on the drawn ship.</summary>
        void ShipStep(int id, UnitView v, ZObject o, U u, float now, OpenZFxPlayer fx, bool fxOn)
        {
            ShipLateSteps++;
            float k = o.Health / (float)o.MaxHealth;
            var pos = v.transform.position;                                                             // the drawn root (the pads' soles), at its height
            float moved = (pos - u.lastPos).sqrMagnitude; u.lastPos = pos;
            u.still = moved < 0.0004f ? u.still + Time.deltaTime : 0f;
            int want = k <= BurnAt ? 2 : k <= SmokeAt ? 1 : 0;
            if (u.stage == 2 && k <= OutAt) want = 2;                                                   // the others' hysteresis: lit until repaired past 40 %
            if (want != u.stage) SetUnitStage(id, v, o, u, want, pos);
            if (now >= u.nextUnchar) UncharLiving(v, u, now);
            if (u.stage == 0 || !v.gameObject.activeInHierarchy || ZodBriefing.EndingHides(v)) return;
            ShipTick(id, v, o, u, now, fx, fxOn);
        }
    }
}
