using UnityEngine;

namespace OpenZ
{
    public sealed partial class OzCaldera
    {
        public Shader plumeShader;
        readonly Batch plumes=new Batch();
        void Plume(Vector3 foot,float width,float height,float kind,float opacity)
            => AddPlume(plumes,foot,width,height,kind,opacity);

        internal static void AddPlume(Batch plumes,Vector3 foot,float width,float height,float kind,float opacity)
        {
            // Common GPU drift for steam, spatter smoke, chimney plumes and heat leak.
            float offset=Mathf.Repeat(foot.z*.3317f+foot.x*.7213f,1);
            Color tint=new Color(offset,kind,0,opacity);
            var extent=P(width,height,0);
            int k=plumes.Push(foot,extent,tint,Vector2.zero);
            plumes.Push(foot,extent,tint,Vector2.up);
            plumes.Push(foot,extent,tint,Vector2.one);
            plumes.Push(foot,extent,tint,Vector2.right);
            plumes.QuadIds(k,k+1,k+2,k+3);
        }
        void Vents()
        {
            if (plumes.v.Count==0 || !plumeShader) return;
            var vapour=Own(new Material(plumeShader){name=level+" exhaust"});
            vapour.SetTexture("_Grain",ash);
            var g=Flush(plumes,"Plumes",vapour,false);
            var mesh=g.GetComponent<MeshFilter>().sharedMesh;
            var bounds=mesh.bounds;
            bounds.Expand(75f);
            mesh.bounds=bounds;
        }
    }
}
