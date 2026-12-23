using System.Collections.Generic;
using OpenZ.Sim;
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                         
                                                                                                                                             
                                                                                                                                              
                                                                                                                                     
                                                              
                                                                                                                                                  
                                                                                                                                             
                                                                                                                                             
                                                                                                                                            
                                                                                                                                                
                                                                       
                  
    public static class GunSpin
    {
        public static bool Enabled = true;
        /// <summary>Share of the old flight time the spinning flight keeps (0.65-0.75 = 25-35 % shorter).</summary>
        public static float Keep = 0.7f;
        /// <summary>false (default) = the toss starts later and lands on the rules' blast; true = it starts at Zod's moment and lands sooner.</summary>
        public static bool EndsSooner = false;
        public static readonly HashSet<string> Types = new HashSet<string> { "gun", "howitzer" };
                                                                                                                                                           
                                                                                                                                           
                                                                                                                                                  
                                                                                                                                               
                                                                                                                                         
                                                                                                                                            
                                                                                                 
        public static bool ShortOn = true;
        public static float ShortFlight = 1.5f;
        public static readonly HashSet<string> ShortTypes = new HashSet<string> { "gatling" };
        internal static bool Short(ZObject o) => Enabled && ShortOn && o != null && o.Kind == ZKind.Cannon && ShortTypes.Contains(o.Type);
        /// <summary>Play check / log: short tosses moved later, flights cut.</summary>
        public static int ShortLater, ShortCapped;
        internal static bool Applies(ZObject o) => Enabled && o != null && o.Kind == ZKind.Cannon && Types.Contains(o.Type);

        /// <summary>One toss for the check: the unit, its type, when it started (Time.time), its flight (real s), the rules' debris missile it
        /// lands on (null = none found).</summary>
        public sealed class Toss { public int id; public string type; public float start, flight, oldFlight = -1f; public ZMissile debris; public bool rule; }
        /// <summary>The flight a toss moved by the rule would have had (unit id -> real s), for the check.</summary>
        public static readonly Dictionary<int, float> OldFlight = new Dictionary<int, float>();
        public static readonly List<Toss> Last = new List<Toss>();
        public static int Later, Sooner;
    }

    public partial class UnitView
    {
        ZMissile GunSpinDebris()
        {
            if (game == null || game.World == null || Obj == null) return null;
            foreach (var x in game.World.PendingMissiles) if (x.debris && x.attackerId == Obj.Id) return x;
            foreach (var x in game.World.QueuedMissiles) if (x.debris && x.attackerId == Obj.Id) return x;
            return null;
        }

        /// <summary>BeginWreck (a cannon): the toss moment, later by (1 - Keep) of the flight it would have had (the default way).</summary>
        float GunSpinTossAt(float at)
        {
            if (GunSpin.Short(Obj)) return GunSpinShortAt(at);                                      // 1.6 kit fx16_gatling_head_spin: the gatling's head flies at most GunSpin.ShortFlight
            if (!GunSpin.Applies(Obj) || GunSpin.EndsSooner) return at;
            var m = GunSpinDebris(); if (m == null) return at;
            float land = deathT + OpenZFxPlayer.RealFlight((float)(m.explodeTime - game.World.Time), game.gameSpeed);
            float flight = land - at;
            if (flight <= 0.6f) return at;
            GunSpin.Later++; GunSpin.OldFlight[Obj.Id] = flight;
            if (GunSpin.OldFlight.Count > 128) GunSpin.OldFlight.Clear();
            return at + flight * (1f - GunSpin.Keep);
        }

        /// <summary>TossTurret: the flight (the other way only: GunSpin.EndsSooner).</summary>
        float GunSpinFlight(float dur)
        {
            if (GunSpin.Short(Obj))
            {   // 1.6 kit fx16_gatling_head_spin: default way the flight is already about ShortFlight (the toss started later); the other way, no debris found
                // or the smoulder guard below: cut here (it lands that much before the rules' blast)
                if (dur <= GunSpin.ShortFlight + 0.1f) return dur;
                GunSpin.ShortCapped++; if (!GunSpin.OldFlight.ContainsKey(Obj.Id)) GunSpin.OldFlight[Obj.Id] = dur;
                if (GunSpin.OldFlight.Count > 128) GunSpin.OldFlight.Clear();
                return GunSpin.ShortFlight;
            }
            if (!GunSpin.Applies(Obj) || !GunSpin.EndsSooner) return dur;
            GunSpin.Sooner++; GunSpin.OldFlight[Obj.Id] = dur;
            if (GunSpin.OldFlight.Count > 128) GunSpin.OldFlight.Clear();
            return Mathf.Max(0.6f, dur * GunSpin.Keep);
        }

        /// <summary>1.6 kit fx16_gatling_head_spin: BeginWreck (a gatling), the default way: the toss starts so that a ShortFlight flight lands on the rules'
        /// debris blast; never later than 1 s before the wreck's own smoulder end (WreckFx.SmoulderSeconds, it would start sinking first).</summary>
        float GunSpinShortAt(float at)
        {
            if (GunSpin.EndsSooner) return at;
            var m = GunSpinDebris(); if (m == null) return at;
            float land = deathT + OpenZFxPlayer.RealFlight((float)(m.explodeTime - game.World.Time), game.gameSpeed);
            float flight = land - at;
            if (flight <= GunSpin.ShortFlight + 0.05f) return at;
            float later = Mathf.Min(land - GunSpin.ShortFlight, WreckFx.SmoulderSeconds - 1f);
            if (later <= at) return at;
            GunSpin.ShortLater++; GunSpin.OldFlight[Obj.Id] = flight;
            if (GunSpin.OldFlight.Count > 128) GunSpin.OldFlight.Clear();
            return later;
        }

        void GunSpinNote(ZMissile m, float dur)
        {
            if (Obj == null || Obj.Kind != ZKind.Cannon) return;                                     // every cannon's toss (the check compares the others too)
            GunSpin.Last.Add(new GunSpin.Toss { id = Obj.Id, type = Obj.Type, start = Time.time, flight = dur, debris = m, rule = GunSpin.Applies(Obj),
                                                oldFlight = GunSpin.OldFlight.TryGetValue(Obj.Id, out float of) ? of : -1f });
            if (GunSpin.Last.Count > 64) GunSpin.Last.RemoveAt(0);
        }
    }
}
