// OpenZ (GPL-3.0) - 1.6, kit fx16_gun_head_solid_fix2 (tracker N93 round 3, gone about 40 s after its death while
// the other three heads still lay). View only: nothing under Scripts/Sim.
using UnityEngine;

namespace OpenZ
{
    /// <summary>
    /// A thrown head (a gun's or a tank's turret) lives exactly as long as its wreck: when the wreck sinks (UnitView.BeginFade) the landed head
    /// sinks with it and is removed with it (UnitView.UpdateFade -> Hide -> Destroy). The wreck asks the sink gate (WreckSinkGate, owner item 154:
    /// Before it sinks, but it asked with the HULL only: its own position and the renderers under its own object;
    /// the head is not under that object (TossTurret unparents it) and lands up to the rules' debris reach away (Zod's
    /// max_turrent_horizontal_distance, up to about 37 m). So a head in full view went under and was removed as soon as its hull was off camera
    /// (UnitView.WreckSink.cs's own summary says "its hull and a landed turret" wait; the code asked for the hull alone).
    /// <para>Now (<see cref="HeadKeepOnCamera"/>): the landed head asks the same gate for itself, in the same group as its wreck (one wreck in
    /// the cap): the wreck waits while its hull OR its head is on camera; off camera, or past the gate's cap, both sink as before. Every head of
    /// every kind keeps the same rule (gun, howitzer, missile cannon, gatling, the tanks' turrets).</para>
    /// <para>Log (<see cref="LogRemoved"/>): "[OpenZ N93] head removed ..." whenever a thrown head is taken away: by whom (the wreck's sink end,
    /// another Hide, the view destroyed, a Unit editor deck gone, sunk in open water), how long after it landed and after the death, where, and
    /// whether it and its hull were on camera then.</para>
    /// </summary>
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
