// OpenZ (GPL-3.0) - version 1.6, kit l10_brief_redo round 4 (30 Nov): the level 10 shuttle film's driver of the game's own shuttle.
// One LateUpdate between the flight camera (ZodBriefing, order -60) and the real shuttle's own LateUpdate (OzPlayableShuttle, order 200,
// where its jets, downwash, shadow and lights are drawn): the stage puts the ship on the film's baked flight here (OzL10BriefingStage.Real.cs).
using UnityEngine;

namespace OpenZ
{
    [DefaultExecutionOrder(150)]
    public sealed class OzL10FilmShipDriver : MonoBehaviour
    {
        void LateUpdate() { var s = OzL10BriefingStage.I; if (s) s.RealDriverTick(); }
    }
}
