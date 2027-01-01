// OpenZ-VK (GPL-3.0).
#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEngine;
using P = UnityEngine.Vector2Int;

namespace OpenZ.Sim
{
    // Run in Unity from Tools/OpenZ or -executeMethod OpenZ.Sim.OzMapRetouchChecks.Run.
    // Run is in-memory only. CreatePlaytestMaps explicitly saves fresh copies for player validation.
    public static class OzMapRetouchChecks
    {
        static void Check(bool success,string what)
        {
            if(!success)throw new InvalidOperationException("Map editor regression: "+what);
        }

        [UnityEditor.MenuItem("Tools/OpenZ/Check Maps Portfolio editor")]
        public static void Run() => Exercise(false);

        public static void CreatePlaytestMaps() => Exercise(true);

        public static void CheckDiskRoundTrips()
        {
            var args=Environment.GetCommandLineArgs();
            string folder=args.SkipWhile(arg=>arg!="-retouchSamples").Skip(1).FirstOrDefault();
            var ids=args.SkipWhile(arg=>arg!="-retouchDiskMaps").Skip(1).FirstOrDefault()?.Split(',');
            Check(ids!=null&&ids.Length>0&&System.IO.Directory.Exists(folder),"missing -retouchDiskMaps or -retouchSamples");
            var sources=ids.Select(key=>key.StartsWith("PM",StringComparison.Ordinal)
                ? OzPortfolioLibrary.Find(key)
                : JsonUtility.FromJson<OzPortfolioMap>(System.IO.File.ReadAllText(System.IO.Path.Combine(folder,int.Parse(key).ToString("000")+".json"))))
                .ToArray();
            Check(sources.All(s=>s!=null)&&sources.Select(s=>s.grid.planet).Distinct().Count()==5,"five planet disk fixtures");
            var previous=OzPortfolioLibrary.Entries.ToArray();
            OzPortfolioLibrary.InCheckLibrary(reload=>
            {
                foreach(var source in sources)Multiplayer.DuelMenus.CheckDiskEdits(OzMapRetouch.Copy(source),reload);
                Check(OzPortfolioLibrary.Entries.Count()==sources.Length*2,"exact original and copy count");
            });
            Check(previous.SequenceEqual(OzPortfolioLibrary.Entries),"player library cache not restored");
            Debug.Log("[Retouch disk] Five planets, originals, variants, Save As, Undo/Redo, Rename, Save, Build 3D and cold reopen passed");
        }

        // Optional in-memory reproduction using the specified portfolio layout.
        public static void CheckGuidance()
        {
            string id=Environment.GetCommandLineArgs().SkipWhile(arg=>arg!="-retouchCase").Skip(1).FirstOrDefault();
            var source=OzPortfolioLibrary.Find(id);
            Check(source!=null,"missing -retouchCase map");
            var editor=new OzMapRetouch(source);
            var report=new OzMapRetouch.RoadReport(editor,new P(70,23),new P(83,37));
            Debug.Log($"[Retouch U] {source.title} findings={report.Total} tiles={report.Remaining.Sum(s=>s.Cells.Length)}");
            Multiplayer.DuelMenus.CheckGuidance(source);
            var fix=report.Remaining.Single(s=>s.Kind=="U spur");
            Check(fix.Cells.Length==18,"U spur includes the elbow and short connector");
            editor.Change(()=>report.Apply(editor,fix));
            editor.ValidateSave();
            for(int y=26;y<=33;y++)
            {
                for(int x=77;x<=78;x++)Check(editor.Grid.ClassAt(x,y)==ZClass.Road,"through road");
                for(int x=79;x<=81;x++)Check(editor.Grid.ClassAt(x,y)!=ZClass.Road,"no U spur residue");
            }
            Check(JsonUtility.ToJson(editor.Grid.objects.Single(o=>o.Type=="flag"&&o.x==82&&o.y==32))==
                JsonUtility.ToJson(source.grid.objects.Single(o=>o.Type=="flag"&&o.x==82&&o.y==32)),"flag intact");
            editor.History(false);
            Check(JsonUtility.ToJson(editor.Map)==JsonUtility.ToJson(source),"U spur undo");
            Debug.Log("[Retouch U] Removed 18 tiles, preserved through road and flag, undo passed");
        }

        // Optional regression against a local portfolio entry with a missing repair crane.
        public static void CheckCraneDrop()
        {
            string id=Environment.GetCommandLineArgs().SkipWhile(arg=>arg!="-retouchDropMap").Skip(1).FirstOrDefault();
            Check(!string.IsNullOrEmpty(id),"missing -retouchDropMap id");
            var source=OzPortfolioLibrary.Find(id);
            Check(source!=null,"missing local crane fixture");
            var original=JsonUtility.ToJson(source);
            Multiplayer.DuelMenus.CheckStudioControls(source,useReport:true);
            Check(original==JsonUtility.ToJson(source),"changed portfolio entry");
        }

        // Separate graphics check. Only missing preview images are generated.
        public static void CheckStudioSurfaces()
        {
            for(int biome=0;biome<5;biome++)
            {
                var source=OzPortfolioGenerator.ReserveDraw("RetouchFixture",0,
                    new OzPortfolioGenerator.DrawOptions{Planet=biome});
                if(biome==0)Multiplayer.DuelMenus.CheckStudioControls(source);
                var grid=Experimental.OzPortfolioKit.PreviewGrid(source);
                var reference=new System.Collections.Generic.Dictionary<string,Color32[]>();
                var ash=new Experimental.OzConversionTerrainV2.AshCache();
                var original=grid;
                int rounds=grid.planet=="volcanic"?10:2;
                for(int pass=0;pass<rounds;pass++)
                {
                    bool studio=(pass&1)!=0;
                    if(pass==2)
                    {
                        grid=JsonUtility.FromJson<ZMapData>(JsonUtility.ToJson(original));
                        int k=grid.width*(grid.height/3)+grid.width/3;
                        grid.classes[k]=(int)ZClass.Impassable;
                        if(!grid.HasLava)grid.lava=new int[grid.classes.Length];
                        grid.lava[k]=2;
                        grid.classes[grid.width-1]=(int)ZClass.Road;
                    }
                    if(pass==4)grid.tiles=new int[grid.classes.Length];
                    if(pass==6)grid.tiles[grid.width*grid.height-grid.width]=7;
                    if(pass==8)grid=original;
                    using var view=new Experimental.OzPortfolioKit.Preview(grid,true);
                    if(studio)view.EditorAsh=ash;
                    var output=new System.Collections.Generic.Dictionary<string,Color32[]>();
                    view.InspectPixels=(name,pixels)=>output.Add(name,pixels);
                    var work=view.Build(terrainOnly:true,editableDetails:studio);
                    var timer=System.Diagnostics.Stopwatch.StartNew();
                    try { while(work.MoveNext()) {} }
                    finally { (work as IDisposable)?.Dispose(); }
                    timer.Stop();
                    Check(output.Count>0,"empty ground textures "+grid.planet);
                    if(!studio)reference=output;
                    else
                    {
                        Check(reference.Count==output.Count,"ground texture count "+grid.planet);
                        foreach(var pair in reference)
                            Check(output[pair.Key].SequenceEqual(pair.Value),"ground pixels "+pair.Key);
                    }
                    Debug.Log($"[Retouch surface] {grid.planet} {grid.width}x{grid.height} studio={studio} {timer.ElapsedMilliseconds}ms {output.Count} textures {output.Values.Sum(p=>p.Length)} pixels");
                }
            }
        }

