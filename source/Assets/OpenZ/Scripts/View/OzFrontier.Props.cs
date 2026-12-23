using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;

namespace OpenZ
{
    public sealed partial class OzFrontier
    {
        // Fit a source object from its authored world bounds. Some of these are parts
        // laid out on a modelling grid. Their original pivot need not be near the mesh.
        readonly Dictionary<(Material,int,int,bool),Cluster> groves=new Dictionary<(Material,int,int,bool),Cluster>();
        readonly List<Vector3> anchors=new List<Vector3>();
        void Model(string key,Vector3 foot,float dimension,float yaw=0,bool shade=true,bool byHeight=false,Transform slot=null)
        {
            if(key=="berries" && OnWallSkirt(foot))return;
            var m=kit[key];
            bool incidental=!slot&&BeginBrush(key,foot,dimension);
            if(!slot && !wall && dimension<15)
            {
                bool full=key=="hut"||key=="igloo"||key=="idol"||key.StartsWith("cargo");
                GroundShade(foot,full?dimension*.73f:Clamp(dimension*.308f,.42f,2.1f),full?.86f:.54f);
            }
            var size=m.bounds.size;
            float k=dimension/Max(.01f,byHeight?size.y:Max(Max(size.x,size.y),size.z));
            if(!slot && winter && (key=="massifA" || key=="massifB" || key=="blueIce" || key=="ridge"))
            {
                // Use the real mesh height. Asset catalogue dimensions are
                // measured on the longest axis, which can be horizontal.
                float h=size.y*k;
                float r=.5f*k*Sqrt(size.x*size.x+size.z*size.z);
                float safe=lookout.Fit(foot,r,h);
                if(h>safe) k*=safe/h;
                if(!wall && (key=="massifA" || key=="massifB"))
                {
                    float spread=Clamp(Max(size.x,size.z)*k*.5f,19f,53f);
                    iceFeet.Add(new Vector4(foot.x,foot.z,1f/(spread*spread),Smooth(2,12,foot.y+size.y*k)));
                }
            }
            if(port && !slot && dimension>=13 && size.y*k>4.5f)
            {
                float sy=size.y*k;
                k*=lookout.Works(foot,Max(size.x,size.z)*k*.5f,sy)/sy;
            }
            var face=Quaternion.Euler(0,yaw,0);
            var position=foot+face*(m.offset*k);
            var q=face*m.rotation;
            var scale=m.factor*k;
            if(incidental)
            {
                owner.height=size.y*k;
                if(owner.height>=1.97f && (key=="pineA" || key=="pineB" || key=="small" || key=="mangrove" ||
                    key=="banana" || key=="fan" || key=="clump"))
                    owner.crown=new LooseCrown{mesh=m.mesh,mats=m.materials,origin=position,rotation=q,scale=scale};
            }
            if(!slot && m.mesh.isReadable && m.mesh.subMeshCount==1 && m.materials.Length==1 && dimension<=22)
            {
                var cell=(m.materials[0],FloorToInt(foot.x/54),FloorToInt(foot.z/54),shade);
                if(!groves.TryGetValue(cell,out var group))groves[cell]=group=new Cluster();
                int n=(int)m.mesh.GetIndexCount(0);
                if(owner!=null)group.spans.Add((owner,group.nextIndex,n));
                group.nextIndex+=n;
                group.draws.Add(new CombineInstance{mesh=m.mesh,transform=Matrix4x4.TRS(position,q,scale)});
                if(incidental)EndSite();
                return;
            }
            ShowModel(slot,key,m.mesh,m.materials,position,q,scale,shade);
            if(incidental)EndSite();
        }
        void ShowModel(Transform parent,string label,Mesh mesh,Material[] mats,Vector3 position,Quaternion orient,Vector3 size,bool shade)
        {
            var g=new GameObject(label){hideFlags=HideFlags.DontSave};
            owner?.Include(g);
            var t=g.transform;
            t.SetParent(scenery.transform,false);
            t.SetPositionAndRotation(position,orient);t.localScale=size;
            if(parent) t.SetParent(parent,true);
            g.AddComponent<MeshFilter>().sharedMesh=mesh;
            var mr=g.AddComponent<MeshRenderer>();mr.sharedMaterials=mats;
            mr.shadowCastingMode=shade?ShadowCastingMode.On:ShadowCastingMode.Off;
            mr.lightProbeUsage=LightProbeUsage.Off;mr.reflectionProbeUsage=ReflectionProbeUsage.Off;
            mr.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
            Draws+=mesh.subMeshCount;VertexCount+=mesh.vertexCount;
            for(int j=0;j<mesh.subMeshCount;j++)Tris+=(int)mesh.GetIndexCount(j)/3;
        }
        void PlaceGroups()
        {
            foreach(var pair in groves)
            {
                var (mat,x,z,shade)=pair.Key;
                string tag=$"{mat.name} {x} {z}";
                var batch=Own(new Mesh{name=tag,indexFormat=IndexFormat.UInt32});
                var group=pair.Value;
                batch.CombineMeshes(group.draws.ToArray(),true,true);
                if(group.nextIndex!=(int)batch.GetIndexCount(0))throw new System.IO.InvalidDataException("Grove indices "+tag);
                foreach(var span in group.spans)span.site.cuts.Add((batch,span.start,span.n));
                if(!Measure&&group.spans.Count==0)batch.UploadMeshData(true);
                ShowModel(null,tag,batch,new[]{mat},Vector3.zero,Quaternion.identity,Vector3.one,shade);
            }
            groves.Clear();
        }
        bool ClearNear(Vector3 p,float spacing)
        {
            foreach(var q in anchors)
                if((q.x-p.x)*(q.x-p.x)+(q.z-p.z)*(q.z-p.z)<spacing*spacing)return false;
            anchors.Add(p);
            return true;
        }
        void SkinWall()
        {
            // V2 keeps the original meshes, deformable ice, snow physics, bridge logic,
            // fort sockets, lake bathymetry and the full V1 scene file.
            foreach(var root in gameObject.scene.GetRootGameObjects())
            {
                if(root.name!="Environment")continue;
                oldGround=root.transform.Find("COL_Terrain").GetComponent<Collider>();
                // Let the original snow material keep the live ford mask, trenches,
                // S16 bank, shore clipping and the existing sleeve outside the map.
                Shader.SetGlobalTexture("_OzWallRoad",route);
                Shader.SetGlobalTexture("_OzWallCliffs",delta);
                Shader.SetGlobalTexture("_OzWallGrit",grain);
                Shader.SetGlobalTexture("_OzWallWeather",noise);
                Shader.SetGlobalTexture("_OzWallStone",strata);
                OuterDrift();
                Shader.SetGlobalFloat("_OzWallSurface",1);
                break;
            }
            if(!oldGround)throw new System.InvalidOperationException("V1 Wall surface missing");
        }
        readonly Dictionary<int,Material> capMaterial = new Dictionary<int,Material>();
        Material Summit(MeshRenderer mr)
        {
            if(!winter)return stone;
            var mf=mr.GetComponent<MeshFilter>();
            if(!mf||!mf.sharedMesh)return stone;
            int k=RoundToInt(mf.sharedMesh.bounds.max.y*10);
            if(!capMaterial.TryGetValue(k,out var m))
            {
                m=Own(new Material(stone){name=level+" ledge "+k});
                m.SetFloat("_Ceiling",.1f*k);
                capMaterial[k]=m;
            }
            return m;
        }
        void DressColumns()
        {
            var gravel=new Batch();
            var outgrowth=new Batch();
            var active=FindObjectsByType<RockPillar>(FindObjectsInactive.Include,FindObjectsSortMode.None);
            var bank=new Dictionary<Vector2Int,Bounds>();
            Vector2Int Key(Vector3 q)=>new Vector2Int(FloorToInt(q.x*.5f),FloorToInt(q.z*.5f));
            if(winter)
            {
                foreach(var rock in active)
                {
                    if(rock.gameObject.scene!=gameObject.scene||!rock.pillar||!rock.pillar.activeSelf)continue;
                    var rr=rock.pillar.GetComponent<MeshRenderer>();
                    if(rr)bank[Key(rock.transform.position)]=rr.bounds;
                }
            }
            foreach(var p in active)
            {
                if(p.gameObject.scene!=gameObject.scene||!p.pillar)continue;
                foreach(var mr in p.GetComponentsInChildren<MeshRenderer>(true))
                    if(mr.gameObject==p.pillar||mr.gameObject==p.damaged||mr.gameObject==p.rubble) mr.sharedMaterial=Summit(mr);
                p.chunkMaterial=stone;
                var pos=p.transform.position;
                Seed(30+(int)pos.x*37-(int)pos.z*43);
                for(int k=0;k<(wall||id==14?8:4);k++)
                {
                    Vector3 q=pos+Axis(R()*tau)*R(.83f,1.56f);
                    if(Field(q.x,q.z)<.43f||Road(q.x,q.z))continue;
                    q=At(q.x,q.z,.022f);
                    Boulder(gravel,q,R(.073f,.32f),R(.084f,.41f),Tint(C(port?0x706154:winter?0x98969a:0x716648),R(.69f,1.23f)));
                }
                var rd=p.pillar.GetComponent<MeshRenderer>();
                if(!rd||!p.pillar.activeSelf)continue;
                Bounds box=rd.bounds;
                if(box.size.y<.85f||R()>.71f&&!winter)continue;
                var lid=box.center+Up(box.extents.y);
                // Everything hanging off a destructible tower follows its first damage state.
                if(winter)
                {
                    Joint(outgrowth,box,bank,Key(pos));
                    Cap(outgrowth,lid,box.extents);
                    if(R()<(id==12?.34f:.964f)) Fringe(outgrowth,lid,box.extents);
                }
                else if(tropical)
                    Curtain(outgrowth,lid,box.extents);
                else if(port&&R()<.32f)
                {
                    for(int i=0;i<5;i++)
                    {
                        var a=lid+Axis(R(0,tau))*R(.12f,.62f);
                        outgrowth.Rail(a-Up(.64f),a+Up(R(.11f,.86f))+Axis(R(0,tau))*.17f,.057f,.057f,C(0x714634));
                    }
                }
                var go=Flush(outgrowth,"Rim",winter?ice:tropical?leaf:trim,false);
                if(go)go.transform.SetParent(p.pillar.transform,true);
            }
            FlushScenery(gravel,"Talus",port?trim:cliff,false);
            if(wall)return;
            Transform spruces=null;
            if(id==9||id==11)
            {
                AutumnRoot=new GameObject("Winter woodland"){hideFlags=HideFlags.DontSave}.transform;
                AutumnRoot.SetParent(scenery.transform,false);
                spruces=new GameObject("T_Spruces"){hideFlags=HideFlags.DontSave}.transform;
                spruces.SetParent(AutumnRoot,false);
            }
            var freight=new Batch();Seed(52);
            foreach(var o in map.objects)
            {
                bool hut=o.kind=="map_item:hut";
                if(!hut&&!o.kind.StartsWith("map_item:map_object",System.StringComparison.Ordinal))continue;
                float x=o.x*2+1,z=-o.y*2-1;
                Vector3 p=At(x,z,.12f);
                // The explicitly felled trees are already linked through OzTreeFall.
                bool timber=!hut && (winter && (o.oid==7||o.oid==8) || tropical&&PerchSite(o.x,o.y));
                if(!timber)
                {
                    var item=new Site{foot=p,kind=o.kind,height=hut?(winter?2.16f:2.66f):tropical?3.14f:2.18f,
                        radius=hut?1.39f:port?1.53f:1.04f};
                    sites.Add((o.x,o.y,o.oid),item);LiveSites++;
                    if(hut)MarkShelter(item);
                    BeginSite(item);
                }
                if(port)
                {
                    if(hut)
                    {
                        var shelter=new Batch();
                        var ember=new Batch();
                        Shelter(shelter,ember,p);
                        Flush(shelter,"Lean-to",trim);Flush(ember,"Cookfire",lamp,false);
                    }
                    else if(o.oid==18)Model("tanks",p,3.8f,90);
                    else if(o.oid==19)Model("pipes",p,3.9f,R()<.5f?0:90);
                    else
                    {
                        bool lateral=R()<.5f;
                        int version=(o.x*17+o.y*31+o.oid)%5;
                        if(version==0||version==1)
                            Model(o.oid==16?"cargoA":"cargoB",p,version==0?4.18f:4.48f,(lateral?0:90)+((o.x+o.y)%2)*180);
                        else
                        {
                            LostFreight(freight,p,lateral,version);
                            Flush(freight,"Salvaged load",trim);
                        }
                    }
                }
                else if(winter)
                {
                    if(hut)
                    {
                        Igloo(p);
                    }
                    else if(id==12&&(o.oid==7||o.oid==8))continue; // staged together with the other thaw larches
                    else if(o.oid==7||o.oid==8)
                    {
                                                                                         
                                                                           
                        var key=o.oid==7?"small":"pineB";
                        float h=R(3.612f,5.64f),yaw=R(0,359);
                        GroundShade(p,Clamp(h*.308f,.42f,2.1f),.54f);
                        Model(key,p,h,yaw,true,true,spruces);
                        spruces.GetChild(spruces.childCount-1).name="canopy_"+o.x+"_"+o.y;
                    }
                    else Model(o.oid==9?"boulders":"drift",p,R(2.25f,3.21f),R(0,359));
                }
                else
                {
                    if(hut)Model("hut",p,3.21f,R(0,360));
                    else if(o.oid==22)
                    {
                        float spin=R(-30,60);
                        int carving=(o.x*11+o.y*7)%7;
                        bool drowned=id==15;
                        float dim=drowned?1.89f+carving*.162f:2.38f;
                        Model("idol",p-Up(drowned?.105f*(carving%3):0),dim,spin+(drowned?37f*carving:0));
                        if(drowned)
                        {
                            var q=p+Axis(carving*1.17f)*.677f;
                            if(!Road(q.x,q.z) && Field(q.x,q.z)>.22f)Model(carving%2==0?"fern":"bush",At(q.x,q.z,.099f),1.31f+.104f*carving,carving*101);
                        }
                    }
                    else if(o.oid==23)Model("fallen",p,3.51f,R(0,360));
                    else
                    {
                        float size=R(2.78f,4.52f),yaw=R(0,360);
                        if(!PerchSite(o.x,o.y))Model(o.oid==24?"fan":"clump",p,size,yaw);
                    }
                }
                EndSite();
                anchors.Add(p);
            }

        }
        // Derive approach fixtures from the bridge span. Never put a dressing mesh
        // on a movable or ruined deck.
        void Gates(System.Action<Vector3,Vector3,Vector3> install)
        {
            foreach(var o in map.objects)
            {
                if(!o.kind.StartsWith("building:bridge_",System.StringComparison.Ordinal))continue;
                bool across=o.kind=="building:bridge_horz";
                Vector3 dir=across?Vector3.right:Vector3.back;
                Vector3 right=across?Vector3.back:Vector3.right;
                Vector3 start=P(2*o.x,0,-2*o.y)+right*4;
                for(int end=0;end<2;end++)
                for(int side=-1;side<=1;side+=2)
                {
                    var q=start+right*(4.42f*side)+dir*(end==0?-.92f:2*(5+o.extra_links)+.92f);
                    if(Field(q.x,q.z,3)<.54f||Field(q.x,q.z,2)<.3f)continue;
                    install(At(q.x,q.z),dir*(end==0?1:-1),right*side);
                }
            }
        }
    }
}
