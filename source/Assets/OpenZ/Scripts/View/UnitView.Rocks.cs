using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                   
                            
                                                                                                                                         
                                                                                                                               
                                                                                                                                            
                                                                                                                            
               
                  
                  
    public partial class UnitView
    {
        /// <summary>StartFlip: the flipped hull is a big body against the rocks (until its fade begins).</summary>
        void RockFlip(BoxCollider bc)
        {
            if (!wreckBody || !bc) return;
            var ls = transform.lossyScale;
            OzRockBody.Add(gameObject, wreckBody, OzRockBody.Kind.FlipHull, new Vector3(bc.size.x * Mathf.Abs(ls.x), bc.size.y * Mathf.Abs(ls.y), bc.size.z * Mathf.Abs(ls.z)), WreckFx.SmoulderSeconds - 0.5f, () => fading);
        }

        /// <summary>BeginFade: the sink depth of the wreck; a flipped hull lying on a rock pops away now instead (0 = no sink).</summary>
        float RockFadeDepth(float depth)
        {
            if (!flipWreck || !OzRockBody.OnRockNow(gameObject)) return depth;
            OzRockBody.CountPop(gameObject);
            PopAway();
            return 0f;
        }
    }
}
