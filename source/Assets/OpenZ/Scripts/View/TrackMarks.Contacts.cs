using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

namespace OpenZ
{
    // Short-range diffuse occlusion on bright snow and sunlit river sand. Derive the patches from
    // the same axle spacing and contact plane as the rolling vehicle.
    public partial class TrackMarks
    {
        const int ContactLimit = 192;
        [StructLayout(LayoutKind.Sequential)]
        struct Shoe
        {
            public Vector3 pos;
            public Vector2 uv;       // measured in metres from the axle midpoint
            public Vector4 body;     // half-gauge, half-span, tyre radius (negative for treads), opacity
        }
        Shoe[] contacts;
        Mesh contactMesh;
        Material contactMat;
        int contactCount, lastContactCount;
        bool contactsDirty;
        void InitContacts()
        {
            var sh = Resources.Load<Shader>("OpenZ/FX/OzSnowContact");
            if (!sh || !sh.isSupported) return;
            contactMat = new Material(sh);
            contactMesh = new Mesh { name = "Vehicle contact shadows" };
            contactMesh.MarkDynamic();
            contacts = new Shoe[ContactLimit * 4];
            contactMesh.SetVertexBufferParams(contacts.Length,
                new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord1, VertexAttributeFormat.Float32, 4));
            var index = new ushort[ContactLimit*6];
            for (int i=0; i<ContactLimit; ++i)
            {
                int j = i*6, k = i*4;
                index[j] = index[j+3] = (ushort)k;
                index[j+1] = (ushort)(k+1);
                index[j+2] = index[j+4] = (ushort)(k+2);
                index[j+5] = (ushort)(k+3);
            }
            contactMesh.SetIndexBufferParams(index.Length, IndexFormat.UInt16);
            contactMesh.SetIndexBufferData(index,0,0,index.Length,Quiet);
            contactMesh.subMeshCount=1;
            contactMesh.bounds=Surface.Bounds;
        }
        void Contact(Runner r)
        {
            var v = r.v;
            if (v.ozUnseen || !v.isActiveAndEnabled || v.Dying || v.Obj.Destroyed || v.Obj.IsGeneralBike ||
                contactCount >= ContactLimit || OzFogOfWar.Covers(v.Obj) || ZodBriefing.EndingHides(v)) return;
            bool bank=game.level=="L03" || game.level=="L01";
            if(bank && v.ozFar) return;
            float visible = OzFpsView.RoofVisibility(v);
            if (visible < .005f) return;
            v.transform.GetPositionAndRotation(out var pos, out var rot);
            Vector3 x=rot*Vector3.right, z=rot*Vector3.forward;
            var centre = pos + x*r.offX + z*r.contactMid;
            // The broad directional shadow on the river flats can be a
            // metre from the near tread. Seat this short patch on the
            // actual bank, including the small rise at the road shoulder.
            if (bank && centre==r.patchAt && rot==r.patchRotation && Time.unscaledTime<r.patchNext)
            {
                x=r.patchAcross; z=r.patchAhead; centre.y=r.patchY;
            }
            else if (bank && Surface.RenderY(centre.x,centre.z,out float h) && Mathf.Abs(h-centre.y)<.45f)
            {
                r.patchAt=centre; r.patchRotation=rot; r.patchNext=Time.unscaledTime+.26f;
                r.patchY=centre.y=h;
                if (Surface.RenderY(centre.x+x.x,centre.z+x.z,out float rX) &&
                    Surface.RenderY(centre.x-x.x,centre.z-x.z,out float lX) &&
                    Surface.RenderY(centre.x+z.x,centre.z+z.z,out float fZ) &&
                    Surface.RenderY(centre.x-z.x,centre.z-z.z,out float bZ) &&
                    Mathf.Abs(rX-lX)<.58f && Mathf.Abs(fZ-bZ)<.58f)
                {
                    x.y=(rX-lX)*.5f;
                    z.y=(fZ-bZ)*.5f;
                }
                r.patchAcross=x; r.patchAhead=z;
            }
            centre.y += bank ? .042f : .046f;
            float sx=r.gauge+.61f+r.width*.72f, sz=r.axleHalf+.84f;
            float width=r.width*.6f+.28f;
            var pack=new Vector4(r.gauge, r.axleHalf, r.gait==Gait.Wheels ? width : -width, visible*(bank ? 1.24f : 1f));
            int k=contactCount++*4;
            var p=centre-x*sx-z*sz;
            var q=centre+x*sx-z*sz;
            if (contacts[k].pos == p && contacts[k+3].pos == q && contacts[k+1].pos == p+z*(sz*2f)
                && contacts[k].body == pack) return;
            contactsDirty=true;
            contacts[k]   = new Shoe {pos=p,uv=new Vector2(-sx,-sz),body=pack};
            contacts[k+1] = new Shoe {pos=p+z*(sz*2f),uv=new Vector2(-sx,sz),body=pack};
            contacts[k+2] = new Shoe {pos=q+z*(sz*2f),uv=new Vector2(sx,sz),body=pack};
            contacts[k+3] = new Shoe {pos=q,uv=new Vector2(sx,-sz),body=pack};
        }
        void FlushContacts()
        {
            if(contactCount==0) return;
            if (contactsDirty || lastContactCount!=contactCount)
            {
                contactMesh.SetVertexBufferData(contacts,0,0,contactCount*4,0,Quiet);
                contactsDirty=false;
                if(lastContactCount!=contactCount)
                {
                    contactMesh.SetSubMesh(0,new SubMeshDescriptor(0,contactCount*6) {
                        bounds = contactMesh.bounds, firstVertex=0, vertexCount=contactCount*4 },Quiet);
                    lastContactCount=contactCount;
                }
            }
            Graphics.DrawMesh(contactMesh,Matrix4x4.identity,contactMat,0,null,0,null,ShadowCastingMode.Off,false);
        }
    }
}
