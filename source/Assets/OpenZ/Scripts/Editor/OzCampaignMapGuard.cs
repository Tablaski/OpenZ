// Compare the actual campaign resource against the supplied binary at scene creation,
// preview and player build time. Never use a grid or a scene to certify its own source.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using OpenZ.Sim;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace OpenZ.EditorTools
{
    public sealed class OzCampaignMapGuard : IPreprocessBuildWithReport, IProcessSceneWithReport
    {
        public int callbackOrder => -12000;
        const string Grids = "Assets/OpenZ/Resources/OpenZ/Maps/";
        static readonly string[] Names = { "desert","volcanic","arctic","jungle","city" };
        static readonly string[] Owners = { "null","red","blue","green","yellow","purple","teal","white","black" };
        static readonly string[] Groups = { "rock","bridge","building","cannon","vehicle","robot","animal","map_item" };
        static readonly string[][] Types = {
            null,null,
            new[] { "fort_front","fort_back","radar","repair","robot_factory","vehicle_factory","bridge_vert","bridge_horz" },
            new[] { "gatling","gun","howitzer","missile_cannon" },
            new[] { "jeep","light","medium","heavy","apc","missile_launcher","crane" },
            new[] { "grunt","psycho","sniper","tough","pyro","laser" }, null,
            new[] { "flag","rock","grenades","rockets","hut" }
        };
        static string OriginalKind(int ot, int oid, int terrain)
        {
            if (ot >= Groups.Length) throw new InvalidDataException("Unknown object type " + ot);
            string key = ot==7 && oid>=5 && oid<27 ? "map_object"+(oid-5)
                : Types[ot]!=null && oid<Types[ot].Length ? Types[ot][oid] : oid.ToString();
            // The medium chassis in the volcanic campaign is a tracked tank. In OpenZ
            // the 'medium' prefab is a walking mech. This is the L07 substitution.
            if (terrain==1 && ot==4 && oid==2) key="mtank";
            return Groups[ot]+":"+key;
        }
        // Old missions have reviewed local changes (e.g. L07's walkable side strips,
        // new bridges and heroes). Freeze their exact prior bytes. Anything new or
        // edited must validate. No exemptions by filename, map size or planet.
        static readonly Dictionary<int,string> Frozen = new Dictionary<int,string> {
            {1,"1feffe85480e0d306adbffef25357d38d884c19d5008bf320260585e01d7167a"},
            {2,"cfba807361d5b430c5a28587391db7a412aa5f883c62026ac2626513e4a2eae2"},
            {3,"4a7305373b7cf028aee1f39c5f8f7f8891d2eb9d89a69dbe2338f58e73ae9a9b"},
            {4,"2d2fbd2834731c144e85c5e991ebf2058b7e9c630019f08d4839ffb81fb7c2a9"},
            {7,"ed1c03c30f8dd5cf835cf5dd56e0332cc11db873282c27a536923064c2dcdba6"},
            {10,"86090c1d5462428e46bde154bc92a8aeef54abe0bcad6d96322ea460138331bc"},
            {16,"3f8a932744c07ce5e2520c248c753d00ef9de51aabad99f4caee98962ecc9e9c"},
            {17,"d2bcbc191becae0d201e8d10eb20bc8119ba77b45d7390ca41061a1c9dd7e0a6"},
            {18,"757c2cf9e3316e776083189048ea7bdbb51e1712d80ef596b921522c1071f63b"},
            {20,"3f08fad8b0298f0dcd8f668eef7f5288b7dcef064c2a67f1ab912fdf536f80c2"},
        };
        static readonly string[] Source = {
            null,
            "8c29399fcea133d6eb2dc8484fd707acd10a8794849ac85c4adf55e5badf2564", // L01
            "cd8bd0470c2de73f605ad4d21c2616b0db63387dee76f0cc41ca7b1bd75970f7", // L02
            "35e73666bf707dea685467cdb4f33ae029afbe510ac6e01dd766496789d29dd2", // L03
            "5475f024171000988b14a142f88817e9f69953f1886029399061a9d9a0f7edee", // L04
            "04078f7128e1ddfa823ebffece3d3d7155999299cf0ac47850361fdc90a2f73b", // L05
            "ec67273fbfb8a8dae4b2611c9c347f621f41ff3de69b061fded0a3f4d86ccd3d", // L06
            "7ca09a6f79448c6414824270570bb225b8b09cbae2ed57214a5cc8882382053f", // L07
            "3997b3f294f4a5f6d5320e8f16a1004014b3a68c5af16cb9f8e758ce07dcb995", // L08
            "53736317f455beac239ea36117a8861400da819a430f5814b10ab3a4023ec68c", // L09
            "871cb20090d5ebf5050115380cf5e373996ef3be0e68be6f0d9943339981783f", // L10
            "3ea292ecc25e13df52996ba77cffd944d34e2942db38fbc28c439f1d29d4df9b", // L11
            "397a70b6b89c384122c89f0b280a4c0be366e8bcb689de60cc0ac9b0ef656bc9", // L12
            "7a43b41781ac243875633b7d71b2f077aa537263b875eb176ba9676f1399d903", // L13
            "7da980d07fd5328ec2a3e05e36fc0f83f211db337d4bf0c64940b5e5ec109dbc", // L14
            "b32d1b5844487a59e080a880e71a10ec68f5e14f9b24d0492f124405ff4453e5", // L15
            "5686b08cbbe8c082b3ce268c4fc4358bcf2bf307410a91cb953a5724e57169fb", // L16
            "5bb8d934ddbad0e3254619a09c0b7c084e09c3c002def83e0882bb613b6c2421", // L17
            "2e844227d715f93cfb3e9765755e4ea4afadb6a4ec5c3108242f4abd5082d4fc", // L18
            "350cff211fe6e85d8111d9a56aa5dcca3bbecdb47402a2a5868ae0ce9afa39f8", // L19
            "ceb8c575c6a24517c970ef1ae96f2927c4a1c4b33a4c8154fc09a243bf87ad54", // L20
        };
        static string Hash(byte[] bytes)
        {
            using (var alg=SHA256.Create()) return BitConverter.ToString(alg.ComputeHash(bytes)).Replace("-","").ToLowerInvariant();
        }
        static readonly HashSet<int> Coast=new HashSet<int>{5,6,25,26,46,66,86,97,98,99,106,118,119,141,142,160,161,162,181,182};
        static readonly HashSet<int> Liquid=new HashSet<int>{377,378,397,398,417,418,436,437,438};
        static int Slot(string level)
        {
            if (level==null || !Regex.IsMatch(level,@"^L\d\d$")) return 0;
            int n=int.Parse(level.Substring(1));
            if(n<1||n>=Source.Length) throw new BuildFailedException(level+" has no campaign source.");
            return n;
        }
        static string Check(string level, byte[] raw)
        {
            int n=Slot(level);
            if (n==0) throw new BuildFailedException("Bad campaign id "+level);
            void Need(bool condition,string item)
            {
                if(!condition)throw new BuildFailedException(level+" "+item+" differs from the supplied campaign. Stop before art or capture. Reimport the matching file from refs/zod_engine.");
            }
            var home = Environment.GetEnvironmentVariable("OPENZ_ZOD_ROOT");
            if (string.IsNullOrWhiteSpace(home))
            {
                home = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../../refs/zod_engine"));
                var sibling = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../Zod Engine"));
                if (!Directory.Exists(home) && Directory.Exists(sibling)) home = sibling;
            }
            string file="p02_bb_orig"+n.ToString("00")+".map";
            var bytes=File.ReadAllBytes(Path.Combine(home,file));
            Need(Hash(bytes)==Source[n],"source "+file);
            if(Frozen.TryGetValue(n,out var expected)&&Hash(raw)==expected)return level+" frozen";
            var map=ZMapData.FromJson(Encoding.UTF8.GetString(raw).TrimStart('\ufeff'));
            using(var src=new BinaryReader(new MemoryStream(bytes)))
            {
                int w=src.ReadUInt16(), h=src.ReadUInt16();
                src.BaseStream.Position=56;
                int count=src.ReadUInt16(), terrain=src.ReadByte();
                src.ReadByte(); int zones=src.ReadUInt16();
                Need(terrain==(n-1)/4 && map.file==file && map.planet==Names[terrain] && map.width==w && map.height==h,"header or mission");
                Need(map.heroes==null||map.heroes.Count==0,"unreviewed hero spawns");
                Need(map.zones!=null&&map.zones.Count==zones&&map.objects!=null&&map.objects.Count==count,"object or zone count");
                for(int i=0;i<zones;i++)
                {
                    var q=map.zones[i];
                    Need(q.x==src.ReadUInt16()&&q.y==src.ReadUInt16()&&q.w==src.ReadUInt16()&&q.h==src.ReadUInt16(),"zone "+i);
                }
                for(int i=0;i<count;i++)
                {
                    var q=map.objects[i];
                    int x=src.ReadUInt16(),y=src.ReadUInt16(),side=src.ReadByte(),ot=src.ReadByte(),id=src.ReadByte(),tech=src.ReadSByte(),links=src.ReadUInt16();
                    src.ReadUInt16();
                    int hp=src.ReadInt32();
                    string type=OriginalKind(ot,id,terrain);
                    Need(q.x==x&&q.y==y&&q.owner==Owners[side]&&q.ot==ot&&q.oid==id&&q.kind==type&&q.blevel==tech&&
                         q.extra_links==links&&q.health_percent==hp&&string.IsNullOrEmpty(q.squad)&&string.IsNullOrEmpty(q.start)&&!(q.at?.Length>0)&&!(q.camp?.Length>0),
                         $"object {i} {type} at {x},{y}");
                }
                Need(map.classes?.Length==w*h&&map.tiles?.Length==w*h&&(terrain!=1||map.HasLava),"terrain arrays");
                var info=File.ReadAllBytes(Path.Combine(home,"assets/planets/"+map.planet+".tileinfo"));
                if(terrain==2)Need(Hash(info)=="3caaca0694214678ff0482eaa8f19c55730ed143d18f162e9eecd641f608f124",map.planet+" palette");
                if(terrain==3)Need(Hash(info)=="df3dc1f4622db20729d9429bd0f73971432331dffc1797283fc828e441eb48d6",map.planet+" palette");
                if(terrain==4)Need(Hash(info)=="7df2a5f420575c36d4a8f07596591c25cc2eb2737b83a1953a5c1e7fe02c7c39",map.planet+" palette");
                if(terrain==1)Need(Hash(info)=="8fbde3d3836a3cb4509cb725d90933727f00fb42ef5434dc1ec3a679cfeb9edf","volcanic palette");
                for(int i=0;i<w*h;i++)
                {
                    int t=src.ReadUInt16(),s=t*12;
                    bool water=info[s]!=0, pass=info[s+1]!=0, road=info[s+3]!=0;
                    int c=!pass?(water?4:3):road?1:water?2:0;
                    int lava=terrain!=1?0:Liquid.Contains(t)?2:Coast.Contains(t)?1:0;
                    if(map.tiles[i]!=t||map.classes[i]!=c||map.LavaKind(i%w,i/w)!=lava)
                        Need(false,$"tile {i%w},{i/w} expected {t} class {c} lava {lava}");
                }
                Need(src.BaseStream.Position==bytes.Length,"length");
                return $"{level} {w*h} tiles, {zones} zones, {count} objects";
            }
        }
        public static string Require(string level)
        {
            if(Slot(level)==0)return "";
            var file=Grids+level+"_grid.json";
            var raw=File.ReadAllBytes(file);
            var report=Check(level,raw);
            var imported=AssetDatabase.LoadAssetAtPath<TextAsset>(file);
            if(!imported||!imported.bytes.SequenceEqual(raw))throw new BuildFailedException(level+" grid is missing or stale in Unity.");
            return report;
        }
        public static string Audit()
        {
            var ids=new SortedSet<string>(StringComparer.Ordinal);
            foreach(string path in Directory.GetFiles(Grids,"L??_grid.json"))
                ids.Add(Path.GetFileName(path).Substring(0,3));
            foreach(var scene in EditorBuildSettings.scenes.Where(q=>q.enabled))
            {
                var file=Path.GetFileName(scene.path);
                if(Regex.IsMatch(file,@"^L\d\d_"))ids.Add(file.Substring(0,3));
            }
            return string.Join("\n",ids.Select(Require));
        }
        [MenuItem("OpenZ/Campaign/Verify layouts against original maps")]
        static void Menu() => Debug.Log("[Campaign source]\n"+Audit());
        public void OnPreprocessBuild(BuildReport report) { Menu(); }
        public void OnProcessScene(Scene scene,BuildReport report)
        {
            if(report==null||!Regex.IsMatch(scene.name,@"^L\d\d_"))return;
            string lv=scene.name.Substring(0,3);
            Require(lv);
            if(!OzVolcanic.IsCaldera(lv)&&!OzFrontier.Added(lv))return;
            var roots=scene.GetRootGameObjects();
            var board=roots.Single(x=>x.name=="ZodObjects").transform;
            var game=roots.Select(x=>x.GetComponent<ZGame>()).Single(x=>x);
            if(OzFrontier.Added(lv))
            {
                var world=roots.Select(x=>x.GetComponent<OzFrontier>()).Single(x=>x);
                if(scene.name!=OzFrontier.SceneId(lv)||game.level!=lv||world.level!=lv||
                   !world.chart||world.chart!=AssetDatabase.LoadAssetAtPath<TextAsset>(Grids+lv+"_grid.json")||
                   !world.basin||world.basin!=AssetDatabase.LoadAssetAtPath<TextAsset>(Grids+lv+"_basin.bytes"))
                    throw new BuildFailedException(lv+" scene links a different campaign map or landscape.");
                VerifyPlacements(lv,board,ZMapData.FromJson(world.chart.text));
                return;
            }
            var env=roots.Select(x=>x.GetComponent<OzCaldera>()).Single(x=>x);
            if(game.level!=lv||env.level!=lv||env.chart!=AssetDatabase.LoadAssetAtPath<TextAsset>(Grids+lv+"_grid.json"))
                throw new BuildFailedException(lv+" scene links a different campaign map.");
            VerifyPlacements(lv,board,ZMapData.FromJson(env.chart.text));
        }
        public static string VerifyPlacements(string level,Transform root,ZMapData map)
        {
            var names=new HashSet<string>();
            foreach(var q in map.objects)
            {
                string key=$"{q.Type}_{q.x}_{q.y}";
                int m=q.Category=="robot"?(q.Type=="tough"?2:q.Type=="laser"||q.Type=="pyro"?4:3):1;
                int w=1,h=1,y=q.y;
                switch(q.Type){
                    case "fort_front":w=10;h=12;break;
                    case "fort_back":w=10;h=11;break;
                    case "robot_factory":case "vehicle_factory":w=4;h=5;break;
                    case "radar":w=4;h=3;break;
                    case "repair":w=5;h=4;break;
                    case "bridge_vert":w=4;h=5+q.extra_links;break;
                    case "bridge_horz":w=5+q.extra_links;h=4;break;
                    case "rock":y+=2;break;
                    default:if(q.Category=="vehicle"||q.Category=="cannon")w=h=2;break;
                }
                for(int i=0;i<m;i++)
                {
                    var unit=key+(m==1?"":"_"+i);
                    var t=root.Find(unit);
                    if(!t||!names.Add(unit))throw new BuildFailedException(level+" scene missing or duplicate "+unit);
                    var p=t.position;
                    float a=i*2*Mathf.PI/m+.4f;
                    var error=new Vector2(p.x-(q.x*2+w),p.z+(y*2+h));
                    if(m>1)error-=new Vector2(Mathf.Cos(a),Mathf.Sin(a))*.8f;
                    // Guns on the roof sit on 3D sockets. Their original map addresses
                    // were already checked, as were all their owners and weapon types.
                    bool gun=q.Category=="cannon"&&q.owner!="null";
                    if(!gun&&error.sqrMagnitude>.0004f)throw new BuildFailedException($"{level} placement {unit} off by {error}");
                    if(q.Type.StartsWith("bridge_")&&Quaternion.Angle(t.rotation,Quaternion.Euler(0,q.Type=="bridge_vert"?0:90,0))>.12f)
                        throw new BuildFailedException(level+" bridge rotation "+unit);
                }
            }
            foreach(Transform t in root)if(!t.name.StartsWith("underlay_bridge_",StringComparison.Ordinal)&&!names.Contains(t.name))
                throw new BuildFailedException(level+" unexpected scene placement "+t.name);
            if(root.Cast<Transform>().Count(t=>!t.name.StartsWith("underlay_bridge_",StringComparison.Ordinal))!=names.Count)
                throw new BuildFailedException(level+" extra placements");
            return level+" "+names.Count+" placements";
        }
    }
}
