using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                    
                                                                                                                                     
                                                                                                                                      
                                                                                                                                   
                                                                                                                                 
                                                                                                                               
                  
    [DisallowMultipleComponent]
    public class WreckClipBaked : MonoBehaviour
    {
        [Tooltip("WreckPieces.SquashOuter the bake used")] public float squashOuter = -1f;
        [Tooltip("the frag_ meshes the cut was made from")] public Mesh[] src;
        [Tooltip("the cut + squashed piece of each (null = the cut left nothing there)")] public Mesh[] cut;
        [Tooltip("the core box of each (the cut piece's bounds before the squash)")] public Bounds[] box;
        [Tooltip("the parent renderer's mesh at the bake (ClipSet takes the bin walls from its bounds)")] public Mesh model;
        [Tooltip("bake note")] public string note;

        public bool Matches(float squash) =>
            src != null && cut != null && box != null && src.Length > 0 && src.Length == cut.Length && src.Length == box.Length &&
            Mathf.Abs(squashOuter - squash) <= 1e-4f;

        /// <summary>The holder's parent still shows the mesh the bins were measured on (a run-time swap of that mesh, e.g. a wheel cut,
        /// sends the set back to the runtime cut, as before).</summary>
        public bool SameModel(Transform holder)
        {
            var p = holder ? holder.parent : null;
            var mf = p ? p.GetComponent<MeshFilter>() : null;
            Mesh cur = mf ? mf.sharedMesh : null;
            return cur == model;
        }

        public bool Has(Mesh m)
        {
            if (!m || src == null) return false;
            for (int i = 0; i < src.Length; i++) if (src[i] == m) return true;
            return false;
        }

        public bool TryGet(Mesh m, out (Mesh m, Bounds box) e)
        {
            e = default;
            if (!m || src == null) return false;
            for (int i = 0; i < src.Length; i++)
                if (src[i] == m) { e = cut[i] ? (cut[i], box[i]) : ((Mesh)null, default(Bounds)); return true; }
            return false;
        }
    }
}
