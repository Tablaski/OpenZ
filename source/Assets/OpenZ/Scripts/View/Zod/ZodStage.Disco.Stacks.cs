// OpenZ, GPL-3.0
using UnityEngine;

namespace OpenZ
{
    public sealed partial class ZodStage
    {
        Transform rackDisco;
        ConeBank woofers, midsBank;

        // A bank stays one draw mesh. Keep its outer suspension anchored and
        // move the dust caps along each cabinet's own axis, including tilted boxes.
        sealed class ConeBank
        {
            readonly System.Collections.Generic.List<Vector3> offsets = new System.Collections.Generic.List<Vector3>();
            Vector3[] rest, points;
            Mesh mesh;
            float last = -1f;
            public void StartDriver(DiscoMesh source,int rings,Vector3 centre,Quaternion rot,float width)
            {
                var axis=rot*Vector3.forward;
                var origin=source.origin+rot*(centre*width);
                for(int i=source.Count-10*(rings+1);i<source.Count;i++)
                {
                    var p=source.Vertex(i)-origin;
                    float r=Vector3.ProjectOnPlane(p,axis).magnitude/width;
                    float travel=1f-Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.101f,.308f,r));
                    offsets.Add(axis*(width*travel));
                }
            }
            public void Bind(Transform t)
            {
                mesh=t.GetComponent<MeshFilter>().sharedMesh;
                mesh.MarkDynamic();
                rest=mesh.vertices;
                points=new Vector3[rest.Length];
                var b=mesh.bounds; b.Expand(.74f); mesh.bounds=b;
                Debug.Assert(rest.Length==offsets.Count);
            }
            public void Drive(float d)
            {
                if(Mathf.Abs(last-d)<.00015f)return;
                last=d;
                for(int i=0;i<points.Length;i++)points[i]=rest[i]+offsets[i]*d;
                mesh.SetVertices(points,0,points.Length,UnityEngine.Rendering.MeshUpdateFlags.DontRecalculateBounds);
                mesh.RecalculateNormals(UnityEngine.Rendering.MeshUpdateFlags.DontRecalculateBounds);
            }
        }
        Material discoCone,discoCap,discoLED;
        Light discoLeft,discoRight;

        void SoundSystem()
        {
            rackDisco=DiscoNode(discoSet,"Twin speaker walls");
            discoCone=DiscoLit(75,77,82,.29f,.08f);
            discoCap=DiscoLit(38,40,44,.64f,.35f);
            discoLED=DiscoGlow(237,117,41,new Color(1f,.33f,.065f),.7f);
            var rack=new DiscoMesh(this);
            var subs=new DiscoMesh(this);
            var mids=new DiscoMesh(this);
            woofers=new ConeBank(); midsBank=new ConeBank();
            var center=new Vector3(0,-.041f,0);
            void Cabinet(float x,float y,float z,float w,float yaw,float tilt=0,bool hat=false)
            {
                var place=new Vector3(x,y,z);
                var r=Quaternion.Euler(0,yaw,tilt);
                var wave=w>2.12f?subs:mids;
                rack.At(place,r,w);wave.At(place,r,w);
                rack.Block(discoInk,0,0,-.28f,1f,.994f,.546f,.032f);
                rack.Block(discoIron,0,0,-.043f,.99f,.993f,.07f,.035f);
                rack.Block(discoRubber,0,0,-.013f,.939f,.942f,.036f,.029f);
                rack.Block(discoTrim,.27f,.396f,.012f,.211f,.047f,.018f,.007f);
                for(int h=0;h<3;h++)rack.Block(discoAlloy,.21f+h*.063f,.396f,.023f,.042f,.023f,.008f);
                rack.Block(discoInk,-.20f,.395f,.016f,.326f,.058f,.02f);
                for(int h=0;h<5;h++)rack.Block(h>2?discoLED:discoGold,-.314f+.055f*h,.394f,.031f,.036f,.022f,.008f);
                for(int h=0;h<4;h++)
                {
                    float xx=h%2==0?.433f:-.433f,yy=h<2?.433f:-.433f;
                    rack.Dial(discoTrim,xx,yy,.005f,.023f,.012f,8);
                    rack.Dial(discoInk,xx,yy,.019f,.0095f,.003f,6);
                }
                int n=w>1.8f?40:26;
                rack.Ring(discoInk,center,.388f,.033f,.415f,.014f,n);
                rack.Ring(discoAlloy,center,.371f,.057f,.388f,.033f,n);
                rack.Ring(discoTrim,center,.352f,.056f,.371f,.057f,n);
                rack.Ring(discoInk,center,.346f,.029f,.352f,.056f,n);
                rack.Ring(discoRubber,center,.324f,.069f,.346f,.029f,n);
                rack.Ring(discoRubber,center,.299f,.043f,.324f,.069f,n);
                wave.Ring(discoCone,center,.131f,.011f,.308f,.048f,n);
                wave.Ring(discoIron,center,.116f,.018f,.131f,.011f,n);
                wave.Ring(discoCap,center,.081f,.056f,.116f,.018f,n);
                wave.Ring(discoCap,center,.03f,.074f,.081f,.056f,n);
                wave.Ring(discoCap,center,0,.076f,.03f,.074f,n);
                (wave==subs?woofers:midsBank).StartDriver(wave,n,center,r,w);
                if(!hat)return;
                rack.Block(discoTrim,0,.53f,-.27f,.38f,.072f,.32f,.014f);
                rack.Block(discoInk,0,.562f,-.23f,.31f,.032f,.30f,.007f);
                rack.Block(discoLED,0,.599f,-.23f,.112f,.084f,.12f,.027f);
            }
            // Stacked from the ground up. A pair of odd-sized cabinets in
            // each tier breaks up the reflected outline without floating gaps.
            foreach(float side in new [] {1f,-1f})
            {
                float j=side>0?0f:1f;
                void Stack(float x,float z,float w,int layers,float turn)
                {
                    for(int i=0;i<layers;i++)
                        Cabinet(x*side,(i+.5f)*w,z,w,-turn*side);
                }
                Stack(2.94f,-.70f,2.52f,1,1);
                Cabinet((2.64f+j*.52f)*side,3.407f,-.74f,1.78f,-side*4f);
                Cabinet((3.91f-j*2f)*side,2.84f,-.93f,.64f,side*7f);
                if(side<0f)Cabinet(2.90f*side,4.948f,-.94f,1.32f,-side*10f,0,true);
                Stack(5.85f,-.12f,3.13f,2,6);
                Cabinet((5.52f+j*.362f)*side,7.36f,.25f,2.21f,-side*11f,0,true);
                Cabinet((7f-2.21f*j)*side,6.588f,.097f,.66f,-side*9f);
                Stack(8.76f,.797f,2.477f,2,13);
                Cabinet(8.42f*side,5.818f,1.02f,1.74f,-side*21f);
                if(side>0)Cabinet(8.41f*side,7.241f,.84f,1.109f,-side*13f,0,true);
                Stack(11.57f,1.656f,2.885f,3,18);
                Cabinet(11.33f*side,9.731f,2.139f,2.17f,-side*24f,0,true);
            }
            rack.Finish(rackDisco,"Flight stacks · rims and bass ports");
            woofers.Bind(subs.Finish(rackDisco,"Low frequency drivers"));
            midsBank.Bind(mids.Finish(rackDisco,"Midrange drivers"));
        }

        // Fitted to the mono game master in seconds from the first note. Let
        // the off-beat fill and stop at 5.79 run independently of the tempo.
        const float DiscoBeat=60f/178f;
        static readonly float[] LowBeats={.055f,.399f,.733f,1.073f,1.407f,1.746f,2.080f,2.420f,2.754f,3.088f,3.427f,3.766f,4.116f,4.610f,5.453f,5.787f};
        static readonly float[] SnareBeats={.210f,.549f,.883f,1.227f,1.556f,1.891f,2.235f,2.564f,2.903f,3.238f,3.577f,3.916f,4.086f,4.245f,4.764f,4.929f,5.093f,5.263f,5.423f,5.767f};
        static float HitDisco(float t, float[] attacks, float decay)
        {
            float peak=0f;
            for(int i=0;i<attacks.Length;i++)
            {
                float u=t-attacks[i];
                if(u<-.04f) break;
                if(u>.56f)continue;
                float kick=Rise34(u,-.04f,0f)*Mathf.Exp(-Mathf.Max(0f,u-.012f)/decay);
                peak=Mathf.Max(peak,kick);
            }
            return peak;
        }

        void PlaySystem(float song,float thumb)
        {
            float v=Rise34(song,.172f,.262f);
            playDisco.localPosition=PlayMark-Vector3.up*(.020f*thumb);
            vumeterDisco.gameObject.SetActive(song>=-.28f);
            float reel=-Mathf.Max(0,song+.31f)*250f;
            tapeSpools[0].localRotation=Quaternion.Euler(0,0,reel);
            tapeSpools[1].localRotation=Quaternion.Euler(0,0,reel*.73f);
            float bass=v*HitDisco(song,LowBeats,.079f);
            float hit=v*HitDisco(song,SnareBeats,.061f);
            float gain=OzMotion.Reduced ? .27f : 1f;
            woofers.Drive((bass*.086f-.0095f*hit)*gain);
            midsBank.Drive((hit*.063f+.018f*bass)*gain);
            discoLED.SetVector("_EmissionColor",(Vector4)(new Color(1f,.19f,.021f)*(.27f+(2.6f*hit+2.1f*bass)*gain)));
            discoCone.SetColor("_BaseColor",Color.Lerp(new Color32(68,70,76,255),new Color32(107,107,112,255),gain*bass));
            bass*=gain; hit*=gain;
            discoLeft.intensity=74f+81f*bass+36f*hit;
            discoRight.intensity=78f+39f*bass+92f*hit;
        }
    }
}