        public static void CheckIcePreviews()
        {
            var entries=OzPortfolioLibrary.Entries.Where(entry=>entry.grid.PaintedIce).ToArray();
            Check(entries.Length>0,"no local map with painted ice");
            Experimental.OzPortfolioKit.WarmPreviews(entries);
            foreach(var entry in entries)
            {
                var grid=Experimental.OzPortfolioKit.PreviewGrid(entry);
                foreach(var suffix in new[]{".jpg",".small.jpg",".terrain.jpg"})
                {
                    var image=Experimental.OzPortfolioKit.CachedImage(grid,suffix);
                    Check(image&&image.width>0&&image.height>0,"missing ice preview "+suffix);
                    Debug.Log($"[Retouch preview] {entry.id} {Experimental.OzPortfolioKit.CacheKey(grid)}{suffix} {image.width}x{image.height}");
                    UnityEngine.Object.DestroyImmediate(image);
                }
            }
        }

        static void SaveFixture(OzPortfolioMap source,string title)
        {
            var map=OzMapRetouch.Copy(source);
            map.id=map.grid.file="PM"+Guid.NewGuid().ToString("N").Substring(0,20);
            Check(OzPortfolioLibrary.Find(map.id)==null,"unique playtest map");
            map.title=title;
            map.builtWith=0;
            OzPortfolioLibrary.Save(map);
            Debug.Log($"[Retouch fixture] {map.title} {map.id}");
        }

        // Accept an optional directory of MapGenLab cases without importing the
        // samples or changing local map identities, history or player settings.
        public static void CheckGeneratedReports()
        {
            string path=Environment.GetCommandLineArgs().SkipWhile(arg=>arg!="-retouchSamples").Skip(1).FirstOrDefault();
            Check(System.IO.Directory.Exists(path),"missing -retouchSamples directory");
            var files=System.IO.Directory.GetFiles(path,"*.json")
                .Where(file=>int.TryParse(System.IO.Path.GetFileNameWithoutExtension(file),out _))
                .OrderBy(file=>int.Parse(System.IO.Path.GetFileNameWithoutExtension(file))).ToArray();
            Check(files.Length>0,"empty map sample");
            int failures=0;
            foreach(string file in files)
            {
                try
                {
                    var saved=JsonUtility.FromJson<OzPortfolioMap>(System.IO.File.ReadAllText(file));
                    Debug.Log($"[Retouch case] {System.IO.Path.GetFileName(file)} {saved.id} {saved.grid.planet} {saved.grid.width}x{saved.grid.height}");
                    if(saved.id=="PM2160af7c21fda7d6578b")
                    {
                        var editor=new OzMapRetouch(saved);
                        var report=new OzMapRetouch.RoadReport(editor,new P(13,16),new P(41,26),true);
                        var detour=report.Remaining.Single(s=>s.Kind=="Double road");
                        Check(detour.Paired&&detour.CanApply&&detour.Cells.Length==86,"Bitter Waters paired detours");
                        editor.Change(()=>report.Apply(editor,detour));
                        Check(editor.Grid.ClassAt(20,25)==ZClass.Road&&editor.Grid.ClassAt(20,16)==ZClass.Ground&&
                            editor.Grid.ClassAt(13,20)==ZClass.Ground&&editor.Grid.ClassAt(40,20)==ZClass.Ground,
                            "Bitter Waters keeps the through road without creating dead ends");
                        Debug.Log("[Retouch parallel] Bitter Waters paired detours and through road passed");
                    }
                    CheckReport(saved,requireValidResult:true);
                }
                catch(Exception e)
                {
                    failures++;
                    Debug.Log($"[Retouch failed] {System.IO.Path.GetFileName(file)} {e}");
                }
            }
            Debug.Log($"[Retouch cases] {files.Length} inspected, {failures} failures");
            Check(failures==0,"generated portfolio scans");
        }

        static string SaveIssue(OzMapRetouch draft)
        {
            try { draft.ValidateSave();return ""; }
            catch(InvalidOperationException e){return e.Message;}
        }

        static void Exercise(bool saveFixtures)
        {
            Check(!ZWorld.HasNeutralLead(100,400,out int margin)&&margin==300&&
                ZWorld.HasNeutralLead(100,401,out _)&&!ZWorld.HasNeutralLead(3200,3600,out _)&&
                ZWorld.HasNeutralLead(3200,3601,out _)&&!ZWorld.HasNeutralLead(100,int.MaxValue,out margin)&&margin==0,
                "neutral claim tolerance and unreachable rival");
            foreach(var saved in OzPortfolioLibrary.Entries)CheckReport(saved);
            ExercisePlanets(saveFixtures);
        }

        static void CheckReport(OzPortfolioMap saved,bool requireValidResult=false)
        {
            var original=JsonUtility.ToJson(saved);
            var previewGrid=Experimental.OzPortfolioKit.PreviewGrid(saved);
            var oldKey=Hash128.Compute("overview-v1/"+OzPortfolioMap.TerrainVersion+"/"+JsonUtility.ToJson(previewGrid)).ToString();
            bool refreshed = Experimental.OzAiTerrainV5.ForV8(previewGrid.planet) || saved.grid.PaintedIce;
            Check((Experimental.OzPortfolioKit.CacheKey(previewGrid)!=oldKey)==refreshed,
                "V8 and painted ice must invalidate legacy previews");
            var timer=System.Diagnostics.Stopwatch.StartNew();
            var draft=new OzMapRetouch(saved);
            var grid=draft.Grid;
            var report=new OzMapRetouch.RoadReport(draft,P.zero,new P(grid.width-1,grid.height-1));
            var chosen=report.Remaining.Where(row=>row.Selected&&row.CanApply).ToArray();
            var hits=chosen.Where(row=>!row.Placement).SelectMany(row=>row.Cells).Distinct().ToArray();
            Debug.Log($"[Retouch saved] {saved.id} {Hash128.Compute(JsonUtility.ToJson(grid))} {draft.Access} {hits.Length} tiles {timer.ElapsedMilliseconds}ms: {chosen.Length} fixes, {chosen.Count(row=>row.Crane)} cranes, {chosen.Count(row=>row.Kind=="Move cannon")} guns");
            var issue=SaveIssue(draft);
            if(issue!="")Debug.Log($"[Retouch preexisting] {saved.id} {issue}");
            if(requireValidResult)
            {
                if(chosen.Length==0)draft.ValidateSave();
                var paired=new OzMapRetouch(saved);
                var pairedReport=new OzMapRetouch.RoadReport(paired,report.Start,report.End,true);
                var selectedPairs=pairedReport.Remaining.Where(s=>s.Selected).ToArray();
                if(selectedPairs.Length>0)
                {
                    var previous=paired.Differences();
                    paired.Change(()=>pairedReport.Apply(paired));
                    Check(paired.Differences().IsSubsetOf(previous),"paired report created a new difference");
                    if(issue=="")paired.ValidateSave();
                    pairedReport.Refresh(paired);
                    Check(!selectedPairs.Any(s=>s.Available),"paired action still pending");
                    paired.History(false);
                    pairedReport.Refresh(paired);
                    Check(JsonUtility.ToJson(paired.Map)==original&&selectedPairs.All(s=>s.Available),"paired scan undo");
                    Debug.Log($"[Retouch pairs] {saved.id} {selectedPairs.Length} actions");
                }
            }
            if(requireValidResult&&chosen.Any(row=>row.Kind=="Move cannon"))
            {
                // Check the individual Fix buttons independently of Apply selected.
                var manual=new OzMapRetouch(saved);
                var resumed=new OzMapRetouch.RoadReport(manual,report.Start,report.End);
                foreach(var gun in resumed.Remaining.Where(row=>row.Kind=="Move cannon").ToArray())
                {
                    int remaining=resumed.Remaining.Count();
                    manual.Change(()=>resumed.Apply(manual,gun));
                    resumed.Refresh(manual);
                    Check(!gun.Available&&resumed.Remaining.Count()==remaining-1,"single cannon repair");
                }
                manual.ValidateSave();
                Debug.Log($"[Retouch individual] {saved.id} valid after cannon fixes alone");
            }
            if(chosen.Length>0)
            {
                draft.Change(()=>report.Apply(draft));
                var edited=JsonUtility.ToJson(draft.Map);
                var reopened=JsonUtility.FromJson<OzPortfolioMap>(edited);
                Check(OzPortfolioMap.ValidGrid(reopened.grid),"reload edited layout");
                var restored=new OzMapRetouch(reopened);
                if(requireValidResult||issue=="")restored.ValidateSave();
                Check(restored.Access==draft.Access,"reopened access");
                report.Refresh(restored);
                Check(!chosen.Any(row=>row.Available),"applied suggestion still pending");
                draft.History(false);
                Check(JsonUtility.ToJson(draft.Map)==original,"undo saved layout");
                draft.History(true);
                Check(JsonUtility.ToJson(draft.Map)==edited,"redo saved layout");
            }
            if(grid.width==120&&grid.height==120&&grid.planet=="arctic"&&grid.zones.Count==9&&
                grid.objects.Count(o=>o.Type=="flag")==7&&draft.Differences().Count==0)
            {
                var ice=new OzMapRetouch(saved);
                ice.Change(()=>ice.ResizeBorder(new P(40,18),new P(47,18),true));
                ice.Change(()=>ice.Regrid(3,5,true));
                Check(ice.Differences().Count==0,"paired 120x120 Arctic rebuild");
                Debug.Log("[Retouch] Mirrored Arctic grid passed "+saved.id);
            }
            Check(JsonUtility.ToJson(saved)==original,"saved entry unchanged");
        }

