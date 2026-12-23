// OpenZ (GPL-3.0) - version 1.4, FOG OF WAR: the radar circle (a standing radar of ours opens a big circle, animated). View only.
using System.Collections.Generic;
using System.Diagnostics;
using OpenZ.Sim;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace OpenZ
{
                 
                                                                                                                                            
                                                                                                                                              
                                                                                                                                       
                                                                                                                                              
                                                                                                                                           
                                                                                                  
                            
                                                                                                                                             
                                                                                                                                            
                                                                                                                                         
                                                                                                                                              
                                                                                                                                           
                                                                                                                              
                                                                                                                                        
                                                                                                                                             
                                                                         
                                                                                                                                            
                                                        
               
                  
    public sealed partial class OzFogOfWar
    {
        /// <summary>The minimap cover's repaint pace while a radar circle grows (s; about 30 a second).</summary>
        public const float RadarMinimapPace = 0.03f;

                                                                                                                                           
                                                                                                                                              
                                                                                                                                                
                                                                                                                    
        public static float FogStep => FowDt;

        readonly OzFowRadar radar = new OzFowRadar();
        int radarMiniSeen = -1; float radarMiniAt;
        struct RadarNote { public int Id, Sight; public float From, Edge; public OzFowRadar.Step S; }
        readonly List<RadarNote> radarNotes = new List<RadarNote>(8);

                                                                                                                                                  
                                                                                                  
        public static double RadarMsLast, RadarMsMax; public static int RadarFrames;
        public static void RadarCostReset() { RadarMsLast = RadarMsMax = 0.0; RadarFrames = 0; }
                                                                                                                                      
        public static double FogClockSeconds; public static int FogClockFrames;
        /// <summary>Checks: a radar's circle radius now (Zod px); -1 = none (not ours, a ruin, the fog off).</summary>
        public static float RadarRadiusPx(int id) => I && I.mask != null ? I.radar.RadiusOf(id) : -1f;
        /// <summary>Checks: the seconds a radar's circle has grown; -1 = none.</summary>
        public static float RadarAge(int id) => I && I.mask != null ? I.radar.AgeOf(id) : -1f;
        /// <summary>Checks: the radius a radar's circle began from, and the open ground's edge measured then (Zod px); -1 = none.</summary>
        public static float RadarFromPx(int id) => I && I.mask != null ? I.radar.FromOf(id) : -1f;
        public static float RadarEdgePx(int id) => I && I.mask != null ? I.radar.EdgeOf(id) : -1f;
        /// <summary>Checks: radar circles growing now.</summary>
        public static int RadarGrowing => I ? I.radar.Growing : 0;
        /// <summary>Checks: this match's radar circles (null with no level).</summary>
        public static OzFowRadar Radar => I ? I.radar : null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void RadarStatics() { RadarCostReset(); FogClockSeconds = 0.0; FogClockFrames = 0; }

        /// <summary>StartFog, before mask.ShowAll(): the radars the player holds now open their whole circle at once (no animation).</summary>
        void RadarStart()
        {
            radar.Reset();
            radar.Begin(0f);
            int n = RadarFeed(true);
            radar.End();
            radarNotes.Clear();
            if (n > 0) Debug.Log($"[OpenZ FogOfWar] radar circle: {n} radar(s) of ours at the start, {OzFowRadar.CirclePx / 8} m open at once (the start area)");
        }

        /// <summary>Update, every frame with the fog on: new radars of ours start their opening, growing ones grow, lost ones forget it.</summary>
        void RadarStep()
        {
            long t0 = Stopwatch.GetTimestamp();
            float step = FogStep;
            radar.Begin(step);                                                          // real time (the fixed step while a clip records)
            RadarFeed(false);
            radar.End();
            if (radar.Growing > 0)
            {
                if (MinimapPaints != radarMiniSeen) { radarMiniSeen = MinimapPaints; radarMiniAt = Time.unscaledTime - Time.unscaledDeltaTime; }   // the last repaint was last frame
                float next = radarMiniAt + RadarMinimapPace;
                if (miniNext > next) miniNext = next;
            }
            double ms = (Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency;
            RadarMsLast = ms; if (ms > RadarMsMax) RadarMsMax = ms; RadarFrames++;
            FogClockSeconds += step; FogClockFrames++;
            if (radarNotes.Count > 0) RadarLog();                                       // after the time is taken
        }

                                                                                                                          
        void RadarReset() => radar.Reset();

        /// <summary>Feeds the player's standing radars to the growth; returns how many there are. A start or an end is noted (logged later).</summary>
        int RadarFeed(bool instant)
        {
            int agro = W.S != null ? W.S.agro_distance : 40, n = 0;
            var list = W.Objects;
            for (int i = 0; i < list.Count; i++)
            {
                var o = list[i];
                if (o == null || o.Kind != ZKind.Building || o.Type != "radar" || o.Owner != player || o.Destroyed || o.KillAt >= 0) continue;
                n++;
                int sight = SightPx(o, agro);
                var s = radar.See(mask, o.Id, o.CenterX, o.CenterY, sight, instant);
                if (s == OzFowRadar.Step.Started || s == OzFowRadar.Step.Opened || s == OzFowRadar.Step.AlreadyOpen)
                    radarNotes.Add(new RadarNote { Id = o.Id, Sight = sight, From = radar.FromOf(o.Id), Edge = radar.EdgeOf(o.Id), S = s });
            }
            return n;
        }

        void RadarLog()
        {
            for (int i = 0; i < radarNotes.Count; i++)
            {
                var r = radarNotes[i];
                if (r.S == OzFowRadar.Step.Started)
                    Debug.Log($"[OpenZ FogOfWar] radar circle: radar #{r.Id} stands and is ours, its circle opens from {r.From / 8f:0.#} m to {OzFowRadar.CirclePx / 8} m over {OzFowRadar.GrowSeconds:0.0} s "
                              + $"(its building sight {r.Sight / 8f:0.#} m, open ground round it {r.Edge / 8f:0.#} m)");
                else if (r.S == OzFowRadar.Step.Opened) Debug.Log($"[OpenZ FogOfWar] radar circle: radar #{r.Id} open ({OzFowRadar.CirclePx / 8} m)");
                else Debug.Log($"[OpenZ FogOfWar] radar circle: radar #{r.Id} stands and is ours, its {OzFowRadar.CirclePx / 8} m are all open already (nothing to animate)");
            }
            radarNotes.Clear();
        }
    }
}
