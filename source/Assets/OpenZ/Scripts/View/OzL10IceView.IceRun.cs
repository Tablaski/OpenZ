using UnityEngine;
using OpenZ.Sim;
using UnityEngine.Rendering;

namespace OpenZ
{
    public sealed partial class OzL10IceView
    {
        Material jimSurface;
        Texture2D jimMask;
        Mesh jimMesh;
        void BuildIceRun()
        {
            var template=Resources.Load<Material>(Res+"IceRun");
            if(!template)throw new System.InvalidOperationException("Missing L09 ford material");
            iceSrc=jimSurface=new Material(template) { name="L09 breakable ice" };
            const int scale=4,w=228*scale,h=268*scale;
            var pixels=new Color32[w*h];
            Vector3[] corners=new Vector3[8];
            int[] tris={0,1,2,2,3,0,4,5,6,6,7,4};
            iceY=-.20f;
            for(int i=0;i<2;i++)
            {
                var c=ZIceRun.At(i);
                int x0=2*c.X,x1=x0+2*c.Across,y0=2*c.Y,y1=y0+2*c.Width;
                float px=.5f*(x0+x1),py=.5f*(y0+y1);
                int v=4*i;
                corners[v]=new Vector3(x0-1,iceY,-y0+1);
                corners[v+1]=new Vector3(x1+1,iceY,-y0+1);
                corners[v+2]=new Vector3(x1+1,iceY,-y1-1);
                corners[v+3]=new Vector3(x0-1,iceY,-y1-1);
                for(int j=(y0-1)*scale;j<(y1+1)*scale;j++)
                for(int k=(x0-1)*scale;k<(x1+1)*scale;k++)
                {
                    float x=(k+.5f)/scale, y=(j+.5f)/scale;
                    float a=Mathf.PerlinNoise(x*.45f+33,y*.58f);
                    float b=Mathf.PerlinNoise(x*1.7f,y*1.38f+3);
                    float qx=Mathf.Abs(x-px)-c.Across+.91f,qy=Mathf.Abs(y-py)-c.Width+.91f;
                    float d=.91f-Mathf.Sqrt(Mathf.Pow(Mathf.Max(0,qx),2)+Mathf.Pow(Mathf.Max(0,qy),2))
                        -Mathf.Min(Mathf.Max(qx,qy),0)+.72f*(a-.5f)+.28f*(b-.5f);
                    float thick=Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.14f,.43f,d));
                    float blown=Mathf.PerlinNoise(x*.25f+y*.14f,y*.78f+x*.37f);
                    float snow=.03f+.38f*blown*blown+.24f*(1-Mathf.Clamp01(d));
                    pixels[(244*scale-j-1)*w+24*scale+k]=new Color(thick*(.48f+.28f*a+.22f*b),.41f+.47f*a,snow,1);
                }
            }
            jimMask=new Texture2D(w,h,TextureFormat.RGBA32,true,true)
                {name="L09 ford sheet",filterMode=FilterMode.Trilinear,wrapMode=TextureWrapMode.Clamp};
            jimMask.SetPixels32(pixels);jimMask.Apply(true,true);
            jimSurface.SetTexture("_L10IceMask",jimMask);
            jimMesh=new Mesh {name="L09 ford surface",vertices=corners,triangles=tris};
            jimMesh.RecalculateBounds();jimMesh.UploadMeshData(true);
            var go=new GameObject("L09 ice fords");
            go.transform.SetParent(transform,false);
            go.AddComponent<MeshFilter>().sharedMesh=jimMesh;
            var mr=go.AddComponent<MeshRenderer>();mr.sharedMaterial=jimSurface;
            mr.shadowCastingMode=ShadowCastingMode.Off;mr.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
        }
    }
}
