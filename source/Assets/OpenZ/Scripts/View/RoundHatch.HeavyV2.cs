using UnityEngine;

namespace OpenZ
{
    public partial class RoundHatch
    {
                                                                                                                                            
                                                                                                                                          
                                                                                                                                   
                                                                                                                             
        bool UseModelled(Transform root)
        {
            string frameNode = spec == null ? null : spec.prefix == "heavy_" ? OzHeavyTank.FrameNode : OzV2Units.FrameNodeFor(spec.prefix);   // 1.2 v2 units: the light tank v2's modelled hatch too (View/OzV2Units.cs)
            if (frameNode == null || !root) return false;
            Transform frame = null, hinge = null;
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (!frame && t.name == frameNode) frame = t;
                else if (!hinge && t.name == spec.prefix + "HatchHinge") hinge = t;
            }
            if (!frame || !hinge) return false;
            Frame = frame; Hinge = hinge; hingeRest = hinge.localRotation;
            return true;
        }
    }
}
