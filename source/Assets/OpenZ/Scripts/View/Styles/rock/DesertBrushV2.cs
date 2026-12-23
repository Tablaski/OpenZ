using System.Collections.Generic;
using UnityEngine;

namespace OpenZ
{
    // Desert Style V2. One spring per plant, no per-plant
    // scene objects and no collision layer. Movement comes from drawn units.
    [DefaultExecutionOrder(260)]
    public sealed class DesertBrushV2 : MonoBehaviour
    {
        sealed class Stem
        {
            public Vector3 p;
            public float size, frequency, softness;
            public bool bank;
            public Vector2 bend, rate, target;
        }

        static DesertBrushV2 live;
        readonly List<Stem> stems = new List<Stem>();
        readonly Dictionary<Vector2Int,List<int>> grid = new Dictionary<Vector2Int,List<int>>();
        Color32[] pixels;
        Texture2D texture;
        Material brush;
        const int Row = 128;
        static readonly Color32 Still = new Color32(128,128,0,255);

                                                                             
        public static int SiteCount => live ? live.stems.Count : 0;
        public static Vector3 GetSite(int id) => live.stems[id].p;
        public static bool IsBank(int id) => live.stems[id].bank;
        public static float GetSize(int id) => live.stems[id].size;
        public static Vector3 LastContact { get; private set; }
        public static float LastMagnitude { get; private set; }
        public static float PeakMagnitude { get; private set; }
        public static float FrameMagnitude { get; private set; }

        static Vector2Int Cell(Vector3 p) => new Vector2Int(Mathf.FloorToInt(p.x*.25f),Mathf.FloorToInt(p.z*.25f));

        internal int Register(Vector3 p, float size, bool bank, bool reed)
        {
            var key = Cell(p);
            if (!grid.TryGetValue(key,out var bin)) grid[key]=bin=new List<int>(8);
            int i=stems.Count;
            bin.Add(i);
            float variation=.92f+.17f*Mathf.Repeat(p.x*3.1f+p.z*2.9f,1f);
            stems.Add(new Stem { p=p, size=size, bank=bank,
                frequency=(reed?19f:15.6f)*variation,
                softness=reed ? .88f:bank ? .71f:.65f });
            return i+1;  // 0 is reserved for fixed gravel.
        }

        internal Material Seal()
        {
            live=this;
            LastContact=Vector3.zero;
            LastMagnitude=PeakMagnitude=FrameMagnitude=0f;
            int rows=1+stems.Count/Row;
            pixels=new Color32[Row*rows];
            for(int i=0;i<pixels.Length;i++) pixels[i]=Still;
            texture=new Texture2D(Row,rows,TextureFormat.RGBA32,false,true)
            {
                name="Desert plant offsets",filterMode=FilterMode.Point,
                wrapMode=TextureWrapMode.Clamp,hideFlags=HideFlags.DontSave
            };
            texture.SetPixels32(pixels); texture.Apply(false,false);
            var shader=Resources.Load<Shader>("DesertBrushV2");
            if(!shader || !shader.isSupported) throw new System.InvalidOperationException("DesertBrushV2 shader missing");
            brush=new Material(shader) {name="Desert sage and rushes",hideFlags=HideFlags.DontSave};
            brush.SetTexture("_BendV2",texture);
            int banks=0;
            foreach(var s in stems) if(s.bank) banks++;
            Debug.Log($"[DesertBrushV2] rendered sites {stems.Count}, bank plants {banks}, motion data {pixels.Length*4} bytes");
            return brush;
        }

