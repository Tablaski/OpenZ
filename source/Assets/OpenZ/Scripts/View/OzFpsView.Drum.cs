// OpenZ (GPL-3.0). The fixed bearing behind the live Gatling rotor.
// The turret's original front shield is hollow when seen from the breech.
// The short backplate below is in gun space so recoil and aim stay rigid.
using System.Collections.Generic;
using OpenZ.Sim;
using UnityEngine;
using UnityEngine.Rendering;

namespace OpenZ
{
    public sealed partial class OzFpsView
    {
        static Mesh redDrum, blueDrum;
        static Material drumMaterial;
        void DrumGuard(Renderer rotor, Vector3 offset=default, float size=1f)
        {
            if(!drumMaterial)
            {
                var shade=Shader.Find("OpenZ/TeamLit");
                if(!shade)return;
                drumMaterial=new Material(shade){name="Gatling receiver",hideFlags=HideFlags.DontSave};
                drumMaterial.SetFloat("_UseVertexColor",1);
                drumMaterial.SetFloat("_VertexColorSRGB",1);
                drumMaterial.SetFloat("_Metallic",.23f);
                drumMaterial.SetFloat("_Smoothness",.385f);
            }
            bool red=unit.Owner==Team.Red;
            if(red && !redDrum)redDrum=MakeDrum(true);
            if(!red && !blueDrum)blueDrum=MakeDrum(false);
            var fixedPart=new GameObject("OzFpsGun_Drum") {layer=rotor.gameObject.layer};
            var p=fixedPart.transform;
            p.SetParent(gunPivot,false);
            p.localPosition=anchorLocal+offset;
            p.localRotation=Quaternion.LookRotation(gunAxis,Vector3.up);
            p.localScale=Vector3.one*(size/Mathf.Max(.001f,gunScale));
            fixedPart.AddComponent<MeshFilter>().sharedMesh=red ? redDrum : blueDrum;
            var shell=fixedPart.AddComponent<MeshRenderer>();
            shell.sharedMaterial=drumMaterial;
            shell.shadowCastingMode=ShadowCastingMode.Off;
            shell.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
            GunRenderers.Add(shell); gunParts++;
        }

        static Mesh MakeDrum(bool red)
        {
            var points=new List<Vector3>(1700);
            var tint=new List<Color32>(1700);
            var triangles=new List<int>(2600);
            Color32 Paint(int a,int b,int c)=>new Color32((byte)a,(byte)b,(byte)c,255);
            var baseSteel=Paint(73,72,68);
            var dark=Paint(44,42,38);
            var joint=Paint(23,23,22);
            var steel=Paint(136,129,114);
            var shine=Paint(177,168,153);
            var sand=Paint(195,153,95);
            var hot=red?Paint(191,35,23):Paint(32,76,185);
            void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color32 paint)
            {
                int i=points.Count;
                points.Add(a); points.Add(b); points.Add(c); points.Add(d);
                for(int j=0;j<4;j++)tint.Add(paint);
                triangles.Add(i);triangles.Add(i+1);triangles.Add(i+2);
                triangles.Add(i);triangles.Add(i+2);triangles.Add(i+3);
            }
            // Segments run rear to front. Decreasing z at a constant
            // radius gives an inward-facing bore. Per-facet normals.
            void Rim(float z0,float r0,float z1,float r1,Color32 col,int sides=20,
                int first=0,int n=0,float offsetX=0,float offsetY=0)
            {
                float step=2f*Mathf.PI/sides;
                Vector3 V(int i,float r,float z) =>
                    new Vector3(offsetX+Mathf.Sin((i+.5f)*step)*r,offsetY+Mathf.Cos((i+.5f)*step)*r,z);
                int end=first+(n>0?n:sides);
                for(int i=first;i<end;i++)
                    Quad(V(i,r0,z0),V(i,r1,z1),V(i+1,r1,z1),V(i+1,r0,z0),col);
            }
            // Machined steel boss and inset concentric backplate.
            Rim(-.106f,0,-.106f,.079f,dark);
            Rim(-.106f,.079f,-.101f,.085f,steel);
            Rim(-.101f,.085f,-.096f,.085f,joint);
            Rim(-.096f,.085f,-.096f,.105f,baseSteel);
            Rim(-.096f,.105f,-.089f,.112f,shine);
            Rim(-.089f,.112f,-.068f,.112f,baseSteel);
            Rim(-.068f,.112f,-.064f,.107f,dark);
            Rim(-.064f,.107f,.035f,.107f,joint);
            Rim(-.060f,.109f,-.055f,.113f,sand);
            Rim(-.055f,.113f,-.013f,.113f,sand);
            Rim(-.043f,.114f,-.025f,.114f,hot);
            Rim(-.013f,.113f,-.009f,.107f,steel);
            Rim(.002f,.108f,.005f,.111f,steel);
            Rim(.005f,.111f,.032f,.111f,baseSteel);
            Rim(.032f,.111f,.036f,.105f,steel);
            Rim(.036f,.105f,.036f,.078f,dark);
            Rim(.036f,.078f,-.028f,.078f,joint);
            for (int i=0;i<10;i++)
            {
                float a=i*Mathf.PI*.2f;
                float x=.095f*Mathf.Sin(a),y=.095f*Mathf.Cos(a);
                Rim(-.0965f,0,-.0965f,.0078f,joint,10,0,0,x,y);
                Rim(-.101f,0,-.101f,.005f,steel,6,0,0,x,y);
                Rim(-.101f,.005f,-.100f,.0059f,shine,6,0,0,x,y);
                Rim(-.100f,.0059f,-.096f,.0059f,baseSteel,6,0,0,x,y);
                Rim(.006f,.1115f,.025f,.1115f,joint,20,i*2,1);
            }
            var m=new Mesh{name="Gatling bearing",hideFlags=HideFlags.DontSave};
            m.SetVertices(points);m.SetColors(tint);m.SetTriangles(triangles,0);
            m.RecalculateNormals();m.RecalculateBounds();
            m.UploadMeshData(true);
            return m;
        }
    }
}
