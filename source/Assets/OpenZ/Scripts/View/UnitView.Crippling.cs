using OpenZ.Sim;
using UnityEngine;

namespace OpenZ
{
    public partial class UnitView
    {
        Quaternion CripplingVisual(bool moving)
        {
            if (!moving || OzMotion.Reduced || Obj.Destroyed || !Obj.CripplingActive ||
                game.World.UnitTesting != null && game.World.UnitTesting.Held(Obj) || OzRadarLoss.Covers(Obj))
                return Quaternion.identity;
            float shake = (float)Obj.CripplingValue(ZBehaviorKey.GreenShake);
            if (shake <= 0) return Quaternion.identity;
            // Simulation time keeps pause and game-speed controls coherent. No simulation RNG is consumed.
            float phase = (float)(game.World.Time * 29 + Obj.Id * 2.17);
            return Quaternion.Euler(Mathf.Sin(phase) * shake, 0, Mathf.Sin(phase * 1.37f) * shake);
        }
    }
}
