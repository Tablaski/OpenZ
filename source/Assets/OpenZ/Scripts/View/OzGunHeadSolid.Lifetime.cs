                                                                                                                                                  
                                                                          
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                                
                                                                                                                                                   
                                                                                                                                               
                                                                                                                       
                                                                                                                                                
                                                                                                                          
                                                                                                                                               
                                                                                                                                                 
                                                                                                           
                                                                                                                                                 
                                                                                                                                                
                                                           
                  
    public static partial class OzGunHeadSolid
    {
        public static bool HeadKeepOnCamera = true, LogRemoved = true;
        /// <summary>Counters: heads removed, heads the gate kept on camera at least one frame (their wreck waited for them).</summary>
        public static int HeadsRemoved, HeadsKeptByGate;
        public static string LastRemoved = "-";
    }

    public partial class UnitView
    {
        WreckSinkGate.Ticket headSinkTicket; bool headKeptCounted;

        /// <summary>WreckSinkWaits: true = the landed head is on camera (inside the gate's cap): the wreck waits for it.</summary>
        bool HeadSinkWaits()
        {
            if (!OzGunHeadSolid.HeadKeepOnCamera || !tossed || !tossLanded || !tossed.gameObject.activeInHierarchy) return false;
            bool wait = WreckSinkGate.Hold(ref headSinkTicket, Obj != null ? Obj.Id : GetInstanceID(), tossed.gameObject, tossed.position);
            if (wait && !headKeptCounted) { headKeptCounted = true; OzGunHeadSolid.HeadsKeptByGate++; }
            return wait;
        }

        /// <summary>A thrown head is being taken away now: the log line.</summary>
        internal void HeadRemoved(string who)
        {
            if (!tossed) return;
            OzGunHeadSolid.HeadsRemoved++;
            if (!OzGunHeadSolid.LogRemoved) return;
            var p = tossed.position;                                                                         // 1.6 kit fx16_gun_head_solid_fix3 (N93 round 4): every game-view camera, as the gate
            bool headSeen = WreckSinkGate.SeenByAny(p, 1f, tossed.gameObject.layer), hullSeen = WreckSinkGate.SeenByAny(transform.position, 1f, gameObject.layer);
            float sinceLanded = tossLanded ? Mathf.Max(0f, tossT - tossDur) : -1f;
            OzGunHeadSolid.LastRemoved = $"head removed {Obj?.Type}#{Obj?.Id}: by {who}, {(sinceLanded >= 0f ? sinceLanded.ToString("F1") + " s after it landed" : "before it landed")}, {deathT:F1} s after the death; " +
                                         $"at ({p.x:F2}, {p.y:F2}, {p.z:F2}), {Vector3.Distance(new Vector3(p.x, 0f, p.z), new Vector3(transform.position.x, 0f, transform.position.z)):F1} m from its hull; on camera: head {headSeen}, hull {hullSeen}; the gate let go: hull {(wreckSinkTicket != null ? wreckSinkTicket.why ?? "-" : "not asked")}, head {(headSinkTicket != null ? headSinkTicket.why ?? "-" : "not asked")}; cameras {WreckSinkGate.CameraNames()}";
            Debug.Log("[OpenZ N93] " + OzGunHeadSolid.LastRemoved);
        }
    }
}
