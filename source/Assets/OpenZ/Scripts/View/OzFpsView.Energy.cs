using OpenZ.Sim;
using UnityEngine;
using UnityEngine.Rendering;

namespace OpenZ
{
    public sealed partial class OzFpsView
    {
        // The world rig stows its effects when held. Build a single discharge
        // inside the copied cage using its real sockets, in gun space. Nothing
        // is spawned on the hidden character or detached when the sight recoils.
        Mesh coilMesh;
        Material coilPaint;
        const int Spokes=3, Links=8;
        readonly Vector3[] prongs=new Vector3[8];
        readonly Vector3[] filaments=new Vector3[(Spokes*Links+1)*4];
        Vector3 chargeAt, coilUp, coilSide;
        float ringRadius;
        int coilFrame;

        void ClearCoil()
        {
            if (coilMesh) Destroy(coilMesh);
            if (coilPaint) Destroy(coilPaint);
            coilPaint=null;
            coilMesh=null;
        }

        void FitCoil(Transform root, Matrix4x4 toLocal)
        {
            var sh=Resources.Load<Shader>("OpenZ/SightDischarge");
            if (!sh || !sh.isSupported) return;
            int bits=0;
            chargeAt=socketLocal;
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                string key=t.name;
                if (key=="ChargeBall") chargeAt=toLocal.MultiplyPoint3x4(t.position);
                else if (key.Length==6 && key.StartsWith("Ring_") && key[5]>='0' && key[5]<='7')
                {
                    int i=key[5]-'0';
                    prongs[i]=toLocal.MultiplyPoint3x4(t.position);
                    bits|=1<<i;
                }
            }
            coilSide=Quaternion.Inverse(gunRot)*Vector3.right;
            coilUp=Quaternion.Inverse(gunRot)*Vector3.up;
            ringRadius=bits==255 ? Vector3.Distance(prongs[0], prongs[4])*.5f : .07f/gunScale;
            if (bits!=255)
                for(int i=0;i<8;i++)
                    prongs[i]=chargeAt+ringRadius*(coilSide*Mathf.Cos(i*Mathf.PI/4f)+coilUp*Mathf.Sin(i*Mathf.PI/4f));
            var obj=new GameObject("OzFpsGun_Charge");
            obj.layer=GunRenderers[0].gameObject.layer;
            obj.transform.SetParent(gunPivot,false);
            var vertices=filaments.Length;
            var uv=new Vector2[vertices];
            var indices=new int[vertices/4*6];
            for(int j=0;j<vertices;j+=4)
            {
                int k=j/4*6;
                indices[k]=j; indices[k+1]=indices[k+3]=j+1;
                indices[k+2]=indices[k+4]=j+2; indices[k+5]=j+3;
                float strip=j==0?0:4;
                uv[j]=new Vector2(-1,strip-1); uv[j+1]=new Vector2(1,strip-1);
                uv[j+2]=new Vector2(-1,strip+1); uv[j+3]=new Vector2(1,strip+1);
            }
            coilMesh=new Mesh { name="Emitter and filaments", hideFlags=HideFlags.DontSave };
            coilMesh.MarkDynamic();
            coilMesh.vertices=filaments;
            coilMesh.uv=uv;
            coilMesh.triangles=indices;
            obj.AddComponent<MeshFilter>().sharedMesh=coilMesh;
            var mr=obj.AddComponent<MeshRenderer>();
            mr.shadowCastingMode=ShadowCastingMode.Off;
            mr.receiveShadows=false;
            mr.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
            coilPaint=new Material(sh) { hideFlags=HideFlags.DontSave };
            mr.sharedMaterial=coilPaint;
            GunRenderers.Add(mr);
            coilFrame=-1;
            UpdateCoil();
        }

        void UpdateCoil()
        {
            float t=Time.time;
            bool live=unit.ElPhase==ElectroPhase.Windup;
            float power=.24f+.76f*(float)unit.ElectroCharge01;
            float charge=(live?1.7f:power)+.065f*Mathf.Sin(t*13f)+kick*.62f;
            coilPaint.SetFloat("_Power",charge);
            int f=Mathf.FloorToInt(t*20);
            if (coilFrame==f) return;
            coilFrame=f;
            float size=ringRadius*(.31f+.22f*power+(live?.20f:0f));
            var centre=chargeAt;
            filaments[0]=centre+(-coilSide-coilUp)*size;
            filaments[1]=centre+(coilSide-coilUp)*size;
            filaments[2]=centre+(-coilSide+coilUp)*size;
            filaments[3]=centre+(coilSide+coilUp)*size;
            for (int j=0;j<Spokes;j++)
            {
                Vector3 start=centre, end=prongs[(f/4+j*3)&7];
                Vector3 perp=Vector3.Cross(end-centre,gunAxis).normalized;
                Vector3 width=perp*ringRadius*(live?.049f:.032f);
                for (int k=1;k<=Links;k++)
                {
                    float v=(float)k/Links;
                    float zig=k==Links ? 0f : Mathf.Sin(f*9.39f+j*4.51f+k*2.507f)*.104f;
                    Vector3 next=Vector3.Lerp(centre,end,v)+perp*(ringRadius*zig);
                    int n=(j*Links+k)*4;
                    filaments[n]=start-width; filaments[n+1]=start+width;
                    filaments[n+2]=next-width; filaments[n+3]=next+width;
                    start=next;
                }
            }
            coilMesh.vertices=filaments;
            coilMesh.bounds=new Bounds(centre,Vector3.one*(ringRadius*2.5f));
        }
    }
}
