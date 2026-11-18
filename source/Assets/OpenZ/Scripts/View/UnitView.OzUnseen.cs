using UnityEngine;
using UnityEngine.Rendering;

namespace OpenZ
{
    /// <summary>1.6 kit perf16_far_units, rounds 2 and 3: written by OzFarUnits (View/OzFarUnits.cs: Unseen, UnseenBody).</summary>
    public partial class UnitView
    {
        [System.NonSerialized] public bool ozUnseen; [System.NonSerialized] public float ozUnseenAt = -1f;
        [System.NonSerialized] public bool ozBodyOff; [System.NonSerialized] public Renderer[] ozShRs; [System.NonSerialized] public ShadowCastingMode[] ozShModes;
        [System.NonSerialized] public int ozAwakeUntil; [System.NonSerialized] public AnimatorCullingMode ozCullBefore;
        internal Animator OzAnim => anim;
    }
}
