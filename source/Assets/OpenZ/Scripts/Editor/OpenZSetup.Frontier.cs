using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using OpenZ.Sim;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

namespace OpenZ.EditorTools
{
    public static partial class OpenZSetup
    {
        static void ConfigureRegion(OzFrontier world,string lv)
        {
            bool forest=OzFrontier.Grove(lv),port=lv==OzFrontier.Mayhem;
            world.level=lv;
            world.chart=RequireCaldera<TextAsset>($"Resources/OpenZ/Maps/{lv}_grid.json");
            world.basin=RequireCaldera<TextAsset>($"Resources/OpenZ/Maps/{lv}_basin.bytes");
            world.shader=RequireCaldera<Shader>("Shaders/Frontier.shader");
            world.skyShader=RequireCaldera<Shader>("Shaders/FrontierSky.shader");
            world.vapour=RequireCaldera<Shader>("Shaders/FrontierVapour.shader");
            Texture2D Tex(string name)=>RequireCaldera<Texture2D>("Textures/"+name+".png");
            world.grain=Tex("Detail/oz_ground_detail");
            world.breeze=Tex("WaterV4/T_WaterV4_Normal");
            world.noise=Tex(forest?"L16/Ground/L16_ground_noise":"WaterV4/T_WaterV4_Noise");
            var list=new List<OzFrontier.Prop>();
            var cache=new Dictionary<string,MeshFilter[]>();
            void Place(string key,string pack,string label=null)
            {
                if(!cache.TryGetValue(pack,out var nodes))
                {
                    var model=RequireCaldera<GameObject>("Models/"+pack+".fbx");
                    nodes=model.GetComponentsInChildren<MeshFilter>(true);
                    cache.Add(pack,nodes);
                }
                var mf=label==null?nodes.SingleOrDefault():
                    nodes.FirstOrDefault(n=>n.name==label) ?? nodes.FirstOrDefault(n=>n.sharedMesh&&n.sharedMesh.name==label);
                if(!mf||!mf.sharedMesh)
                    throw new InvalidDataException("Model "+key+" "+pack+" "+label+" found "+string.Join(",",nodes.Take(8).Select(n=>n.name)));
                var r=mf.GetComponent<MeshRenderer>();
                var t=mf.transform;
                var box=r.bounds;
                var mats=r.sharedMaterials;
                for(int i=0;i<mats.Length;i++)
                {
                    if(!mats[i])throw new InvalidDataException("No material on "+key);
                    string name=mats[i].name;
                    if(forest&&name.StartsWith("EXP_",StringComparison.Ordinal))
                    {
                        string tex=name.Substring(4);
                        string binding=pack.Contains("/Flora/")?"Flora/M_L16_Flora_":
                            tex.StartsWith("hut")||tex.StartsWith("fire_")?"Structures/M_L16_St_":"Rocks/M_L16_St_";
                        mats[i]=RequireCaldera<Material>("Models/L16/"+binding+tex+".mat");
                    }
                    // The FBX embedded white previews have the same names as the painted
                    // materials. Bind the real atlas separately at every geometry LOD.
                    if(!forest && name.StartsWith("M_WIN_",StringComparison.Ordinal))
                        mats[i]=RequireCaldera<Material>("Materials/Env/L10/"+name+".mat");
                    if(port && name.StartsWith("M_L18R_",StringComparison.Ordinal))
                        mats[i]=RequireCaldera<Material>("Materials/L18/"+name+".mat");
                    if((name.StartsWith("M_WIN_")||name.StartsWith("M_L18R_")) &&
                        (!mats[i].HasProperty("_BaseMap")||!mats[i].GetTexture("_BaseMap")))
                        throw new InvalidDataException(key+" missing atlas for "+name);
                    if(!mats[i].shader || mats[i].shader.name.Contains("Error"))throw new InvalidDataException("Invalid "+mats[i].name);
                }
                if(box.size.sqrMagnitude<.01f || mats.Length==0 || mats.Length<mf.sharedMesh.subMeshCount)
                    throw new InvalidDataException(key+" invalid bounds or slots: "+box+" "+mats.Length+" / "+mf.sharedMesh.subMeshCount);
                list.Add(new OzFrontier.Prop{name=key, mesh=mf.sharedMesh, materials=mats, rotation=t.rotation,
                    factor=t.lossyScale, offset=t.position-box.center+Vector3.up*box.extents.y,bounds=box});
            }
            Texture2D Harbour(string tex)=>Tex("CliffsV3/cliffv3_"+tex+"_L18_albedo");
            if(forest)
            {
                Texture2D Plant(string tex)=>Tex("L16/Ground/L16_layer_"+tex);
                world.strata=Plant("cliffside");world.surface=Plant("road");
                world.overgrowth=Plant("grass");world.page=Plant("mud");world.shoulder=Plant("verge");
                void Flora(string key,string node)=>Place(key,"L16/Flora/L16_flora_kit","FL_"+node);
                Flora("bush","BushBroadleafA");Flora("banana","BananaPlantA");
                Flora("mangrove","MangroveA");Flora("fallen","LogFallenA");
                Flora("banyan","TreeButtressA_lite");Flora("canopy","TreeCanopyA_lite");
                Flora("kapok","TreeKapokA_lite");Flora("drape","TreeVineA_lite");
                Flora("liliesA","LilyPadsA");Flora("liliesB","LilyPadsB");
                Flora("tuft","ReedsA");Flora("rush","ReedsB");
                Flora("clump","PalmClumpA");Flora("fan","PalmFanA");
                Flora("fern","FernClusterA");Flora("moss","RockMossyA");
                void Stone(string key,string node)=>Place(key,"L16/Structures/L16_structures_kit","ST_"+node+"_LOD1");
                Stone("hut","hut");Stone("temple","pyramid_intact");Stone("damaged","pyramid_damaged");
                Stone("gate","ruin_gateway");Stone("idol","ruin_idol_head");
                Stone("broken","ruin_column_broken");Stone("arch","ruin_column_pair_lintel");Stone("swamp","ruin_swamp_wall");
            }
            else if(port)
            {
                world.strata=Harbour("rock");world.surface=Harbour("ground");world.page=Harbour("concrete");
                world.overgrowth=Harbour("brick");world.shoulder=Harbour("metal");
                void Dock(string key,string id,int lod=2)
                {
                    string node=(lod==0?"L18D_":"L18R_")+id;
                    Place(key,"L18/Ruins/"+node,node+(lod==0?"":"_LOD"+lod));
                }
                Dock("stumpA","StumpA",1);Dock("stumpB","StumpB",1);Dock("slab","SlabTower",1);
                Dock("hall","FactoryHall");Dock("pipes","PipeRun",1);
                Dock("crane","CraneStanding",1);Dock("crash","CraneToppled",1);Dock("wreck","ShipWreck",1);
                Dock("barge","BargeSunk",0);Dock("cargoA","ContainersA",0);Dock("cargoB","ContainersB",0);Dock("tanks","TankPair",0);
            }
            else
            {
                world.strata=Tex("L10/Wall/L10_Basalt_albedo");world.page=Tex("L10/L10_snow_detail");
                world.shoulder=Tex("L10/L10_cliff_rock");world.surface=Harbour("concrete");world.overgrowth=world.page;
                void Ice(string key,string node)=>Place(key,"L10/Meshy/WIN_"+node);
                Ice("igloo","igloo");Ice("small","pine_small_LOD2");
                Ice("pineA","pine_big_a_LOD2");Ice("pineB","pine_big_b_LOD2");
                Ice("ridge","hill_ridge_a_LOD2");Ice("blueIce","ice_ridge_LOD2");
                Ice("boulders","rock_boulders_a_LOD2");Ice("drift","rock_boulders_b_LOD2");
                Ice("massifA","mountain_a");Ice("massifB","mountain_b");
                Ice("berries","bush_berries_LOD1");Ice("floe","ice_floe_a_LOD1");Ice("shelf","ice_floe_b_LOD1");
            }
            world.models=list.ToArray();
        }

