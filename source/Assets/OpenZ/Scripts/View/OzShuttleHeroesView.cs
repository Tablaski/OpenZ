using OpenZ.Sim;
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                          
                                                                                                                                                    
                                                                                                                                           
                                                                                           
                  
    public static class OzShuttleHeroesView
    {
        /// <summary>The sound table row of the power-down (the vehicles' engine shut-down).</summary>
        public static string PowerDownEvent = "veh_engine_shutdown";
        public const float PowerDownPitch = 0.9f;
                                                                                                           
        public static int PowerDowns, PowerDownsMissing;

                                                                                                                                          
                                                                                                                                           
                                              
        public static string PilotWord(ZObject u) => u != null && u.ShuttleHeroPilot ? "PILOT " + OzHeroSquadView.CrewNameOr(u, false, "HERO") + " CAN EXIT" : "PILOT STAYS IN";

        /// <summary>OzShuttleEmptyLook: the lit ship has just gone dark (its crew left): the engine dies.</summary>
        public static void PowerDown(ZObject o, Vector3 at)
        {
            if (o == null || o.Destroyed) return;
            if (!AudioDirector.Has(PowerDownEvent)) { PowerDownsMissing++; OzSoundLog.Add("SHIP", PowerDownEvent, null, "DROP no event", 0f, at); return; }
            AudioDirector.Fire(PowerDownEvent, at, o.Id, 1f, PowerDownPitch);
            PowerDowns++;
        }
    }
}