        void Contacts(ZGame game)
        {
            var views=game.LiveViewValues;
            for(int n=0;n<views.Count;n++)
            {
                var view=views[n];
                if(!view || !view.isActiveAndEnabled) continue;
                var obj=view.Obj;
                if(obj==null || !obj.IsMobile || obj.Destroyed || !obj.IsMoving) continue;
                var v=obj.IsGeneralBike ? new Vector2((float)obj.BikeStepX,-(float)obj.BikeStepY)
                                          : new Vector2(obj.Dx,-obj.Dy);
                float speed=v.magnitude;
                if(speed<.01f) continue;
                v/=speed;
                Vector3 p=view.transform.position;
                var c=Cell(p);
                float radius=obj.IsRobot ? .68f:obj.IsGeneralBike ? .91f:Mathf.Clamp(obj.WidthPix*.047f,1.04f,1.79f);
                float mass=obj.IsRobot ? .85f:1.04f;
                for(int z=c.y-1;z<=c.y+1;z++)
                for(int x=c.x-1;x<=c.x+1;x++)
                {
                    if(!grid.TryGetValue(new Vector2Int(x,z),out var bin)) continue;
                    for(int i=0;i<bin.Count;i++)
                    {
                        var s=stems[bin[i]];
                        // Ignore the bank below a bridge or the crown of a cliff.
                        if(Mathf.Abs(s.p.y-p.y)>1.16f) continue;
                        var r=new Vector2(s.p.x-p.x,s.p.z-p.z);
                        float reach=radius+.44f*s.size;
                        if(r.sqrMagnitude>=reach*reach) continue;
                        float t=1f-r.magnitude/reach;
                        float k=Mathf.SmoothStep(0f,1f,Mathf.Min(1f,1.33f*t))*mass;
                        var side=r-v*Vector2.Dot(r,v);
                        Vector2 push=(.68f*v+1.93f*side/reach).normalized*(s.softness*k);
                        if(push.sqrMagnitude>s.target.sqrMagnitude) s.target=push;
                    }
                }
            }
        }

        void LateUpdate()
        {
            var game=ZGame.I;
            if(!game || !texture || game.paused || Time.deltaTime<=0f) return;
            Contacts(game);
            float dt=Mathf.Min(.06f,Time.deltaTime);
            int steps=Mathf.CeilToInt(dt*90f);
            float h=dt/steps;
            float peak=0f;
            Vector3 position=Vector3.zero;
            bool dirty=false;
            for(int i=0;i<stems.Count;i++)
            {
                Stem s=stems[i];
                if(s.target.sqrMagnitude+s.bend.sqrMagnitude+s.rate.sqrMagnitude==0f) continue;
                float w=s.frequency;
                for(int j=0;j<steps;j++)
                {
                    // A quick brush outwards and a small underdamped recovery.
                    s.rate+=((s.target-s.bend)*w-s.rate*.88f)*(w*h);
                    s.bend+=s.rate*h;
                }
                if(s.target.sqrMagnitude==0f && s.bend.sqrMagnitude<.000015f && s.rate.sqrMagnitude<.0026f)
                    s.bend=s.rate=Vector2.zero;
                s.target=Vector2.zero;
                float magnitude=s.bend.magnitude*s.size;
                if(magnitude>peak) {peak=magnitude;position=s.p;}
                var enc=new Color32((byte)Mathf.Clamp(Mathf.RoundToInt(s.bend.x*115f)+128,0,255),
                                    (byte)Mathf.Clamp(Mathf.RoundToInt(s.bend.y*115f)+128,0,255),0,255);
                if(pixels[i+1].r==enc.r && pixels[i+1].g==enc.g) continue;
                pixels[i+1]=enc;
                dirty=true;
            }
            FrameMagnitude=peak;
            if(peak>.025f)
            {
                LastContact=position;LastMagnitude=peak;
                PeakMagnitude=Mathf.Max(PeakMagnitude,peak);
            }
            if(dirty) { texture.SetPixels32(pixels); texture.Apply(false,false); }
        }

        void OnDestroy()
        {
            if(live==this) live=null;
            if(texture) Destroy(texture);
            if(brush) Destroy(brush);
            foreach(var filter in GetComponentsInChildren<MeshFilter>(true))
                if(filter.sharedMesh && filter.sharedMesh.name=="V2 alluvium") Destroy(filter.sharedMesh);
        }
    }
}