        static GameObject FrontierRoot(string lv)
        {
            var root=new GameObject("Environment");
            var world=root.AddComponent<OzFrontier>();
            ConfigureRegion(world,lv);
            var map=ZMapData.FromJson(world.chart.text);
            var col=GameObject.CreatePrimitive(PrimitiveType.Plane);
            col.name="COL_Terrain";
            col.transform.SetParent(root.transform,false);
            col.transform.position=new Vector3(map.width,0,-map.height);
            col.transform.localScale=new Vector3(map.width/5f,1,map.height/5f);
            var mr=col.GetComponent<Renderer>();
            mr.enabled=false;
            mr.sharedMaterial=RequireCaldera<Material>("Materials/Env/M_Skirt_Ash.mat");
            void Mark(string name,Vector3 at)
            {
                var t=new GameObject(name).transform;
                t.SetParent(root.transform,false);
                t.localPosition=at;
            }
            Mark("MRK_tile_1_1",new Vector3(3,0,-3));
            Mark($"MRK_tile_{map.width-2}_{map.height-2}",new Vector3(2*map.width-3,0,-2*map.height+3));
            return root;
        }

        public static string InspectRegion(string lv)
        {
            if(!OzFrontier.Added(lv)&&lv!="L10")throw new ArgumentException(lv);
            var saved=SceneManager.GetActiveScene();
            if(saved.isDirty || EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Busy");
            var preview=EditorSceneManager.NewPreviewScene();
            var active=SceneManager.GetActiveScene();
            try
            {
                // A temporary, unsaved object in an editor preview scene.
                var obj=new GameObject("Source inspection"){hideFlags=HideFlags.HideAndDontSave};
                SceneManager.MoveGameObjectToScene(obj,preview);
                var w=obj.AddComponent<OzFrontier>();
                ConfigureRegion(w,lv);
                return string.Join(" ",w.models.Select(m=>m.name+"="+m.mesh.vertexCount));
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(preview);
                if(saved==active && !saved.isDirty)SceneManager.SetActiveScene(saved);
            }
        }

        static void ValidateRegion(string lv,Transform placements,ZGame game,Dictionary<string,int> counts,bool markers)
        {
            var map=ZMapData.FromJson(RequireCaldera<TextAsset>($"Resources/OpenZ/Maps/{lv}_grid.json").text);
            string expect=OzFrontier.Polar(lv)?"arctic":OzFrontier.Grove(lv)?"jungle":"city";
            if(!markers||game.level!=lv||map.planet!=expect||map.HasLava)throw new InvalidDataException(lv+" region");
            Debug.Log(OzCampaignMapGuard.VerifyPlacements(lv,placements,map));
            int rocks=map.objects.Count(x=>x.Type=="rock");
            var pillars=placements.GetComponentsInChildren<RockPillar>(true);
            if(pillars.Length!=rocks||pillars.Any(p=>!p.pillar||!p.chunkMaterial))
                throw new InvalidDataException(lv+" rocks "+pillars.Length+" of "+rocks);
            int bases=placements.Cast<Transform>().Count(t=>t.name.StartsWith("underlay_bridge_",StringComparison.Ordinal));
            int bridges=map.objects.Count(t=>t.kind.StartsWith("building:bridge_") && t.health_percent>0);
            if(counts.Values.Sum()+bases!=placements.childCount||bases!=bridges)
                throw new InvalidDataException($"{lv} actors {counts.Values.Sum()} placements {placements.childCount}, bridge beds {bases} of {bridges}");
        }

        static void AddWinterVariant()
        {
            // The original scene stays byte-identical.
            var obj=new GameObject("WallV2");
            try
            {
                obj.SetActive(false);
                ConfigureRegion(obj.AddComponent<OzFrontier>(),"L10");
                const string key="Resources/OpenZ/Maps/WallV2.prefab";
                var result=PrefabUtility.SaveAsPrefabAsset(obj,Root+"/"+key,out bool good);
                if(!good||!result||result.activeSelf||result.GetComponent<OzFrontier>().level!="L10")throw new IOException(key);
            }
            finally{Object.DestroyImmediate(obj);}
        }

        [MenuItem("OpenZ/Campaign/Repair new campaign scenes from imported grids")]
        public static void BuildNewRegions()=>ProduceRegion("09,10,11,12,13,14,15,19");
        public static string ProduceRegion(string list)
        {
            var old=SceneManager.GetActiveScene();
            if(EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling ||
                SceneManager.sceneCount!=1 || old.isDirty || string.IsNullOrEmpty(old.path) || string.IsNullOrWhiteSpace(list))
                throw new InvalidOperationException("Needs one saved scene and a mission number");
            var ids=list.Split(',').Select(s=>"L"+int.Parse(s).ToString("00")).Distinct().ToArray();
            if(ids.Any(lv=>!OzFrontier.Added(lv)&&lv!="L10"))throw new ArgumentException(list);
            foreach(string lv in ids)OzCampaignMapGuard.Require(lv);
            string path=old.path,spawn=SpawnLv;var forts=Forts;var state=UnityEngine.Random.state;
            var log=new System.Text.StringBuilder();
            try
            {
                foreach(string lv in ids)
                {
                    if(new DriveInfo("D").AvailableFreeSpace<(245L<<30)||new DriveInfo("C").AvailableFreeSpace<(150L<<30))throw new IOException("Space");
                    UnityEngine.Random.InitState(11700+int.Parse(lv.Substring(1)));
                    if(lv=="L10")
                    {
                        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
                        AddWinterVariant();
                        log.AppendLine("L10 original scene unchanged. Environment prefab saved.");
                        continue;
                    }
                    log.AppendLine(lv);log.AppendLine(BuildLevel(lv));
                }
            }
            finally
            {
                SpawnLv=spawn;Forts=forts;
                UnityEngine.Random.state=state;
                EditorSceneManager.OpenScene(path,OpenSceneMode.Single);
            }
            return log.ToString();
        }
    }
}