        static void CheckHookedEnds(OzPortfolioMap source)
        {
            foreach(var d in new[]{P.up,P.right,P.down,P.left})
            foreach(int side in new[]{-1,1})
            {
                var editor=new OzMapRetouch(source);
                var g=editor.Grid;
                var n=new P(-d.y,d.x)*side;
                // Rotate inside the same empty patch. The previous pivot put a
                // reflected arm on the objective near the west-side factory.
                // Also leave one clear column before the central lane at x=47.
                var origin=new P(34,35)-P.Min(P.zero,n*4)-P.Min(P.zero,d*11);
                P Tile(int x,int y)=>origin+n*x+d*y;
                int Index(P p)=>p.y*g.width+p.x;
                var expected=new System.Collections.Generic.HashSet<P>();
                void Road(int x,int y,bool cut)
                {
                    var p=Tile(x,y);
                    g.classes[Index(p)]=(int)ZClass.Road;
                    if(cut)expected.Add(p);
                }
                for(int y=0;y<12;y++)for(int x=0;x<2;x++)Road(x,y,false);
                for(int x=2;x<5;x++)for(int y=0;y<2;y++)Road(x,y,true);
                for(int x=3;x<5;x++)for(int y=2;y<8;y++)Road(x,y,true);
                var min=expected.Aggregate(P.Min);
                var max=expected.Aggregate(P.Max);
                var report=new OzMapRetouch.RoadReport(editor,max,min);
                Check(report.Remaining.Count(s=>s.Kind=="U spur")==1,$"U detection {d} side {side} at {min}..{max}");
                var issue=report.Remaining.Single(s=>s.Kind=="U spur");
                Check(expected.SetEquals(issue.Cells),"rotated U spur");
                var corner=Tile(4,7);
                var clippedMin=P.Min(Tile(2,0),corner-d);
                var clippedMax=P.Max(Tile(2,0),corner-d);
                Check(!editor.Scan(clippedMin,clippedMax,false).Overlaps(expected),"do not cut partial hook");
                var before=(int[])g.classes.Clone();
                editor.Change(()=>report.Apply(editor,issue));
                Check(expected.All(p=>editor.Grid.ClassAt(p.x,p.y)==ZClass.Ground),"no orphan connector");
                editor.History(false);
                Check(editor.Grid.classes.SequenceEqual(before),"rotated U undo");
                g=editor.Grid;
                if(d==P.left)
                {
                    Road(3,-1,false);Road(4,-1,false);
                    Check(!editor.Scan(min,max,false).Overlaps(expected),"do not detach an elbow joined to the central road");
                    g.classes[Index(Tile(3,-1))]=g.classes[Index(Tile(4,-1))]=(int)ZClass.Ground;
                }
                Road(2,6,false);Road(2,7,false);
                Check(!editor.Scan(min,max,false).Overlaps(expected),"connected loop is not a spur");
            }
            Debug.Log("[Retouch U] Eight rotations and reflections, clipped area, connected loop and undo passed");
        }

