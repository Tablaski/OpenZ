// OpenZ, GPL-3.0
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace OpenZ
{
    public sealed partial class OzEvilStage
    {
        Quaternion shadePalm34;
        Transform parasol34;
        SkinnedMeshRenderer body34;
        Mesh silhouette34;
        Renderer shadow34;
        readonly List<Vector3> corners34 = new List<Vector3>();
        Vector3[] normals34;

        void FieldSet34()
        {
            // ResetSidekick has just returned this fixed-finger glove to bind pose.
            shadePalm34=Quaternion.Inverse(Quaternion.LookRotation(sk.Rig.Right,Vector3.up))*sk.Rig.HandR.rotation;
            cam.backgroundColor = new Color(.715f,.82f,.90f);
            var sand = Lit(new Color32(246,236,227,255), .14f, 0f);
            sand.SetTexture("_BaseMap", art34.Sand());
            sand.SetTextureScale("_BaseMap", new Vector2(6f,6f));
            var ground = Quad("Wind-rippled sand",Vector3.zero,new Vector2(34f,34f),sand,0f);
            ground.transform.localRotation = Quaternion.Euler(90f,0f,0f);
            key = AddLight("Afternoon sun",LightType.Spot,new Vector3(-3.9f,6.1f,2.4f),
                new Vector3(.35f,.48f,-.5f),new Color(1f,.908f,.78f),83f,19f,94f);
            key.innerSpotAngle = 67f;
            fill = AddLight("Sky",LightType.Point,new Vector3(1.7f,3.8f,2.8f),
                Vector3.zero,new Color(.61f,.75f,1f),15f,8.4f);
            rim = AddLight("Sand reflection",LightType.Spot,new Vector3(1.92f,3.73f,-2.61f),
                new Vector3(.27f,1.25f,0),new Color(1f,.64f,.37f),52f,10f,71f);
            AddLight("Face bounce",LightType.Point,new Vector3(-.25f,1.31f,1.93f),
                Vector3.zero,new Color(1f,.84f,.62f),3.7f,5.6f);
            AddLight("Distant sun",LightType.Spot,new Vector3(.21f,5.33f,-1.62f),
                new Vector3(.24f,1.53f,-7f),new Color(1f,.83f,.68f),42f,18f,129f);
            FieldFort34();
            var face=AddLight("Under the brim",LightType.Spot,new Vector3(.66f,1.26f,1.77f),
                EZ3+new Vector3(.08f,2.067f,.05f),new Color(.92f,.97f,1f),18f,4.7f,44f);
            face.innerSpotAngle=27f;
            var edge=AddLight("Hat edge",LightType.Spot,new Vector3(-1.6f,3.54f,-1.69f),
                EZ3+new Vector3(0f,1.915f,.0f),new Color(1f,.87f,.62f),33f,6f,64f);
            edge.innerSpotAngle=28f;
            var rock = new[] {
                Lit(new Color32(153,76,45,255), .14f,0f),
                Lit(new Color32(192,97,54,255), .17f,0f),
                Lit(new Color32(220,137,78,255), .13f,0f),
                Lit(new Color32(233,163,98,255), .10f,0f)
            };
            for(int i=-5;i<=5;i++)
            {
                float h = 2.95f + .72f*Mathf.Sin(2.31f*i+.84f) + .43f*Mathf.Cos(1.1f*i);
                Butte34(rock,new Vector3(i*2.47f,-.10f,-12.31f-.86f*Mathf.Cos(i)),h,1.91f,i+6);
            }
            Butte34(rock,new Vector3(-5.77f,-.07f,-5.47f),1.83f,1.63f,33);
            Butte34(rock,new Vector3(6.01f,-.07f,-6.94f),2.06f,1.51f,55);
            Plant34("PalmA",-5.89f,-1.58f,3.47f,41f);
            Plant34("PalmB",5.48f,-3.98f,3.40f,-32f);
            Plant34("CactusA",4.26f,-3.06f,1.29f,-17f);
            Plant34("CactusB",-4.19f,-3.21f,1.03f,29f);
            Plant34("CactusB",-3.73f,-1.47f,1.20f,-37f);
            Plant34("Shrub",-1.72f,-1.92f,.27f,34f);
            Plant34("Shrub",3.44f,-1.72f,.33f,30f);
            Plant34("Shrub",4.81f,.25f,.31f,-17f);
            Plant34("Shrub",-1.90f,1.60f,.36f,31f);
            Plant34("StoneC",1.94f,-2.01f,.34f,82f);
            Plant34("StoneA",-1.64f,-1.77f,.43f,39f);
            Plant34("StoneB",-1.32f,-1.69f,.18f,6f);
            var rng = new System.Random(1471);
            for (int i=0;i<105;i++)
            {
                float x=(float)rng.NextDouble()*9.7f-4.47f,z=2.11f-7.7f*(float)rng.NextDouble();
                if (Mathf.Abs(x)<1.9f && Mathf.Abs(z)<1.38f) continue;
                float r=.012f+.040f*(float)rng.NextDouble();
                KitBox(new Vector3(x,.26f*r,z),new Vector3(1.4f*r,.74f*r,r),rock[i%4],0f,
                    Quaternion.Euler(7f*i%23,73f*i%360,9f*i%18));
            }
            FlushKit();
            Umbrella34();
            foreach (var r in sk.Go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (r.sharedMesh && (!body34 || r.sharedMesh.vertexCount > body34.sharedMesh.vertexCount)) body34=r;
            if (body34)
            {
                silhouette34 = new Mesh { name="BS-01 | escaping shade",hideFlags=HideFlags.DontSave };
                silhouette34.MarkDynamic();
                kitMeshes.Add(silhouette34);
                var shadow = Station("Shadow looking for shade",Vector3.zero);
                shadow.gameObject.AddComponent<MeshFilter>().sharedMesh = silhouette34;
                shadow.gameObject.AddComponent<MeshRenderer>();
                var brown = Lit(new Color32(109,74,52,255),.04f,0f);
                brown.SetFloat("_Cull",0f);
                shadow34 = Dress(shadow.gameObject,brown,false);
                var slots = new Material[body34.sharedMesh.subMeshCount];
                for(int i=0;i<slots.Length;i++)slots[i]=brown;
                shadow34.sharedMaterials = slots;
            }
        }

        // Dress the reporting area at the gate with the actual current map fort.
        // Its runtime team mask, gate and turret sections remain recognisable
        // without cloning any gate, combat, AI, light or collision components.
        void FieldFort34()
        {
            Transform model = null;
            var game = ZGame.I;
            if (game && game.World != null)
            {
                foreach (var o in game.World.Objects)
                {
                    if (!o.IsFort || o.Destroyed ||
                        !game.StaticViews.TryGetValue(o.Id,out var fort) || !fort) continue;
                    var m=fort.transform.Find("Model");
                    if (!m || !m.Find("FortBase")) continue;
                    model=m;
                    if (o.Owner == Team.Blue) break;
                }
            }
            if (!model)
            {
                // In isolated preview the stage can come up before BindViews.
                foreach (var mf in FindObjectsByType<MeshFilter>(FindObjectsInactive.Include,FindObjectsSortMode.None))
                {
                    if (mf.name!="FortBase" || !mf.sharedMesh || !mf.transform.parent ||
                        mf.transform.IsChildOf(transform)) continue;
                    model=mf.transform.parent;
                    break;
                }
            }
            if (!model || !model.Find("FortBase").TryGetComponent<MeshFilter>(out var main) || !main.sharedMesh)
            {
                Debug.LogWarning("[Blue34] No campaign fort available");
                return;
            }
            var bounds = main.sharedMesh.bounds;
            float size=6.48f/Mathf.Max(.001f,bounds.size.x);
            var basePlane=new Vector3(-bounds.center.x,-bounds.min.y,-bounds.center.z);
            var castle=Station("Blue command post",new Vector3(.26f,-.062f,-6.76f),-7f);
            castle.localScale=Vector3.one*size;
            var block = new MaterialPropertyBlock();
            int parts=0;
            void Copy(Transform part,Transform owner,bool root)
            {
                if (!root && !part.name.StartsWith("Fort",System.StringComparison.Ordinal)
                    && !part.name.StartsWith("gate_",System.StringComparison.Ordinal)) return;
                var section=new GameObject(part.name).transform;
                section.SetParent(owner,false);
                section.localScale=root?Vector3.one:part.localScale;
                section.SetLocalPositionAndRotation(root?basePlane:part.localPosition,root?Quaternion.identity:part.localRotation);
                if (part.TryGetComponent<MeshFilter>(out var source) && source.sharedMesh &&
                    part.TryGetComponent<MeshRenderer>(out var live))
                {
                    section.gameObject.AddComponent<MeshFilter>().sharedMesh=source.sharedMesh;
                    var copy=section.gameObject.AddComponent<MeshRenderer>();
                    var materials=live.sharedMaterials;
                    copy.sharedMaterials=materials;
                    copy.shadowCastingMode=ShadowCastingMode.Off;
                    for (int i=0;i<materials.Length;i++)
                    {
                        live.GetPropertyBlock(block,i);
                        block.SetColor("_TeamColor",TeamColors.Blue.linear);
                        copy.SetPropertyBlock(block,i);
                    }
                    parts++;
                }
                foreach (Transform child in part) Copy(child,section,false);
            }
            Copy(model,castle,true);
            // Keep the team mark legible in the shallow-focus head shots.
            // Size the raised enamel lintel from the live gate lamp spacing.
            var lampL=model.Find("gate_lamp_lens_L");
            var lampR=model.Find("gate_lamp_lens_R");
            if(lampL && lampR)
            {
                Vector3 a=basePlane+model.InverseTransformPoint(lampL.position);
                Vector3 b=basePlane+model.InverseTransformPoint(lampR.position);
                float span=Vector3.Distance(a,b);
                var plate=(a+b)*.5f+new Vector3(0,.176f*span,.016f*span);
                var bluePaint=Lit(new Color32(27,69,152,255),.219f,.173f);
                var ivory=Lit(new Color32(228,231,236,255),.24f,.08f);
                var border=Lit(new Color32(60,73,91,255),.24f,.47f);
                Shape34("Enamel frame",PrimitiveType.Cube,castle,plate-Vector3.forward*.042f*span,
                    new Vector3(1.151f,.295f,.133f)*span,border,false);
                Shape34("Blue command stripe",PrimitiveType.Cube,castle,plate+Vector3.forward*.023f*span,
                    new Vector3(1.114f,.267f,.054f)*span,bluePaint,false);
                for(int s=-1;s<=1;s+=2)
                {
                    float d=s*.088f;
                    for(int i=-1;i<=1;i+=2)
                    {
                        var local=plate+span*new Vector3(d,.047f*i,.052f+.002f*s);
                        var bar=Shape34("Rank mark",PrimitiveType.Cube,castle,local,
                            new Vector3(.191f,.036f,.009f)*span,ivory,false);
                        bar.localRotation=Quaternion.Euler(0,0,-s*19f);
                    }
                }
            }
#if UNITY_EDITOR
            Debug.Log($"[Blue34] Blue field gate {model.parent?.name}, {parts} visual sections, {bounds.size*size}");
#endif
        }

        // Copy intact visible parts only. Importing the complete prefab would also
        // start damage, movement and collision components inside the comms set.
        void Plant34(string name,float x,float z,float height,float yaw)
        {
            var model=Resources.Load<GameObject>("OpenZ/DetailsV2/DV2_SD1_"+name);
            if (!model) return;
            var at=Station(name,new Vector3(x,0f,z),yaw);
            bool measured=false;
            Bounds total=default;
            foreach(var mf in model.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!mf.sharedMesh || !mf.TryGetComponent<MeshRenderer>(out var original)) continue;
                if (!mf.name.StartsWith("BODY_") && !mf.name.StartsWith("LOOSE_")) continue;
                var copy=new GameObject(mf.name);
                var tr=copy.transform;
                tr.SetParent(at,false);
                tr.localPosition=model.transform.InverseTransformPoint(mf.transform.position);
                tr.localRotation=Quaternion.Inverse(model.transform.rotation)*mf.transform.rotation;
                tr.localScale=mf.transform.lossyScale;
                copy.AddComponent<MeshFilter>().sharedMesh=mf.sharedMesh;
                var r=copy.AddComponent<MeshRenderer>();
                r.sharedMaterials=original.sharedMaterials;
                r.shadowCastingMode=ShadowCastingMode.Off;
                if (!measured) { total=r.bounds; measured=true; } else total.Encapsulate(r.bounds);
            }
            if (!measured || total.size.y<=.01f) { Destroy(at.gameObject); return; }
            float scale=height/total.size.y;
            float lift=at.position.y-total.min.y;
            at.localScale=Vector3.one*scale;
            at.localPosition+=Vector3.up*(lift*scale-.015f);
        }

        void Butte34(Material[] rock,Vector3 position,float h,float r,int seed)
        {
            var go=Station("Sandstone",position,13f*seed);
            const int n=9;
            float[] levels={0f,.19f,.44f,.53f,.78f,.84f,.965f,1f};
            float[] radii={1.16f,1.03f,.96f,.994f,.89f,.92f,.86f,.779f};
            int[] layer={0,1,2,1,2,1,3};
            var vs=new List<Vector3>();
            var faces=new[]{new List<int>(),new List<int>(),new List<int>(),new List<int>()};
            Vector3 Corner(int ring,int j)
            {
                float a=j*Mathf.PI*2/n;
                float t=levels[ring];
                float size=r*radii[ring]*(1f+.092f*Mathf.Sin(seed+4f*a));
                return new Vector3(Mathf.Cos(a)*size+.12f*t*t,
                    h*(t+.022f*Mathf.Sin(2f*a+.42f*ring+seed)),Mathf.Sin(a)*size*.87f);
            }
            for(int j=0;j<n;j++)
            {
                for(int k=0;k<layer.Length;k++)
                {
                    int i=vs.Count;
                    vs.Add(Corner(k,j));vs.Add(Corner(k+1,j));
                    vs.Add(Corner(k+1,j+1));vs.Add(Corner(k,j+1));
                    faces[layer[k]].AddRange(new[]{i,i+1,i+2,i,i+2,i+3});
                }
                int t=vs.Count;
                vs.Add(Corner(levels.Length-1,j+1));vs.Add(Corner(levels.Length-1,j));vs.Add(Vector3.up*h);
                faces[3].AddRange(new[]{t,t+1,t+2});
            }
            MultiPart34(go,vs,faces,rock);
        }

        void MultiPart34(Transform anchor,List<Vector3> vs,List<int>[] faces,Material[] mats)
        {
            var m=new Mesh {name=anchor.name,hideFlags=HideFlags.DontSave};
            kitMeshes.Add(m);
            m.SetVertices(vs);m.subMeshCount=faces.Length;
            for(int i=0;i<faces.Length;i++) m.SetTriangles(faces[i],i,false);
            m.RecalculateNormals();m.RecalculateBounds();
            anchor.gameObject.AddComponent<MeshFilter>().sharedMesh=m;
            var rd=anchor.gameObject.AddComponent<MeshRenderer>();
            rd.sharedMaterials=mats;
            rd.shadowCastingMode=ShadowCastingMode.Off;
        }

        void Umbrella34()
        {
            var ivory=Lit(new Color32(249,231,201,255),.16f,0f);
            var navy=Lit(new Color32(32,84,159,255),.22f,0f);
            var shade=Lit(new Color32(146,105,73,255),.04f,0f);
            ivory.SetFloat("_Cull",0f);navy.SetFloat("_Cull",0f);
            var foot=Station("Rest stop",new Vector3(3.02f,0f,.19f));
            foot.localScale=Vector3.one*.838f;
            Shape34("Canvas shade",PrimitiveType.Cylinder,foot,new Vector3(-.199f,.001f,.57f),
                new Vector3(2.29f,.0018f,1.93f),shade,false);
            Shape34("Foot",PrimitiveType.Cylinder,foot,new Vector3(0,.036f,0),new Vector3(.40f,.036f,.40f),ink);
            Shape34("Shaft",PrimitiveType.Cylinder,foot,new Vector3(0,.946f,0),new Vector3(.042f,.945f,.042f),alloy);
            parasol34=Station("Blue canvas",Vector3.zero);
            parasol34.SetParent(foot,false);parasol34.localPosition=Vector3.up*1.865f;
            var vs=new List<Vector3>();
            var tris=new[]{new List<int>(),new List<int>()};
            for (int i=0;i<12;i++)
            {
                Vector3 P(int j,int ring)
                {
                    float a=2f*Mathf.PI*j/12f;
                    float r=ring==0?0f:ring==1?.69f:ring==2?1.12f:1.123f;
                    return new Vector3(r*Mathf.Cos(a),ring==0?.115f:ring==1?-.039f:ring==2?-.234f:-.311f,r*Mathf.Sin(a));
                }
                int b=vs.Count;
                vs.Add(P(i,0));vs.Add(P(i+1,1));vs.Add(P(i,1));
                tris[i%2].AddRange(new[]{b,b+1,b+2});
                for (int k=1;k<3;k++)
                {
                    b=vs.Count;
                    vs.Add(P(i,k));vs.Add(P(i+1,k));vs.Add(P(i+1,k+1));vs.Add(P(i,k+1));
                    tris[i%2].AddRange(new[]{b,b+1,b+2,b,b+2,b+3});
                }
            }
            MultiPart34(parasol34,vs,tris,new[]{ivory,navy});
            Shape34("Finial",PrimitiveType.Sphere,parasol34,new Vector3(0,.121f,0),Vector3.one*.092f,brass);
        }

        // Only the upper part of the projected silhouette reaches the parasol.
        // The feet never lose contact. The two legs and both hands are the
        // actual posed character mesh, with a swept direction above the ankles.
        void ProjectShadow34(float t)
        {
            if (!body34 || !shadow34) return;
            // Do not pay for a CPU skin while the floor is out of frame.
            bool visible=t>=Cue34(1)-.21f && t<Cue34(2)-.17f || t>=Cue34(3)-.17f;
            if (shadow34.enabled != visible) shadow34.enabled=visible;
            if (!visible) return;
            if (groundings.TryGetValue(sk,out var g) && g.Cast) g.Cast.enabled=false;
            float a=Cue34(1);
            float run=Beat34(t,a+.24f,a+1.54f,Cue34(3)+.19f,Cue34(3)+.68f);
            float hurry=Beat34(t,a+.48f,a+1.26f,a+1.32f,a+1.68f);
            float angle=Mathf.Lerp(.57f,1.40f,run)+.14f*hurry;
            float arm=Mathf.Lerp(.91f,1.51f,run)+.15f*hurry;
            var move=new Vector3(Mathf.Sin(angle),0f,Mathf.Cos(angle))*arm;
            var inv=transform.worldToLocalMatrix*body34.localToWorldMatrix;
            body34.BakeMesh(silhouette34,false);
            silhouette34.GetVertices(corners34);
            if (normals34==null || normals34.Length!=corners34.Count)
            {
                normals34=new Vector3[corners34.Count];
                for(int i=0;i<normals34.Length;i++) normals34[i]=Vector3.up;
            }
            for(int i=0;i<corners34.Count;i++)
            {
                var p=inv.MultiplyPoint3x4(corners34[i]);
                p+=move*Mathf.Max(0,p.y-.016f);
                p.y=.006f;
                corners34[i]=p;
            }
            silhouette34.SetVertices(corners34);
            silhouette34.normals=normals34;
            silhouette34.RecalculateBounds();
        }
    }
}
