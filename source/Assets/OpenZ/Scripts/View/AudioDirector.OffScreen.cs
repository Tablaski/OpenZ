using UnityEngine;

namespace OpenZ
{
    public partial class AudioDirector
    {
                                                                                                                                               
                                                                                                                                           
                                                                                                           
        public bool OffScreenNow(string id, Vector3 pos)
        {
            id = Canon(id);
            if (id == null || Combat.ContainsKey(id)) return false;
            var d = Def(id);
            if (d == null || !d.is3D || !d.inViewOnly || sweeping || !cam) return false;
            if (OzFpsView.Own(pos)) return false;
            var vp = cam.WorldToViewportPoint(pos);
            bool inView = vp.z > 0 && vp.x > -0.35f && vp.x < 1.35f && vp.y > -0.35f && vp.y < 1.35f;
            if (inView) return false;
            bool near = vp.z > 0 && vp.x > -1.5f && vp.x < 2.5f && vp.y > -1.5f && vp.y < 2.5f;
            return !(d.offscreen && near);
        }
    }
}