        static void ExercisePlanets(bool saveFixtures)
        {
            for(int biome=0;biome<5;biome++)
            {
                var source=OzPortfolioGenerator.ReserveDraw("RetouchFixture",0,
                    new OzPortfolioGenerator.DrawOptions{Planet=biome});
                var kit=Experimental.OzPortfolioKit.Instance;
                string scene=Experimental.OzPortfolioKit.ScenePath(kit.For(source.grid.planet).MatchTemplate);
                Check(UnityEngine.SceneManagement.SceneUtility.GetBuildIndexByScenePath(scene)>=0,"included scene "+scene);
                if(biome==0)
                {
                    Multiplayer.DuelMenus.CheckEditorKeys(source);
                    CheckHookedEnds(source);
                }
                var src=JsonUtility.ToJson(source);
                var editor=new OzMapRetouch(source);
                void Apply(Action change)
                {
                    var before=JsonUtility.ToJson(editor.Map);
                    editor.Change(change);
                    string after=JsonUtility.ToJson(editor.Map);
                    Check(before!=after&&OzPortfolioMap.ValidGrid(editor.Grid),"valid transaction");
                    editor.History(false);
                    Check(JsonUtility.ToJson(editor.Map)==before,"undo");
                    editor.History(true);
                    Check(JsonUtility.ToJson(editor.Map)==after,"redo");
                }
                Check(editor.Access=="Open","connected reference map");
                void Denied(Action operation,string reason)
                {
                    var previous=JsonUtility.ToJson(editor.Map);
                    try{editor.Change(operation);}
                    catch(InvalidOperationException failure)
                    {
                        Check(failure.Message.Contains(reason),"unexpected refusal: "+failure.Message);
                        Check(previous==JsonUtility.ToJson(editor.Map),"refusal rollback");return;
                    }
                    throw new InvalidOperationException("Accepted: "+reason);
                }
                Apply(()=>editor.PairSurface(()=>editor.Patch(new P(11,25),new P(17,25),"Slow water")));
                Check(editor.Grid.ClassAt(84,70)==ZClass.Water&&!editor.Differences().Contains(new P(11,25)),"paired brush");
                Apply(()=>editor.Patch(new P(11,25),new P(11,25),"Dry ground"));
                Check(editor.Differences().Contains(new P(11,25)),"asymmetric terrain marker");
                Apply(()=>editor.PlacePair(new P(4,36),"gun","red",true));
                Apply(()=>editor.PairObject(new P(4,36),new P(6,36),"Cannons","Move object","red"));
                Check(editor.Pick(new P(88,58),"Cannons")?.owner=="blue","symmetric object move");
                editor=new OzMapRetouch(source);
                var palette=editor.Palette;
                var free=editor.BrushMask("Tile",mirror:true).Where(editor.North).OrderBy(p=>p.y).ThenBy(p=>p.x).ToArray();
                Check(palette.Length>0&&free.Length>palette.Length,"available brushes");
                for(int j=0;j<palette.Length;j++)
                {
                    var item=palette[j];var p=free[j];
                    Apply(()=>editor.PairSurface(()=>editor.Stroke(new[]{p},"Tile",item.Code)));
                    var gridCopy=JsonUtility.FromJson<ZMapData>(JsonUtility.ToJson(editor.Map.MatchGrid()));
                    int k=gridCopy.width*p.y+p.x;
                    Check(gridCopy.tiles[k]==item.Code&&gridCopy.tiles[gridCopy.tiles.Length-1-k]==item.Code&&
                        OzPortfolioMap.ValidGrid(editor.Grid),"paired detail survives save and deployment");
                }
                if(biome==0)
                {
                    foreach(int count in new[]{4,8})
                    {
                        var parked=OzMapRetouch.Copy(source);
                        parked.startingVehicleSlots=new string[count];parked.startingVehicles=null;parked.vehicleChoice=0;
                        var manual=new OzMapRetouch(parked);
                        var deployed=manual.Map.MatchGrid().objects.Count;
                        var original=manual.Grid.objects.Count;
                        manual.Change(()=>manual.Place(new P(4,36),"heavy","red"));
                        Check(manual.Map.MatchGrid().objects.Count==deployed+1,"manual placement restored hidden defaults");
                        manual.History(false);
                        Check(manual.Map.startingVehicleSlots?.Length==count && manual.Grid.objects.Count==original &&
                            manual.Map.MatchGrid().objects.Count==deployed,"undo restored custom deployment");
                    }
                    var uneven=OzMapRetouch.Copy(source);
                    uneven.startingVehicleSlots=null;uneven.startingVehicles=null;uneven.vehicleChoice=0;
                    var unfair=new OzMapRetouch(uneven);
                    unfair.Change(()=>unfair.Place(new P(4,36),"heavy","red"));
                    var match=ZWorld.Create(Resources.Load<TextAsset>("OpenZ/default_settings").text,JsonUtility.ToJson(unfair.Map.MatchGrid()),1);
                    Check(unfair.Warning&&unfair.Report.Contains($"Army {match.MilitaryValue(Team.Red):0}/{match.MilitaryValue(Team.Blue):0}s"),
                        "the editor reports the game's offensive military value");
                    var advice=unfair.BalanceAdvice().ToArray();
                    Debug.Log("[Retouch advice] "+string.Join(" | ",advice.Select(v=>v.text)));
                    Check(advice.Any(v=>v.text.Contains("heavy")),"missing starting heavy advice");
                }
                var firstDetail=free[0];var nextDetail=free[palette.Length];
                Apply(()=>editor.MoveDetail(firstDetail,nextDetail,true));
                Check(!editor.HasDetail(firstDetail)&&editor.HasDetail(nextDetail),"move a pair of painted details");
                Denied(()=>editor.MoveDetail(nextDetail,free[1],true),"free tile");
                if(editor.Grid.planet=="arctic")
                {
                    var ice=new OzMapRetouch(source);
                    var square=new[]{new P(16,24),new P(17,24),new P(16,25),new P(17,25)};
                    ice.Change(()=>ice.PairSurface(()=>ice.Stroke(square,"Ice")));
                    var save=JsonUtility.ToJson(ice.Map.MatchGrid());
                    bool oldIce=ZWorld.IceDeviation;
                    try
                    {
                        ZWorld.IceDeviation=false;
                        var preview=ZWorld.PortfolioDeployment(ice.Map,ice.Map.MatchGrid(),out _).Path;
                        Check(!ZWorld.IceDeviation&&preview.IceTileState(16,24)==1,"survey opens fresh ice without setting match rules");
                        ZWorld.IceDeviation=true;
                        var cfg=Resources.Load<TextAsset>("OpenZ/default_settings").text;
                        var simulation=ZWorld.Create(cfg,save,1);
                        var expected=simulation.Path.RobotTravelCosts(16*16,23*16);
                        var measured=preview.RobotTravelCosts(16*16,23*16);
                        Check(square.All(p=>expected[p.x,p.y]==measured[p.x,p.y]&&preview.TilePassable(p.x,p.y,false)
                            ==simulation.Path.TilePassable(p.x,p.y,false)),"ice survey matches game costs and vehicle access");
                        Check(simulation.IceLive&&simulation.IceSlabs.All(s=>s.Strength==ZWorld.IceFull&&s.Stage==0),"fresh ice in match");
                        var plate=simulation.IceSlabs[simulation.IceSlabIndex(16,24)];
                        var lead=simulation.CreateObject("vehicle","heavy",16*16,24*16,Team.Red);
                        var next=simulation.CreateObject("vehicle","heavy",16*16,20*16,Team.Red);
                        simulation.Tick(1d/30);
                        Debug.Log($"[Retouch ice] first stage {plate.Stage} strength {plate.Strength} hits {plate.Hits} state {plate.PathState} pass {simulation.Path.TilePassable(16,24,false)}");
                        Check(!plate.Broken&&plate.Stage>0,"first heavy cracks ice");
                        // Two successive loads on the same slab, never two vehicles occupying each other.
                        lead.SetCords(16*16,28*16);
                        next.SetCords(16*16,24*16);
                        simulation.Tick(1d/30);
                        Debug.Log($"[Retouch ice] second stage {plate.Stage} strength {plate.Strength} hits {plate.Hits} state {plate.PathState} pass {simulation.Path.TilePassable(16,24,false)} sinks {simulation.IceSinks} tick {simulation.IceClock} lead {lead.Id} next {next.Id} position {next.LocX},{next.LocY} hp {next.Health}");
                        Check(plate.Broken&&simulation.IceSinks==1&&next.Health==0,"second heavy breaks ice and sinks");
                        Check(!simulation.Path.TilePassable(16,24,false),"broken ice closes to vehicles");
                        Check(ZWorld.Create(cfg,save,1).IceSlabs.All(s=>s.Strength==ZWorld.IceFull),"reopened ice is fresh");
                        Debug.Log("[Retouch] Fresh ice cracked and broke in ZWorld. Reload reset wear.");
                    }
                    finally{ZWorld.IceDeviation=oldIce;}
                    ice.Change(()=>ice.PairSurface(()=>ice.Stroke(square,"Thaw")));
                    Check(!ice.Grid.PaintedIce&&ice.Grid.ClassAt(16,24)==ZClass.Water,"thaw to water");
                }
                else Denied(()=>editor.Stroke(free,"Ice"),"this biome");
                if(editor.Grid.planet=="volcanic")
                {
                    var lava=new OzMapRetouch(source);
                    foreach(var (mode,heat) in new[]{("Crust",1),("Hot lava",2),("Clear lava",0)})
                    {
                        lava.Change(()=>lava.PairSurface(()=>lava.Stroke(new[]{new P(16,25)},mode)));
                        Check(lava.Grid.LavaKind(16,25)==heat&&lava.Grid.LavaKind(79,70)==heat,"mirrored "+mode);
                    }
                    var first=new P(16,25);
                    lava.Change(()=>lava.PairSurface(()=>{
                        lava.Stroke(new[]{first,first+P.right},"Hot lava");
                        lava.Stroke(new[]{first+P.up},"Crust");
                    }));
                    var flow=lava.PickTerrain(first,first,true,"Water");
                    Check(flow.Count==3&&flow.SetEquals(lava.PickTerrain(first,first+P.one,false,"Water")),"lava wand and box");
                    lava.Change(()=>lava.PairSurface(()=>flow=lava.Reshape(flow,"Grow",P.zero)));
                    Check(lava.Grid.LavaKind(17,26)==1&&lava.Grid.LavaKind(18,25)==2,"mixed lava growth");
                    lava.Change(()=>lava.PairSurface(()=>flow=lava.Reshape(flow,"Move",P.right*2)));
                    Check(lava.Grid.LavaKind(19,26)==1&&lava.Grid.LavaKind(20,25)==2&&!lava.Grid.LavaAt(15,25),"move lava");
                    lava.Change(()=>lava.PairSurface(()=>flow=lava.Reshape(flow,"Rotate",P.zero)));
                    Check(flow.Any(p=>lava.Grid.LavaKind(p.x,p.y)==1)&&flow.Any(p=>lava.Grid.LavaKind(p.x,p.y)==2)&&
                        flow.All(p=>lava.Grid.LavaKind(p.x,p.y)==lava.Grid.LavaKind(95-p.x,95-p.y)),"rotate mixed mirrored lava");
                    lava.Change(()=>lava.PairSurface(()=>lava.Reshape(flow,"Erase",P.zero)));
                    Check(flow.All(p=>!lava.Grid.LavaAt(p.x,p.y)),"erase lava");
                    lava.History(false);
                    Check(flow.All(p=>lava.Grid.LavaAt(p.x,p.y)),"undo lava erase");
                    Debug.Log("[Retouch lava] Box, wand, grow, move, rotate, erase and undo passed.");
                }
                if(editor.Grid.planet=="jungle")
                {
                    var gorge=new OzMapRetouch(source);
                    gorge.Change(()=>gorge.PairSurface(()=>gorge.Ravine(new P(10,24),new P(13,29),false,true)));
                    Check(new Experimental.OzJungleTerracesV4(gorge.Grid).HasTerraces&&
                        !gorge.Differences().Contains(new P(10,24)),"oriented mirrored ravine");
                    gorge.Change(()=>gorge.PairSurface(()=>gorge.Ravine(new P(11,26),new P(11,26),true,true)));
                    Check(gorge.Grid.ClassAt(10,24)==ZClass.Ground,"remove both ravine faces");
                }
                int foreign=editor.Grid.planet=="city"?-100:-130;
                Denied(()=>editor.Stroke(free,"Tile",foreign),"from this biome");
                var corrupt=JsonUtility.FromJson<ZMapData>(JsonUtility.ToJson(editor.Grid));
                corrupt.tiles[free[0].y*corrupt.width+free[0].x]=foreign;
                Check(!OzPortfolioMap.ValidGrid(corrupt),"reject foreign scenery");
                var end=new P(editor.Grid.width-1,editor.Grid.height-1);
                Apply(()=>editor.Dress(P.zero,end,0,0,false));
                Check(editor.BrushMask("Lift detail").Count==0,"clear only painted details");
                int candidateCount=editor.BrushMask("Tile").Count;
                Apply(()=>editor.Dress(P.zero,end,0,12,false));
                var mixed=editor.Grid.tiles.ToArray();
                Check(editor.BrushMask("Lift detail").Count==Math.Max(1,Mathf.RoundToInt(candidateCount*.12f)),"area density");
                editor.History(false);
                Apply(()=>editor.Dress(P.zero,end,0,12,false));
                Check(mixed.SequenceEqual(editor.Grid.tiles),"repeatable biome mix");
                editor=new OzMapRetouch(source);
                Apply(()=>editor.Dress(P.zero,end,palette[0].Code,100,false));
                Check(editor.BrushMask("Lift detail").Count==candidateCount,"full detail coverage");
                Debug.Log($"[Retouch] {editor.Grid.planet}: {palette.Length} tile brushes, {candidateCount} free cells");
                editor=new OzMapRetouch(source);
                editor.Preview(()=>editor.Place(new P(4,36),"gun","neutral"));
                Check(!editor.CanUndo&&!editor.Dirty&&editor.Pick(new P(4,36),"Cannons")==null,"drop preview leaves no edits");
                if(editor.Grid.planet=="jungle")
                {
                    Apply(()=>editor.Stroke(new[]{new P(16,25)},"Forest"));
                    Check(editor.Map.MatchGrid().tiles[25*96+16]==OzPortfolioMap.JungleForest,"forest survives deployment");
                    Apply(()=>editor.Stroke(new[]{new P(16,25)},"Thin forest"));
                }
                else Denied(()=>editor.Stroke(new[]{new P(16,25)},"Forest"),"only available in Jungle");
                editor=new OzMapRetouch(source);
                for(int i=0;i<4;i++)Apply(()=>editor.Place(new P(4+4*i,36),"gun",i%2==0?"neutral":"red"));
                Denied(()=>editor.Place(new P(24,36),"gun","blue"),"Four cannons");
                Denied(()=>editor.Place(new P(32,44),"gun","blue"),"one tile");
                var edge=new OzMapRetouch(source);
                edge.Place(new P(32,44),"gun","neutral");
                Check(SaveIssue(edge).Contains("one tile"),"border gun blocks save");
                var small=new OzMapRetouch.RoadReport(edge,new P(32,44),new P(33,45));
                Check(small.Remaining.Any(row=>row.Kind=="Move cannon"&&!row.CanApply),"restricted gun repair cannot leave the area");
                var correction=new OzMapRetouch.RoadReport(edge,new P(32,44),new P(35,45));
                var move=correction.Remaining.Single(row=>row.Kind=="Move cannon");
                Check(move.Cells.Last()==new P(33,44),"nearest legal gun placement");
                edge.Change(()=>correction.Apply(edge,move));
                edge.ValidateSave();
                Check(edge.At(new P(33,44))?.Type=="gun","moved gun remains a gun");
                edge.History(false);
                Check(edge.At(new P(32,44))?.Type=="gun","gun repair undo");
                edge.Place(new P(62,50),"gun","neutral");
                var mirroredGuns=new OzMapRetouch.RoadReport(edge,P.zero,new P(95,95),true);
                var pairedGun=mirroredGuns.Remaining.Single(row=>row.Kind=="Move cannon");
                Check(pairedGun.Paired&&pairedGun.CanApply&&pairedGun.Partner.Cells[1]==edge.Opposite(pairedGun.Cells[1])-P.one,
                    "mirrored gun sites use the full two by two footprint");
                var edgeBefore=JsonUtility.ToJson(edge.Map);
                edge.Change(()=>mirroredGuns.Apply(edge,pairedGun));
                edge.ValidateSave();
                Check(edge.At(new P(33,44))?.Type=="gun"&&edge.At(new P(61,50))?.Type=="gun","paired gun fix");
                edge.History(false);
                Check(JsonUtility.ToJson(edge.Map)==edgeBefore,"paired gun undo");
                correction.SetMirror(edge,true);
                Check(move.CanApply&&move.Paired&&move.Partner.Cells[1]==new P(61,50),
                    "mirror scan checks the exact opposite box");
                correction.SetMirror(edge,false);
                Check(move.CanApply&&move.Selected,"switching back restores individual choice");
                edge.Change(()=>edge.ChangeOwner(new P(62,50),"blue","Cannons"));
                mirroredGuns.Refresh(edge);
                Check(!pairedGun.CanApply&&!pairedGun.Selected,"do not mirror a neutral gun onto a team gun");
                edge.History(false);
                mirroredGuns.Refresh(edge);
                Check(pairedGun.CanApply&&pairedGun.Selected,"undo restores compatible gun pair");
                Denied(()=>editor.Move(new P(4,36),new P(4,38),false,"Buildings"),"Click an object");
                Check(editor.Pick(new P(4,36),"Cannons")!=null,"filtered cannon pick");
                editor.Place(new P(24,36),"gun","neutral");
                editor.Place(new P(27,36),"gun","neutral");
                Apply(()=>editor.Move(new P(27,36),P.zero,true,"Cannons"));
                bool invalid=false;
                try{editor.ValidateSave();}catch(InvalidOperationException){invalid=true;}
                Check(invalid,"still over territory cap");
                Apply(()=>editor.Move(new P(24,36),P.zero,true,"Cannons"));
                editor.ValidateSave();
                editor=new OzMapRetouch(source);
                Denied(()=>editor.Span(new P(13,23),new P(23,23)),"river");
                var brush=new System.Collections.Generic.HashSet<P>();
                OzMapRetouch.Stamp(brush,new P(11,25),new P(17,25),3,1);
                Check(brush.Count==9,"continuous narrow brush");
                Apply(()=>editor.Stroke(brush,"Slow water"));
                Check(editor.PickTerrain(new P(11,25),P.zero,true).SetEquals(brush),"connected shallow water");
                Apply(()=>editor.Stroke(brush,"Eraser"));
                Check(brush.All(p=>editor.Grid.ClassAt(p.x,p.y)==ZClass.Ground),"eraser restores the ground");
                Apply(()=>editor.Stroke(brush,"Rocks"));
                var pick=editor.PickTerrain(new P(11,25),P.zero,true);
                Check(pick.SetEquals(brush),"wand on a rock group");
                Check(!editor.PickTerrain(new P(10,25),new P(18,25),false,"Water").Any(),"exclude rocks from water selection");
                Apply(()=>pick=editor.Reshape(pick,"Rotate",P.zero));
                Check(pick.Select(p=>p.x).Distinct().Count()==1,"quarter turn");
                Apply(()=>pick=editor.Reshape(pick,"Grow",P.zero));
                Check(pick.Count==29,"grow by one ring");
                Apply(()=>pick=editor.Reshape(pick,"Move",P.right*3));
                Apply(()=>editor.Reshape(pick,"Erase",P.zero));
                Apply(()=>editor.ResizeBorder(new P(32,44),new P(35,44)));
                Check(editor.Grid.zones.Any(z=>z.x==35)&&editor.Grid.zones.Any(z=>z.x==61),"paired borders");
                Apply(()=>editor.Regrid(3,5,true));
                var differences=editor.Differences();
                Check(editor.Grid.objects.Where(o=>o.Type=="flag").All(o=>!differences.Contains(new P(o.x,o.y))),"mirror new flags");
                var centre=editor.Grid.objects.Single(o=>o.Type=="flag"&&Math.Abs(o.x-48)<=1&&Math.Abs(o.y-48)<=1);
                int originalX=centre.x;
                centre.x+=3;
                Check(editor.Differences().Contains(new P(centre.x,centre.y)),"off-centre flag detected");
                centre.x=originalX;
                Check(editor.Grid.zones.Count==15&&editor.Grid.objects.Count(o=>o.Type=="flag")==13,"grid flags");
                editor=new OzMapRetouch(source);
                Apply(()=>editor.Shift(new P(31,40),new P(36,40)));
                Check(editor.Grid.ClassAt(36,40)==ZClass.Road&&editor.Grid.ClassAt(37,40)==ZClass.Road
                    &&editor.Grid.ClassAt(31,40)==ZClass.Ground,"two-tile section");
                Apply(()=>editor.Patch(new P(13,25),new P(16,26),"Add rocks"));
                Apply(()=>editor.Patch(new P(22,25),new P(23,26),"Slow water"));
                Apply(()=>editor.Move(new P(13,25),new P(20,25),false));
                Check(editor.Grid.objects.Count(o=>o.Type=="rock")==4,"shoreline clip");
                Apply(()=>editor.Place(new P(25,27),"howitzer","neutral"));
                Apply(()=>editor.Move(new P(25,27),new P(24,22),false));
                var snapshot=JsonUtility.ToJson(editor.Map);
                try{editor.Change(()=>editor.Place(new P(24,22),"jeep","neutral"));}
                catch(InvalidOperationException){}
                Check(snapshot==JsonUtility.ToJson(editor.Map),"collision rollback");
                Apply(()=>editor.Move(new P(24,22),new P(24,22),true));
                Apply(()=>editor.Place(new P(14,39),"grenades","neutral"));
                Apply(()=>editor.Move(new P(7,8),new P(10,9),false));
                Apply(()=>editor.Move(new P(43,6),new P(43,5),false));
                Check(JsonUtility.ToJson(source)==src,"library source unchanged");
                Check(editor.Map.MatchGrid()!=null,"match grid");

                Apply(()=>editor.PlacePair(new P(24,35),"gun","neutral",true));
                Check(editor.Grid.objects.Any(v=>v.Type=="gun"&&v.x==70&&v.y==59),"mirrored two-tile weapon");
                var fork=OzMapRetouch.Copy(editor.Map);
                fork.id=fork.grid.file="PM00000000000000000001";
                fork.title="Editor fork";
                editor.Saved(fork);
                Check(!editor.Dirty&&editor.CanUndo,"save preserves undo");
                editor.History(false);
                Check(editor.Dirty&&editor.Map.id==fork.id&&editor.Grid.file==fork.id,"undo stays on fork");
                editor.History(true);
                Check(!editor.Dirty&&editor.Map.title=="Editor fork","redo to checkpoint");
                Apply(()=>editor.ChangeOwner(new P(24,35),"blue"));
                Check(editor.At(new P(24,35)).owner=="blue","change owner");
                Apply(()=>editor.PatchPair(new P(5,25),new P(6,26),"Slow water",true));
                Check(editor.Grid.ClassAt(90,70)==ZClass.Water,"mirror terrain");
                Apply(()=>editor.PatchPair(new P(5,25),new P(6,26),"Dry ground",true));
                Apply(()=>editor.ChangeOwner(new P(24,35),"neutral"));
                Apply(()=>editor.Slot(false,false,0,"jeep"));
                Apply(()=>editor.Slot(true,true,0,"gun"));
                Apply(()=>editor.Map.title="New draft");
                Apply(()=>editor.DrawRoad(new P(9,53),new P(17,58)));
                Check(editor.Grid.ClassAt(18,59)==ZClass.Road&&editor.Grid.ClassAt(16,56)==ZClass.Ground,
                    "right angle and two-tile width");
                var elbow=(int[])editor.Grid.classes.Clone();
                Apply(()=>editor.Shift(new P(12,53),new P(12,50)));
                Apply(()=>editor.Shift(new P(12,50),new P(12,53)));
                Check(editor.Grid.classes.SequenceEqual(elbow),"returning a bend leaves no stub");
                // Two perpendicular lanes offset by exactly one road width.
                editor=new OzMapRetouch(source);
                Apply(()=>editor.DrawRoad(new P(9,53),new P(21,53)));
                Apply(()=>editor.DrawRoad(new P(19,50),new P(19,53)));
                Apply(()=>editor.DrawRoad(new P(21,53),new P(21,60)));
                var staggered=(int[])editor.Grid.classes.Clone();
                Apply(()=>editor.Shift(new P(12,53),new P(12,57)));
                Check(editor.Grid.ClassAt(19,55)==ZClass.Ground&&editor.Grid.ClassAt(21,55)==ZClass.Road,
                    "reuse adjacent two-tile approach");
                Apply(()=>editor.Shift(new P(12,57),new P(12,53)));
                Check(editor.Grid.classes.SequenceEqual(staggered),"staggered junction round trip");
                bool blockedExit=false;
                try{editor.Change(()=>editor.Patch(new P(47,20),new P(48,21),"Slow water"));}
                catch(InvalidOperationException){blockedExit=true;}
                Check(blockedExit,"fort apron");
                // The synthetic river and road fixtures below write classes directly.
                // Exercise the real painted-ground transition before preparing bare terrain.
                if(OzPortfolioGenerator.AutoDetails)
                {
                    editor=new OzMapRetouch(source);
                    var details=editor.BrushMask("Lift detail");
                    Check(details.Count>0 && details.IsSubsetOf(editor.BrushMask("Tile",mirror:true)),
                        "generated scenery must be editable on both sides");
                    var p=details.OrderBy(t=>t.y).ThenBy(t=>t.x).First();
                    var original=editor.Grid.tiles.ToArray();
                    editor.Change(()=>editor.Stroke(new[]{p},"Slow water"));
                    Check(!editor.HasDetail(p)&&editor.Grid.ClassAt(p.x,p.y)==ZClass.Water,"replace generated scenery");
                    editor.History(false);
                    Check(original.SequenceEqual(editor.Grid.tiles),"restore generated scenery");
                    editor.Change(()=>editor.Stroke(details,"Lift detail"));
                    source=editor.Map;
                }
                var grid=source.grid;
                // Keep randomized flags outside the synthetic double lane.
                foreach(var obj in grid.objects.Where(v=>v.Type=="flag"&&v.y==18&&v.x<30))obj.x=26;
                void Road(int x,int y)=>grid.classes[x+y*grid.width]=(int)ZClass.Road;
                Road(12,12);Road(50,13);
                var pairedRoads=new OzMapRetouch(source);
                pairedRoads.Grid.classes[83+83*96]=(int)ZClass.Road;
                pairedRoads.Grid.classes[20+12*96]=(int)ZClass.Road;
                var mirroredRoads=new OzMapRetouch.RoadReport(pairedRoads,P.zero,new P(95,95),true);
                var pairedEnd=mirroredRoads.Remaining.Single(s=>s.Cells[0]==new P(12,12));
                Check(pairedEnd.Paired&&pairedEnd.CanApply&&mirroredRoads.Remaining.Any(s=>s.Cells[0]==new P(20,12)&&!s.CanApply),
                    "only paired road defects can be removed in mirror mode");
                pairedRoads.Change(()=>mirroredRoads.Apply(pairedRoads,pairedEnd));
                Check(pairedRoads.Grid.ClassAt(12,12)==ZClass.Ground&&pairedRoads.Grid.ClassAt(83,83)==ZClass.Ground&&
                    pairedRoads.Grid.ClassAt(20,12)==ZClass.Road&&pairedRoads.Grid.ClassAt(50,13)==ZClass.Road,
                    "paired road repair preserves unrelated tiles and protected fort tiles");
                for(int y=15;y<=24;y++)
                {
                    Road(15,y);Road(16,y);Road(21,y);Road(22,y);
                    if(y<=16||y>=23)for(int x=17;x<=20;x++)Road(x,y);
                }
                editor=new OzMapRetouch(source);
                Check(!editor.Scan(new P(21,18),new P(22,20),false).Any(),"partial rectangle preserves full lane");
                Check(editor.Scan(new P(21,19),new P(21,19),true).Count==12,"manual section expansion");
                var selection=editor.Scan(new P(10,10),new P(24,25),false);
                Check(selection.Contains(new P(12,12))&&!selection.Contains(new P(50,13)),"bounded scan");
                Check(selection.Contains(new P(21,19))&&!selection.Contains(new P(15,19)),"parallel road");
                var loops=new OzMapRetouch(source);
                foreach(var obj in loops.Grid.objects.Where(v=>v.Type=="flag"&&v.y==77&&v.x>65))obj.x=69;
                for(int y=15;y<=24;y++)for(int x=15;x<=22;x++)
                    if(grid.ClassAt(x,y)==ZClass.Road)loops.Grid.classes[(95-x)+(95-y)*96]=(int)ZClass.Road;
                var loopReport=new OzMapRetouch.RoadReport(loops,new P(15,15),new P(22,24),true);
                var doubles=loopReport.Remaining.Where(s=>s.Kind=="Double road").ToArray();
                Debug.Log($"[Retouch parallel] {doubles.Length} double roads in one loop, {doubles.Count(s=>s.Paired)} paired");
                Check(doubles.Length==1&&doubles[0].Paired&&doubles[0].CanApply,"one symmetric double lane without a cross cut");
                Check(doubles[0].Cells.Length==36&&doubles[0].Partner.Cells.Length==36,"trim both unused crossbars");
                Check(!loops.Scan(new P(21,17),new P(22,22),false).Any(),"partial scan cannot strand the crossbars");
                var loopBefore=JsonUtility.ToJson(loops.Map);
                loops.Change(()=>loopReport.Apply(loops));
                Check(loops.Grid.ClassAt(21,19)==ZClass.Ground&&loops.Grid.ClassAt(74,76)==ZClass.Ground&&
                    loops.Grid.ClassAt(15,19)==ZClass.Road&&loops.Grid.ClassAt(80,76)==ZClass.Road,"retain both through lanes");
                loops.History(false);
                Check(loopBefore==JsonUtility.ToJson(loops.Map),"paired loop undo");
                for(int y=15;y<=16;y++)for(int x=23;x<=26;x++)loops.Grid.classes[x+y*96]=(int)ZClass.Road;
                var approach=loops.Scan(new P(15,15),new P(22,24),false);
                Check(!approach.Contains(new P(21,19))&&approach.Contains(new P(15,19)),
                    "prefer the lane connected to the rest of the road network");
                for(int y=15;y<=16;y++)for(int x=11;x<=14;x++)loops.Grid.classes[x+y*96]=(int)ZClass.Road;
                var joined=loops.Scan(new P(15,15),new P(22,24),false);
                Check(joined.Contains(new P(21,19))&&!joined.Contains(new P(21,16))&&joined.Contains(new P(21,23)),
                    "only trim a crossbar with no other junction");
                var report=new OzMapRetouch.RoadReport(editor,new P(10,10),new P(24,25));
                var isolated=report.Remaining.Single(s=>s.Kind=="Isolated");
                foreach(var s in report.Remaining)s.Selected=s==isolated;
                foreach(var s in report.Remaining)s.Selected=s!=isolated;
                Apply(()=>report.Apply(editor,isolated));
                report.Refresh(editor);
                Check(!isolated.Available&&report.Remaining.Any(s=>s.Kind=="Double road"),"partial report");
                editor.History(false);
                report.Refresh(editor);
                Check(isolated.Available,"undo restores report item");
                editor.History(true);
                report.Refresh(editor);
                foreach(var s in report.Remaining)s.Selected=true;
                Apply(()=>report.Apply(editor));
                report.Refresh(editor);
                Check(!report.Remaining.Any(),"finish original report");
                Check(editor.Grid.ClassAt(50,13)==ZClass.Road,"outside rectangle untouched");

                for(int x=0;x<grid.width;x++)for(int y=35;y<40;y++)
                    grid.classes[x+y*grid.width]=(int)ZClass.DeepWater;
                for(int y=35;y<40;y++){Road(48,y);Road(49,y);}
                grid.objects.Add(new ZMapData.Obj{ot=2,oid=6,kind="building:bridge_vert",
                    owner="neutral",x=47,y=35,health_percent=100});
                editor=new OzMapRetouch(source);
                Apply(()=>editor.Toggle(new P(48,36)));
                Check(editor.Access=="Repair required","last bridge may start destroyed");
                var adviceCopy=JsonUtility.ToJson(editor.Map);
                var suggestions=editor.BalanceAdvice().ToArray();
                Check(adviceCopy==JsonUtility.ToJson(editor.Map),"balance advice never edits the draft");
                Debug.Log($"[Retouch] {grid.planet} opening proposals: {suggestions.Length}");
                var noCranes=OzMapRetouch.Copy(editor.Map);
                noCranes.grid.objects.RemoveAll(o=>o.Type=="crane");
                var repair=new OzMapRetouch(noCranes);
                var banks=new OzMapRetouch.RoadReport(repair,P.zero,new P(95,95));
                var fixes=banks.Remaining.Where(s=>s.Crane).ToArray();
                var ends=banks.Remaining.Where(s=>s.Kind=="Short end").SelectMany(s=>s.Cells).ToHashSet();
                Check(!ends.Overlaps(OzPortfolioGenerator.Approaches(repair.Grid))&&ends.Contains(new P(31,33)),
                    "protect the bridge approach but report the unconnected bank spur");
                Check(fixes.Length==2&&fixes.All(s=>s.CanApply),"repair access on both banks");
                banks.SetMirror(repair,true);
                Check(banks.Remaining.Where(s=>s.Crane).All(s=>!s.CanApply),"asymmetric bridge remains locate-only");
                banks.SetMirror(repair,false);
                var pairedRiver=OzMapRetouch.Copy(noCranes);
                var oppositeDeck=JsonUtility.FromJson<ZMapData.Obj>(JsonUtility.ToJson(pairedRiver.grid.objects.Single(OzMapRetouch.Bridge)));
                oppositeDeck.x=45;oppositeDeck.y=56;
                pairedRiver.grid.objects.Add(oppositeDeck);
                for(int y=35;y<40;y++)for(int x=0;x<96;x++)
                    pairedRiver.grid.classes[95-x+(95-y)*96]=pairedRiver.grid.classes[x+y*96];
                var pairedBanks=new OzMapRetouch(pairedRiver);
                var pairedReport=new OzMapRetouch.RoadReport(pairedBanks,P.zero,new P(95,95),true);
                var pairs=pairedReport.Remaining.Where(s=>s.Crane).ToArray();
                Check(pairs.Length==2&&pairs.All(s=>s.Paired&&s.CanApply),"two distinct paired crane sites");
                var beforePair=JsonUtility.ToJson(pairedBanks.Map);
                pairedBanks.Change(()=>pairedReport.Apply(pairedBanks,pairs[0]));
                pairedReport.Refresh(pairedBanks);
                Check(pairedReport.Remaining.Count(s=>s.Crane)==1&&pairedBanks.Grid.objects.Count(o=>o.Type=="crane")==2,
                    "one repair resolves only the matching pair of banks");
                pairedBanks.History(false);
                pairedReport.Refresh(pairedBanks);
                Check(JsonUtility.ToJson(pairedBanks.Map)==beforePair&&pairedReport.Remaining.Count(s=>s.Crane)==2,
                    "one undo restores the entire crane pair");
                foreach(var s in pairedReport.Remaining)s.Selected=s.Crane;
                pairedBanks.Change(()=>pairedReport.Apply(pairedBanks));
                pairedReport.Refresh(pairedBanks);
                Check(!pairedReport.Remaining.Any(s=>s.Crane)&&pairedBanks.Grid.objects.Count(o=>o.Type=="crane")==4,
                    "mirrored batch handles each bank exactly once");
                var crossings=OzMapRetouch.Copy(noCranes);
                var river=crossings.grid;
                river.objects.Add(new ZMapData.Obj{ot=2,oid=6,kind="building:bridge_vert",
                    owner="neutral",x=57,y=35,health_percent=0});
                for(int y=35;y<40;y++)
                    river.classes[58+y*river.width]=river.classes[59+y*river.width]=(int)ZClass.Road;
                // The first crane can reach either north bank. Only the second is restricted.
                foreach(int x in new[]{52,39})
                    river.objects.Add(new ZMapData.Obj{ot=4,oid=6,kind="vehicle:crane",
                        owner="neutral",x=x,y=33,health_percent=100});
                var nearby=new OzMapRetouch(crossings);
                var multiple=new OzMapRetouch.RoadReport(nearby,P.zero,new P(95,95));
                Check(multiple.Remaining.Count(s=>s.Crane)==2&&multiple.Remaining.Where(s=>s.Crane).All(s=>s.Cells[0].y==40),
                    "assign shared cranes to distinct banks");
                river.objects.RemoveAt(river.objects.Count-1);
                var local=new OzMapRetouch.RoadReport(new OzMapRetouch(crossings),new P(55,24),new P(63,34));
                Check(local.Remaining.Count(s=>s.Crane)==1,"area scan respects a closer bank outside");
                var originalSite=fixes[0].Cells[1];
                repair.Change(()=>repair.Place(originalSite,"jeep","neutral"));
                banks.Refresh(repair);
                Check(fixes[0].Available&&fixes[0].CanApply&&fixes[0].Cells[1]!=originalSite,"reroute a blocked proposal");
                repair.History(false);banks.Refresh(repair);
                Check(fixes[0].Cells[1]==originalSite,"undo restores suggested site");
                foreach(var fix in fixes)repair.Change(()=>banks.Apply(repair,fix));
                banks.Refresh(repair);
                Check(!banks.Remaining.Any(s=>s.Crane)&&repair.Grid.objects.Count(o=>o.Type=="crane")==2,"one crane per bank");
                repair.History(false);banks.Refresh(repair);
                Check(banks.Remaining.Count(s=>s.Crane)==1,"undo only last bank");
                if(saveFixtures&&biome==3)SaveFixture(editor.Map,"Editor Jungle Crossing");
                Apply(()=>editor.Toggle(new P(48,36)));
                Check(editor.Access=="Open","bridge restored");
                Apply(()=>editor.Move(new P(48,36),new P(55,36),false));
                Check(editor.Grid.ClassAt(48,36)==ZClass.DeepWater&&editor.Grid.ClassAt(55,36)==ZClass.Road&&
                    editor.Grid.ClassAt(56,36)==ZClass.Road&&editor.Grid.ClassAt(55,33)==ZClass.Road&&
                    editor.Grid.ClassAt(55,41)==ZClass.Road,"move bridge, restore river and both approaches");
                // Infantry can swim to either end. Neither approach admits a crane.
                for(int x=0;x<grid.width;x++)
                    foreach(int y in new[]{33,41})grid.classes[x+y*grid.width]=(int)ZClass.Water;
                editor=new OzMapRetouch(source);
                Check(editor.Access=="Open","intact deck reachable on foot");
                Apply(()=>editor.Toggle(new P(48,36)));
                Check(editor.Access=="Auto repair only","inaccessible crane still allows timed repair");
                var settings=Resources.Load<TextAsset>("OpenZ/default_settings").text;
                var world=ZWorld.Create(settings,JsonUtility.ToJson(editor.Map.MatchGrid()),1);
                var deck=world.Objects.Single(o=>o.IsBridge);
                Check(deck.Destroyed && deck.DoAutoRepair,"repair scheduled by simulation");
                Check(!world.Path.TilePassable(48,36,true),"destroyed deck blocked");
                double deadline=deck.NextAutoRepairTime;
                while(world.Time<=deadline && deck.Destroyed)
                {
                    world.Events.Clear();
                    world.Tick(1d/30);
                }
                Check(!deck.Destroyed && world.Path.TilePassable(48,36,true),"deck usable after auto repair");
                Debug.Log($"[Retouch] {grid.planet} restored at {world.Time:F2}s");
                grid.objects.RemoveAt(grid.objects.Count-1);
                for(int y=35;y<40;y++)for(int x=48;x<=49;x++)
                    grid.classes[x+y*grid.width]=(int)ZClass.Impassable;
                Check(new OzMapRetouch(source).Access=="Disconnected","no crossing");
                foreach(int slot in new[]{1,4})
                {
                    var larger=OzPortfolioGenerator.ReserveDraw("RetouchFixture",slot,
                        new OzPortfolioGenerator.DrawOptions{Planet=biome});
                    editor=new OzMapRetouch(larger);
                    Check(editor.Access=="Open"&&editor.Routes.All(route=>route.Count>0),"larger map paths");
                    Apply(()=>editor.PatchPair(new P(14,25),new P(16,26),"Add rocks",true));
                    Check(editor.Grid.objects.Count(o=>o.Type=="rock")==12,"symmetric patch");
                    if(saveFixtures&&biome==0&&slot==1)SaveFixture(editor.Map,"Editor Desert");
                    if(saveFixtures&&biome==2&&slot==4)SaveFixture(editor.Map,"Editor Arctic");
                    Debug.Log($"[Retouch] {larger.id} {larger.grid.planet} {larger.grid.width} {Hash128.Compute(JsonUtility.ToJson(larger.grid))}");
                }
            }
            Debug.Log("[OpenZ] Portfolio editor checks passed on five planets.");
        }
    }
}
#endif
