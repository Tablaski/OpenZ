// OpenZ-VK (GPL-3.0).
#if UNITY_5_3_OR_NEWER
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Obj = OpenZ.Sim.ZMapData.Obj;
using P = UnityEngine.Vector2Int;

namespace OpenZ.Sim
{
    // Editor adapter to the generator's own opening grid. This constructor does
    // not draw a layout, consume a seed or change any map generation choices.
    internal static partial class OzPortfolioGenerator
    {
        internal static IEnumerable<P> Approaches(ZMapData grid) => Layout.Approaches(grid);

        internal static IEnumerable<(P landing,int reach,int[] distance)> RepairRoutes(ZMapData grid,IEnumerable<int> gates)
            =>new Layout(grid,gates).Banks();

        sealed partial class Layout
        {
            internal static IEnumerable<P> Approaches(ZMapData grid)
            {
                foreach(var bridge in grid.objects.Where(OzMapRetouch.Bridge))
                    foreach(var box in BridgeMouths(bridge))
                        foreach(var p in new RectInt(box.X,box.Y,box.W,box.H).allPositionsWithin)
                            yield return p;
            }
            internal Layout(ZMapData grid,IEnumerable<int> gates)
            {
                map=grid;w=map.width;h=map.height;
                required.AddRange(gates);
            }
            internal IEnumerable<(P landing,int reach,int[] distance)> Banks()
            {
                var closed=OpeningObstacles();
                foreach(var hut in map.objects.Where(o=>o.Type=="hut"))
                    foreach(var p in OzMapRetouch.Bounds(hut).allPositionsWithin)closed[Index(p.x,p.y)]=true;
                foreach(var bridge in map.objects.Where(o=>OzMapRetouch.Bridge(o)&&o.health_percent==0))
                {
                    int reach=RepairReach(bridge);
                    var (from,to)=BridgeLandings(bridge);
                    foreach(int k in new[]{from,to})
                    {
                        if(k<0||k>=closed.Length)continue;
                        yield return (new P(k%w,k/w),reach,TravelDistances(closed,new[]{k},weighted:true));
                    }
                }
            }
        }
    }

    public sealed partial class ZWorld
    {
        // Both the 3D preview and the opening adviser must see the same starting army.
        internal static ZWorld PortfolioDeployment(OzPortfolioMap map, ZMapData grid, out int authored)
        {
            var world = Create(Resources.Load<TextAsset>("OpenZ/default_settings").text, JsonUtility.ToJson(grid), 1);
            world.SetSkirmishAlliances(new[] { 0, 1 });
            if (grid.PaintedIce && !world.IceLive) world.IceInit(true);
            authored = world.Objects.Count;
            if (map.HasStartingVehicleSlots)
                foreach (var team in new[] { Team.Red, Team.Blue })
                    world.PlaceSkirmishStartingUnits(team, map.StartingVehicleChoices(team == Team.Blue));
            return world;
        }

        internal void SurveyRepairedBridge(ZObject bridge) => SetBridgeCentre(bridge,false);
    }

    // One transaction per release, including changes to connected terrain.
    internal sealed class OzMapRetouch
    {
        static int MirrorArt(int v)=>v switch {70=>75,75=>70,74=>77,77=>74,_=>v};
        internal OzPortfolioMap Map { get; private set; }
        internal OzPortfolioMap Baseline { get; private set; }
        internal ZMapData Grid => Map.grid;
        readonly List<OzPortfolioMap> past = new(), future = new();
        internal bool CanUndo => past.Count != 0;
        internal bool CanRedo => future.Count != 0;
        internal bool Dirty => Map != Baseline;
        internal string Report { get; private set; }
        internal string Access { get; private set; }
        internal bool Warning { get; private set; }
        internal int Focus;
        internal List<P>[] Routes = new List<P>[2];
        internal static OzPortfolioMap Copy(OzPortfolioMap m) =>
            JsonUtility.FromJson<OzPortfolioMap>(JsonUtility.ToJson(m));
        internal OzMapRetouch(OzPortfolioMap source) : this(source, false) { }
        OzMapRetouch(OzPortfolioMap source, bool isolatedPreview)
        {
            Map = Baseline = isolatedPreview ? source : Copy(source);
            Analyze();
        }
        internal void Saved(OzPortfolioMap saved)
        {
            // History tracks layout changes, not library identities. Undo after
            // Save As must never point a later Save at the original map.
            string previousTitle=Map.title;
            Map = Baseline = Copy(saved);
            foreach (var snapshot in past.Concat(future))
            {
                snapshot.id = snapshot.grid.file = saved.id;
                if(snapshot.title==previousTitle)snapshot.title = saved.title;
                snapshot.matches = saved.matches;
                snapshot.favorite = saved.favorite;
                snapshot.scores = (int[])saved.scores.Clone();
                snapshot.builtWith = 0;
            }
            Analyze();
        }
        internal void History(bool redo)
        {
            var from = redo ? future : past;
            if (from.Count == 0) return;
            (redo ? past : future).Add(Map);
            Map = from[from.Count - 1]; from.RemoveAt(from.Count - 1);
            Analyze();
        }
        internal void Change(Action edit)
        {
            var before = Map;
            int previousFocus=Focus;
            Map = Copy(before);
            try
            {
                edit();
                ValidateDelta(before);
                Require(JsonUtility.ToJson(Map) != JsonUtility.ToJson(before), "Nothing to change here.");
                bool broken=Access=="Disconnected";
                Analyze();
                Require(broken||Access!="Disconnected","No route even after bridge repairs.");
            }
            catch { Map = before; Focus=previousFocus; Analyze(); throw; }
            past.Add(before);
            if (past.Count > 64) past.RemoveAt(0);
            future.Clear();
        }
        static void Require(bool ok, string error)
        {
            if (!ok) throw new InvalidOperationException(error);
        }
        static readonly P[] Steps = { P.right, P.left, P.up, P.down };
        int Index(P p) => p.x + Grid.width * p.y;
        bool Inside(P p) => p.x >= 0 && p.y >= 0 && p.x < Grid.width && p.y < Grid.height;
        bool Road(P p) => Grid.ClassAt(p.x,p.y) == ZClass.Road;
        bool Dry(P p) => Inside(p) && Grid.ClassAt(p.x,p.y) is ZClass.Ground or ZClass.Road;
        internal static bool Bridge(Obj o) => o.ot == 2 && o.oid >= 6;
        static bool Fort(Obj o) => o.ot == 2 && o.oid < 2;
        static bool Rock(Obj o) => o.kind == "map_item:rock";
        static P Point(Obj o) => new(o.x, o.y + (Rock(o) ? 2 : 0));
        internal static RectInt Bounds(Obj o)
        {
            var (w,h) = o.ot == 2 ? ZWorld.BuildingSize(o.Type,o.extra_links) :
                o.ot is 3 or 4 ? (2,2) : (1,1);
            return new RectInt(Point(o),new P(w,h));
        }
        internal static RectInt PlacementBounds(P p,string type)=>Bounds(New(type,"neutral",p));
        internal void Preview(Action edit)
        {
            var original=Map;
            try
            {
                Map=Copy(original);
                edit();
                ValidateDelta(original);
                // Keep pathfinding results and the undo stack separate from hover state.
                var candidate=new OzMapRetouch(Map,isolatedPreview:true);
                Require(candidate.Access!="Disconnected"||Access=="Disconnected","No route even after bridge repairs.");
            }
            finally{Map=original;}
        }
        internal void ValidateSave()
        {
            if (Map.fromGameMap)
            {
                // Change already rejects lost routes, new violations and weakened crossings.
                ValidateDelta(Baseline);
                return;
            }
            Require(Access!="Disconnected","No route even after bridge repairs.");
            foreach(var issue in Violations())throw new InvalidOperationException(issue.reason+" "+issue.at);
            foreach(var bridge in Grid.objects.Where(Bridge))
                Require(WetSides(Grid,bridge)>=4,"Bridge needs four wet rows on both sides.");
        }
        void ValidateDelta(OzPortfolioMap before)
        {
            Require(Grid.planet==before.grid.planet,"Keep the original biome.");
            Require(OzPortfolioMap.ValidGrid(Grid, Map.fromGameMap), "Unsupported layout or object outside map.");
            var issues=Violations().ToList();
            if(issues.Count>0)
            {
                var current=Map;
                try
                {
                    Map=before;
                    var previous=Violations().ToList();
                    foreach(var issue in issues)
                        Require(previous.Remove(issue),issue.reason+" "+issue.at);
                }
                finally{Map=current;}
            }
            ProtectCrossings(before);
            if(!Map.ValidCannonGuards())Map.cannonGuards=Array.Empty<OzPortfolioMap.CannonGuard>();
            Require(Map.startingVehicles==null||Map.startingVehicles.Length==0||
                Map.startingVehicles.Length==OzPortfolioMap.VehicleSlots(Grid).Length,"Reset vehicle defaults first.");
        }
        IEnumerable<(P at,string reason)> Violations()
        {
            foreach(var fort in Grid.objects.Where(Fort))
            {
                int y=fort.y+(fort.owner=="blue"?12:-6);
                var apron=new RectInt(fort.x,y,10,6);
                foreach(var p in Box(apron.min,apron.max-P.one))
                    if(!Dry(p)||Grid.LavaAt(p.x,p.y))yield return (p,"Keep six dry rows outside each fort.");
                var lane=new RectInt(fort.x+4,y,2,6);
                foreach(var v in Grid.objects.Where(v=>(Rock(v)||v.ot==2||v.Type=="hut")&&Bounds(v).Overlaps(lane)))
                    yield return (Point(v),"Leave a two-tile exit for fort vehicles.");
            }
            var deployment=Map.MatchGrid();
            var forts=deployment.objects.Where(Fort).ToList();
            var totals=new Dictionary<ZMapData.Zone,int>();
            foreach(var gun in deployment.objects.Where(o=>o.ot==3))
            {
                var p=Point(gun);
                var zone=Grid.zones.FirstOrDefault(z=>new RectInt(z.x,z.y,z.w,z.h).Contains(p));
                if(zone==null){yield return (p,"Cannon outside a territory.");continue;}
                totals.TryGetValue(zone,out int count);
                if(count>=ZObject.MAX_STORED_CANNONS)yield return (new P(zone.x,zone.y),"Four cannons per territory, including fort turrets.");
                totals[zone]=count+1;
                if(forts.Any(f=>f.owner==gun.owner&&ZWorld.IsFortTurretOffset((p.x-f.x)*ZConst.TILE,(p.y-f.y)*ZConst.TILE)))continue;
                if(!CannonFits(p,zone))
                    yield return (p,"Leave one tile between a cannon and the territory border.");
                if(Box(p,p+P.one).Any(t=>!Dry(t)||Grid.LavaAt(t.x,t.y)))
                    yield return (p,"Cannons need four dry tiles.");
                if(deployment.objects.Any(o=>o!=gun&&o.ot is not (4 or 5)&&Bounds(o).Overlaps(Bounds(gun))))
                    yield return (p,"Cannon overlaps another object.");
            }
        }

        internal P Opposite(P p)=>new(Grid.width-1-p.x,Grid.height-1-p.y);
        bool NorthOfCentre(P twicePosition)=>twicePosition.y<Grid.height-1||
            twicePosition.y==Grid.height-1&&twicePosition.x<=Grid.width-1;
        internal bool North(P p)=>NorthOfCentre(p*2);
        static string Enemy(string team)=>team=="red"?"blue":team=="blue"?"red":team;
        P OppositeAnchor(Obj o)
        {
            var box=Bounds(o);
            return new P(Grid.width-box.xMax,Grid.height-box.y-(Fort(o)?12:box.height));
        }
        static string TwinType(Obj o)=>Fort(o)?o.oid==0?"fort_back":"fort_front":o.Type;
        (P,string,string,int,int,int) ObjectSignature(Obj o,bool opposite=false)=>
            (opposite?OppositeAnchor(o):Point(o),opposite?TwinType(o):o.Type,opposite?Enemy(o.owner):o.owner,
                o.health_percent,o.blevel,o.extra_links);
        internal HashSet<P> Differences()
        {
            var result=new HashSet<P>();
            int Art(int i)=>Grid.tiles?.Length==Grid.classes.Length?Grid.tiles[i]:0;
            for(int i=0;i<Grid.classes.Length;i++)
            {
                int j=Grid.classes.Length-1-i;
                if(Grid.classes[i]!=Grid.classes[j]||Grid.HasLava&&Grid.lava[i]!=Grid.lava[j]||Art(i)!=MirrorArt(Art(j)))
                    result.Add(new P(i%Grid.width,i/Grid.width));
            }
            // An even grid has no single central tile. Only the neutral singleton in
            // the self-opposite territory can occupy either nearest tile on each axis.
            var centre=Grid.zones.FirstOrDefault(z=>2*z.x+z.w==Grid.width&&2*z.y+z.h==Grid.height);
            Obj singleton=null;
            if(centre!=null)
            {
                var rect=new RectInt(centre.x,centre.y,centre.w,centre.h);
                var flags=Grid.objects.Where(o=>o.Type=="flag"&&rect.Contains(Point(o))).Take(2).ToArray();
                if(flags.Length==1&&flags[0].owner=="neutral"&&CentralTile(Point(flags[0])))singleton=flags[0];
            }
            var objects=Grid.objects.Select(o=>ObjectSignature(o)).ToHashSet();
            foreach(var o in Grid.objects)
                if(o!=singleton&&!objects.Contains(ObjectSignature(o,true)))
                    result.Add(Point(o));
            if(!Map.StartingVehicleChoices(false).SequenceEqual(Map.StartingVehicleChoices(true))||
               !Map.FortTurretChoices(false).SequenceEqual(Map.FortTurretChoices(true)))
                result.UnionWith(Grid.objects.Where(Fort).Select(Point));
            foreach(var z in Grid.zones)
                if(!Grid.zones.Any(q=>q.x==Grid.width-z.x-z.w&&q.y==Grid.height-z.y-z.h&&q.w==z.w&&q.h==z.h))
                    result.UnionWith(Box(new P(z.x,z.y),new P(z.x+z.w-1,z.y)));
            return result;
        }
        internal void PairObject(P a,P b,string category,string tool,string owner)
        {
            var item=Pick(a,category);
            Require(item!=null,"Select "+category.ToLowerInvariant()+" only.");
            var other=OppositeAnchor(item);
            var twin=Pick(other,category);
            Require(twin!=null&&Point(twin)==other&&twin.Type==TwinType(item),"No matching partner. Check differences.");
            if(tool=="Owner")
            {
                ChangeOwner(a,owner,category);ChangeOwner(other,Enemy(owner),category);return;
            }
            if(tool=="Bridge"&&(a-b).sqrMagnitude<9)
            {
                Toggle(a);twin.health_percent=item.health_percent;return;
            }
            bool remove=tool=="Remove";
            Require(item!=twin||remove,"A centred object cannot move to two positions.");
            Move(a,b,remove,category);
            if(twin!=item)Move(other,other+a-b,remove,category);
        }
        internal void PairSurface(Action action)
        {
            var before=Copy(Map);
            action();
            var walls=Grid.objects.Where(o=>!Rock(o)).SelectMany(o=>Box(Bounds(o).min,Bounds(o).max-P.one)).ToHashSet();
            var old=before.grid.objects.Where(Rock).Select(Point).ToHashSet();
            var current=Grid.objects.Where(Rock).Select(Point).ToHashSet();
            int Code(ZMapData g,int i)=>g.tiles?.Length==g.classes.Length?g.tiles[i]:0;
            int Heat(ZMapData g,int k)=>g.HasLava?g.lava[k]:0;
            for(int i=0;i<Grid.classes.Length;i++)
            {
                var p=new P(i%Grid.width,i/Grid.width);
                var q=Opposite(p);
                int j=Index(q);
                if(Grid.classes[i]==before.grid.classes[i]&&Code(Grid,i)==Code(before.grid,i)&&Heat(Grid,i)==Heat(before.grid,i)&&current.Contains(p)==old.Contains(p))continue;
                bool rock=current.Contains(p);
                if(Grid.classes[i]==Grid.classes[j]&&MirrorArt(Code(Grid,i))==Code(Grid,j)&&Heat(Grid,i)==Heat(Grid,j)&&rock==current.Contains(q))continue;
                Require(!walls.Contains(q)&&Heat(before.grid,i)==Heat(before.grid,j)&&(!rock||q.y>=2)&&
                    before.grid.classes[i]==before.grid.classes[j]&&old.Contains(p)==old.Contains(q),
                    "Opposite tile blocked or different. Check differences.");
                Paint(q,(ZClass)Grid.classes[i]);
                if(Grid.tiles?.Length==Grid.classes.Length)Grid.tiles[j]=MirrorArt(Grid.tiles[i]);
                if(Grid.HasLava)Grid.lava[j]=Grid.lava[i];
                if(rock){current.Add(q);Grid.objects.Add(New("rock","neutral",q));}
                else if(current.Remove(q))Grid.objects.RemoveAll(o=>Rock(o)&&Point(o)==q);
            }
        }
        internal Obj Pick(P p,string category)
        {
            bool Matches(Obj o)=>category switch
            {
                "Buildings"=>o.ot==2&&!Fort(o)&&!Bridge(o),
                "Forts"=>Fort(o),
                "Flags"=>o.Type=="flag",
                "Bridges"=>Bridge(o),
                "Rocks"=>Rock(o),
                "Robots"=>o.ot==5,
                "Vehicles"=>o.ot==4,
                "Cannons"=>o.ot==3&&!Grid.objects.Any(v=>Fort(v)&&Bounds(v).Contains(Point(o))),
                "Supplies"=>o.Type is "grenades" or "rockets",
                "Decor"=>o.Type=="hut",
                _=>false
            };
            return Grid.objects.FirstOrDefault(o=>Bounds(o).Contains(p)&&Matches(o));
        }
        internal Obj At(P p) => Grid.objects.FirstOrDefault(o=>Bounds(o).Contains(p)) ??
            Grid.objects.Where(o=> (Point(o)-p).sqrMagnitude <= 4).OrderBy(o=>(Point(o)-p).sqrMagnitude).FirstOrDefault();
        static IEnumerable<P> Box(P a,P b)
        {
            for(int y=Math.Min(a.y,b.y); y<=Math.Max(a.y,b.y); y++)
                for(int x=Math.Min(a.x,b.x); x<=Math.Max(a.x,b.x); x++) yield return new P(x,y);
        }
        void Paint(P p,ZClass value)
        {
            int i=Index(p);
            Grid.classes[i]=(int)value;
            if(Grid.tiles?.Length==Grid.classes.Length) Grid.tiles[i]=0;
        }
        HashSet<P> Occupied()
        {
            var set=new HashSet<P>();
            foreach(var o in Grid.objects)
                foreach(var p in Bounds(o).allPositionsWithin) set.Add(p);
            return set;
        }
        internal static void Stamp(HashSet<P> cells,P a,P b,int width,int height)
        {
            int steps=Math.Max(Math.Abs(a.x-b.x),Math.Abs(a.y-b.y));
            for(int i=0;i<=steps;i++)
            {
                var center=P.RoundToInt(Vector2.Lerp(a,b,i/(float)Math.Max(1,steps)));
                for(int y=0;y<height;y++)for(int x=0;x<width;x++)
                {
                    float u=(2*x+1-width)/(float)width,v=(2*y+1-height)/(float)height;
                    if(u*u+v*v<=1)cells.Add(center+new P(x-width/2,y-height/2));
                }
            }
        }
        internal bool HasDetail(P p)=>Inside(p)&&OzPortfolioMap.DetailAt(Grid,Index(p))!=null;
        internal void MoveDetail(P a,P b,bool mirror)
        {
            Require(HasDetail(a),"Drag a painted detail from its base.");
            int code=Grid.tiles[Index(a)];
            var valid=DetailMask(false,mirror);
            void MoveOne(P from,P to)
            {
                Require(HasDetail(from)&&Grid.tiles[Index(from)]==code,"Opposite detail differs.");
                Require(valid.Contains(to)&&!HasDetail(to),"Choose a free tile on dry ground.");
                Grid.tiles[Index(from)]=0;
                Grid.tiles[Index(to)]=code;
            }
            if(mirror)Require(North(a)&&North(b),"Keep both ends in the upper half.");
            MoveOne(a,b);
            if(mirror)MoveOne(Opposite(a),Opposite(b));
        }
        internal void Ravine(P a,P b,bool erase,bool mirror)
        {
            Require(Grid.planet=="jungle","Ravines are only available in Jungle.");
            var area=Box(a,b).ToHashSet();
            bool Gully(P p)=>Inside(p)&&Grid.tiles?.Length==Grid.classes.Length&&
                Grid.tiles[Index(p)] is OzPortfolioMap.GeneratedJungleRavineFloor or 75 or 70 or 77 or 74;
            if(erase)
            {
                var open=new Queue<P>(area.Where(Gully));
                var seen=new HashSet<P>();
                while(open.Count>0)
                {
                    var p=open.Dequeue();
                    if(!Gully(p)||!seen.Add(p))continue;
                    Require(!mirror||North(p),"Select a ravine in the upper half.");
                    Paint(p,ZClass.Ground);
                    foreach(var d in Steps)open.Enqueue(p+d);
                }
                Require(seen.Count>0,"Select an existing ravine.");
                return;
            }
            int w=Math.Abs(b.x-a.x)+1,h=Math.Abs(b.y-a.y)+1;
            bool vertical=h>=w;
            Require(Math.Min(w,h) is >=4 and <=13,"Drag a strip 4 to 13 tiles wide, including both banks.");
            var occupied=Occupied();
            foreach(var p in area)
            {
                Require(!mirror||North(p),"Keep the ravine in the upper half.");
                Require(p.x>0&&p.y>0&&p.x<Grid.width-1&&p.y<Grid.height-1,"Leave a tile at the map edge.");
                Require(Grid.ClassAt(p.x,p.y)==ZClass.Ground&&!occupied.Contains(p),"Ravines need clear ground.");
            }
            if(Grid.tiles?.Length!=Grid.classes.Length)Grid.tiles=new int[Grid.classes.Length];
            foreach(var p in area)
            {
                int offset=vertical?p.x-Math.Min(a.x,b.x):p.y-Math.Min(a.y,b.y);
                Paint(p,ZClass.Impassable);
                Grid.tiles[Index(p)]=offset==0?(vertical?75:77):offset==Math.Min(w,h)-1?(vertical?70:74):OzPortfolioMap.GeneratedJungleRavineFloor;
            }
        }
        static bool BiomeStroke(string mode)=>mode is "Ice" or "Thaw" or "Crust" or "Hot lava" or "Clear lava";
        HashSet<P> SpecialMask(string mode)
        {
            bool ice=mode is "Ice" or "Thaw";
            Require(Grid.planet==(ice?"arctic":"volcanic"),"Choose terrain from this biome.");
            var allowed=new HashSet<P>();
            var busy=Occupied();
            for(int i=0;i<Grid.classes.Length;i++)
            {
                var p=new P(i%Grid.width,i/Grid.width);
                if(busy.Contains(p))continue;
                bool frozen=Grid.tiles?.Length==Grid.classes.Length&&Grid.tiles[i]==ZMapData.FreshIce;
                bool wet=Grid.LavaAt(p.x,p.y);
                var terrain=(ZClass)Grid.classes[i];
                if(mode switch {
                    "Thaw"=>frozen,
                    "Ice"=>!frozen&&terrain is ZClass.Water or ZClass.Ground,
                    "Clear lava"=>wet,
                    _=>wet||terrain==ZClass.Ground
                })allowed.Add(p);
            }
            return allowed;
        }
        internal OzPortfolioMap.Detail[] Palette=>OzPortfolioMap.Palette(Grid.planet);

        HashSet<P> DetailMask(bool erase,bool mirror)
        {
            var allowed=new HashSet<P>();
            var busy=Occupied();
            bool jungle=Grid.planet=="jungle";
            var bridges=Experimental.OzAiTerrainV4.Bridges(Grid);
            if(!erase)foreach(var o in Grid.objects)
            {
                int pad=jungle?2:1, span=jungle?(o.ot==2?6:2):o.ot==2?(o.Type.StartsWith("fort_")?8:5):2;
                for(int y=o.y-pad;y<o.y+span;y++)
                for(int x=o.x-pad;x<o.x+span;x++)busy.Add(new P(x,y));
            }
            for(int i=0;i<Grid.classes.Length;i++)
            {
                var p=new P(i%Grid.width,i/Grid.width);
                if(erase)
                {
                    if(OzPortfolioMap.DetailAt(Grid,i)!=null)allowed.Add(p);
                    continue;
                }
                if(Grid.classes[i]!=(int)ZClass.Ground||Grid.LavaAt(p.x,p.y)||busy.Contains(p))continue;
                if(Grid.tiles?.Length==Grid.classes.Length&&Grid.tiles[i]!=0&&OzPortfolioMap.DetailAt(Grid,i)==null)continue;
                bool clear=true;
                foreach(var bridge in bridges)
                    if(bridge.DistanceOutsideApproaches(2*p.x+1,2*p.y+1)<(jungle?.75f:2)){clear=false;break;}
                if(clear)allowed.Add(p);
            }
            if(mirror&&!erase)allowed.RemoveWhere(p=>!allowed.Contains(Opposite(p)));
            return allowed;
        }
        internal void Dress(P a,P b,int code,int percent,bool mirror)
        {
            var available=DetailMask(percent==0,mirror);
            available.IntersectWith(Box(a,b));
            if(mirror)available.RemoveWhere(p=>!North(p));
            Require(available.Count>0,percent==0?"No painted details here.":"Select open ground away from buildings.");
            if(percent==0){Stroke(available,"Lift detail");return;}
            Require(percent>=1&&percent<=100,"Choose a density from 1 to 100 percent.");
            Require(code==0||Palette.Any(item=>item.Code==code),"Choose a resource from this biome.");
            var random=new System.Random(701+Grid.width*31+Grid.height);
            var order=available.OrderBy(Index).OrderByDescending(p=>
                Mathf.PerlinNoise((2*p.x+1)*.085f+4,(2*p.y+1)*.085f+11)*random.NextDouble());
            int count=Math.Max(1,Mathf.RoundToInt(available.Count*percent/100f));
            Grid.tiles=Grid.tiles?.Length==Grid.classes.Length?Grid.tiles:new int[Grid.classes.Length];
            foreach(var p in order.Take(count))Grid.tiles[Index(p)]=code==0?Palette[random.Next(Palette.Length)].Code:code;
        }
        internal HashSet<P> BrushMask(string mode,string category=null,bool mirror=false)
        {
            if(BiomeStroke(mode))return SpecialMask(mode);
            if(mode is "Tile" or "Lift detail")return DetailMask(mode=="Lift detail",mirror);
            var allowed=new HashSet<P>();
            if(mode is "Forest" or "Thin forest")
            {
                Require(Grid.planet=="jungle","Forest is only available in Jungle.");
                var occupied=Occupied();
                for(int i=0;i<Grid.classes.Length;i++)
                {
                    var p=new P(i%Grid.width,i/Grid.width);
                    bool forest=Grid.tiles?.Length==Grid.classes.Length&&Grid.tiles[i]==OzPortfolioMap.JungleForest;
                    if(mode=="Thin forest"?forest:!forest&&!occupied.Contains(p)&&Grid.classes[i]==(int)ZClass.Ground)
                        allowed.Add(p);
                }
                return allowed;
            }
            var busy=Occupied();
            if(mode=="Eraser"&&category!="Water")allowed.UnionWith(Grid.objects.Where(Rock).Select(Point));
            if(mode=="Eraser"&&category=="Rocks")return allowed;
            for(int y=0;y<Grid.height;y++)for(int x=0;x<Grid.width;x++)
            {
                var p=new P(x,y);
                if(busy.Contains(p)||Grid.LavaAt(x,y))continue;
                if(mode=="Eraser"?category!="Rocks"&&Grid.ClassAt(x,y)==ZClass.Water:
                    Grid.ClassAt(x,y)==ZClass.Ground&&(mode!="Rocks"||y>=2))allowed.Add(p);
            }
            return allowed;
        }
        internal void Stroke(IEnumerable<P> cells,string mode,int detail=0)
        {
            var set=BrushMask(mode);
            set.IntersectWith(cells);
            if(BiomeStroke(mode))
            {
                Require(set.Count>0,"No compatible terrain here.");
                if(mode=="Ice"&&Grid.tiles?.Length!=Grid.classes.Length)Grid.tiles=new int[Grid.classes.Length];
                foreach(var p in set)
                {
                    int heat=mode=="Hot lava"?2:mode=="Crust"?1:0;
                    Paint(p,heat>0?ZClass.Impassable:mode is "Thaw" or "Ice"?ZClass.Water:ZClass.Ground);
                    if(mode=="Ice")Grid.tiles[Index(p)]=ZMapData.FreshIce;
                    if(heat>0&&!Grid.HasLava)Grid.lava=new int[Grid.classes.Length];
                    if(Grid.HasLava)Grid.lava[Index(p)]=heat;
                }
                return;
            }
            if(mode is "Tile" or "Lift detail")
            {
                Require(mode=="Lift detail"||Palette.Any(item=>item.Code==detail),"Choose a resource from this biome.");
                Require(set.Count>0,"No compatible tiles.");
                if(Grid.tiles?.Length!=Grid.classes.Length)Grid.tiles=new int[Grid.classes.Length];
                foreach(var p in set)Grid.tiles[Index(p)]=mode=="Tile"?detail:0;
                if(Grid.tiles.All(t=>t==0))Grid.tiles=null;
                return;
            }
            if(mode is "Forest" or "Thin forest")
            {
                if(Grid.tiles?.Length!=Grid.classes.Length)Grid.tiles=new int[Grid.classes.Length];
                foreach(var p in set)Grid.tiles[Index(p)]=mode=="Forest"?OzPortfolioMap.JungleForest:0;
                return;
            }
            if(mode=="Eraser")Grid.objects.RemoveAll(o=>Rock(o)&&set.Contains(Point(o)));
            foreach(var p in set.OrderBy(Index))
                if(mode=="Rocks"){Paint(p,ZClass.Ground);Grid.objects.Add(New("rock","neutral",p));}
                else Paint(p,mode=="Eraser"?ZClass.Ground:ZClass.Water);
        }
        internal HashSet<P> PickTerrain(P a,P b,bool wand,string category=null)
        {
            var all=category=="Water"&&Grid.planet=="volcanic"?BrushMask("Clear lava"):BrushMask("Eraser",category);
            if(!wand){all.IntersectWith(Box(a,b));return all;}
            var result=new HashSet<P>();
            if(!all.Contains(a))return result;
            var queue=new Queue<P>();
            result.Add(a);queue.Enqueue(a);
            while(queue.Count>0)
            {
                var p=queue.Dequeue();
                foreach(var d in Grid.ClassAt(a.x,a.y)==ZClass.Water||Grid.LavaAt(a.x,a.y)?Steps:Box(-P.one,P.one))
                {
                    var q=p+d;
                    if(all.Contains(q)&&Grid.ClassAt(q.x,q.y)==Grid.ClassAt(a.x,a.y)&&result.Add(q))queue.Enqueue(q);
                }
            }
            return result;
        }
        internal HashSet<P> Reshape(HashSet<P> selected,string action,P delta)
        {
            bool lava=selected.Any(p=>Grid.LavaAt(p.x,p.y));
            string erase=lava?"Clear lava":"Eraser";
            Require(selected.Count>0&&selected.IsSubsetOf(BrushMask(erase)),"Select a terrain area first.");
            var heat=lava?selected.ToDictionary(p=>p,p=>Grid.LavaKind(p.x,p.y)):null;
            var water=selected.Where(p=>Grid.ClassAt(p.x,p.y)==ZClass.Water).ToHashSet();
            var ice=water.Where(p=>Grid.tiles?.Length==Grid.classes.Length&&Grid.tiles[Index(p)]==ZMapData.FreshIce).ToHashSet();
            var rocks=lava?new HashSet<P>():selected.Except(water).ToHashSet();
            if(action=="Grow")
            {
                HashSet<P> Fringe(HashSet<P> cells,string mode)
                {
                    var fringe=cells.SelectMany(p=>Steps.Select(step=>p+step)).ToHashSet();
                    fringe.IntersectWith(BrushMask(mode));return fringe;
                }
                if(lava)
                {
                    var fringe=Fringe(selected,"Slow water");
                    foreach(var p in fringe)
                    {
                        // Only the original neighbours contribute to the new rim.
                        int kind=Steps.Select(d=>p+d).Where(selected.Contains).Min(q=>heat[q]);
                        heat.Add(p,kind);
                    }
                    foreach(var group in fringe.GroupBy(p=>heat[p]))Stroke(group,group.Key==1?"Crust":"Hot lava");
                    return heat.Keys.ToHashSet();
                }
                var wet=Fringe(water,"Slow water");
                var stone=Fringe(rocks,"Rocks");
                var conflict=wet.Intersect(stone).ToArray();
                wet.ExceptWith(conflict);stone.ExceptWith(conflict);
                if(ice.Count>0&&ice.Count==water.Count)ice.UnionWith(wet);
                water.UnionWith(wet);rocks.UnionWith(stone);
            }
            else
            {
                Stroke(selected,erase);
                if(action=="Erase")return new HashSet<P>();
                int x=selected.Min(p=>p.x),y=selected.Min(p=>p.y);
                int h=selected.Max(p=>p.y)-y,w=selected.Max(p=>p.x)-x;
                int left=x+(w-h)/2,top=y+(h-w)/2;
                P Target(P p)=>action=="Rotate"?new P(left+h-p.y+y,top+p.x-x):p+delta;
                if(lava)
                {
                    var moved=selected.Select(Target).ToHashSet();
                    Require(moved.IsSubsetOf(BrushMask("Slow water")),"Blocked. Move the selection onto clear ground.");
                    foreach(var group in selected.GroupBy(p=>heat[p]))
                        Stroke(group.Select(Target),group.Key==1?"Crust":"Hot lava");
                    return moved;
                }
                ice=ice.Select(Target).ToHashSet();water=water.Select(Target).ToHashSet();
                rocks=rocks.Select(Target).ToHashSet();
                Require(water.IsSubsetOf(BrushMask("Slow water"))&&rocks.IsSubsetOf(BrushMask("Rocks")),
                    "Blocked. Move the selection onto clear ground.");
            }
            Stroke(water,"Slow water");Stroke(rocks,"Rocks");
            foreach(var p in ice)Grid.tiles[Index(p)]=ZMapData.FreshIce;
            water.UnionWith(rocks);return water;
        }

        bool CentralTile(P p)=>Math.Abs(2*p.x+1-Grid.width)<=1&&Math.Abs(2*p.y+1-Grid.height)<=1;
        internal void Regrid(int columns,int rows,bool mirror=false)
        {
            Require(columns>0&&rows>0&&columns*rows is >=2 and <=64,"Choose between 2 and 64 territories.");
            int Edge(int i,int length,int count)=>i*2>count?length-Edge(count-i,length,count):i*length/count;
            var zones=new List<ZMapData.Zone>();
            for(int j=0;j<rows;j++)for(int i=0;i<columns;i++)
            {
                int x=Edge(i,Grid.width,columns),y=Edge(j,Grid.height,rows);
                zones.Add(new ZMapData.Zone{x=x,y=y,w=Edge(i+1,Grid.width,columns)-x,h=Edge(j+1,Grid.height,rows)-y});
            }
            Grid.zones=zones;
            SettleFlags(mirror);
        }
        internal void ResizeBorder(P a,P b,bool mirror=false)
        {
            bool vertical=Math.Abs(b.x-a.x)>=Math.Abs(b.y-a.y);
            int length=vertical?Grid.width:Grid.height;
            int start=vertical?a.x:a.y,cross=vertical?a.y:a.x,delta=vertical?b.x-a.x:b.y-a.y;
            int Lo(ZMapData.Zone z)=>vertical?z.x:z.y;
            int Hi(ZMapData.Zone z)=>Lo(z)+(vertical?z.w:z.h);
            int Side(ZMapData.Zone z)=>vertical?z.y:z.x;
            int End(ZMapData.Zone z)=>Side(z)+(vertical?z.h:z.w);
            var edges=Grid.zones.Where(z=>Side(z)<=cross&&cross<End(z)).Select(Hi)
                .Where(e=>e<length).OrderBy(e=>Math.Abs(e-start)).ToList();
            Require(edges.Count>0,"No divider here. Use Rebuild grid.");
            int edge=edges[0],lo=cross,hi=cross+1;
            // Expand across T junctions so an edge never leaves a gap.
            var group=new HashSet<ZMapData.Zone>();
            bool changed;
            do
            {
                changed=false;
                foreach(var z in Grid.zones)
                    if((Lo(z)==edge||Hi(z)==edge)&&Side(z)<hi&&End(z)>lo&&group.Add(z))
                    {lo=Math.Min(lo,Side(z));hi=Math.Max(hi,End(z));changed=true;}
            }while(changed);
            var opposite=group.Select(z=>MirrorZone(z)).ToHashSet();
            Require(edge*2!=length||!opposite.Overlaps(group),"Centre divider is fixed by symmetry.");
            foreach(var z in Grid.zones)
            {
                int Shift(int e)=>(group.Contains(z)&&e==edge?delta:0)-(opposite.Contains(z)&&e==length-edge?delta:0);
                int from=Lo(z)+Shift(Lo(z)),to=Hi(z)+Shift(Hi(z));
                Require(from<to,"Keep both territories open.");
                if(vertical){z.x=from;z.w=to-from;}else{z.y=from;z.h=to-from;}
            }
            SettleFlags(mirror);
        }
        ZMapData.Zone MirrorZone(ZMapData.Zone z)
        {
            var other=Grid.zones.FirstOrDefault(q=>q.x==Grid.width-z.x-z.w&&q.y==Grid.height-z.y-z.h&&q.w==z.w&&q.h==z.h);
            Require(other!=null,"Grid is asymmetric. Rebuild grid first.");return other;
        }
        void SettleFlags(bool mirror)
        {
            Require(OzPortfolioMap.ValidGrid(Grid, Map.fromGameMap),"Territories must cover the entire map.");
            var old=Grid.objects.Where(o=>o.Type=="flag").ToList();
            var forts=Grid.objects.Where(Fort).Select(Bounds).ToArray();
            Grid.objects.RemoveAll(o=>o.Type=="flag");
            var busy=Occupied();
            var open=new List<RectInt>();
            foreach(var z in Grid.zones)
            {
                MirrorZone(z);
                var rect=new RectInt(z.x,z.y,z.w,z.h);
                var home=forts.Where(f=>f.Overlaps(rect)).ToArray();
                Require(home.Length<=1&&home.All(f=>rect.Contains(f.min)&&rect.Contains(f.max-P.one)),
                    "A border would split a fort or put both forts together.");
                if(home.Length==0)open.Add(rect);
            }
            Require(open.Count>0,"Keep at least one flag territory.");
            var flagReachable=new HashSet<P>();Analyze(flagReachable);
            bool Free(P p)=>Dry(p)&&!busy.Contains(p)&&flagReachable.Contains(p);
            var done=new HashSet<RectInt>();
            foreach(var rect in open)
            {
                if(!done.Add(rect))continue;
                if(mirror)
                {
                    var partner=new RectInt(Opposite(rect.max-P.one),rect.size);
                    Require(open.Contains(partner),"A flag territory faces a fort. Check the fort positions.");
                    bool single=partner==rect;
                    done.Add(partner);
                    var candidates=Box(rect.min,rect.max-P.one)
                        .Where(p=>Free(p)&&(single?CentralTile(p):Free(Opposite(p))))
                        .OrderByDescending(p=>old.Any(o=>Point(o)==p))
                        .ThenByDescending(p=>old.Any(o=>Point(o)==Opposite(p)))
                        .ThenBy(p=>((Vector2)p+Vector2.one*.5f-rect.center).sqrMagnitude)
                        .Take(1).ToArray();
                    Require(candidates.Length>0,single?"Clear the centre for the neutral flag.":"No paired flag sites. Widen these territories.");
                    var site=candidates[0];
                    var flag=old.FirstOrDefault(o=>Point(o)==site)??New("flag","neutral",site);
                    if(single)flag.owner="neutral";
                    Grid.objects.Add(flag);
                    if(!single)
                    {
                        var other=old.FirstOrDefault(o=>Point(o)==Opposite(site))??New("flag","neutral",Opposite(site));
                        other.owner=Enemy(flag.owner);
                        Grid.objects.Add(other);
                    }
                    continue;
                }
                var kept=old.FirstOrDefault(o=>rect.Contains(Point(o))&&flagReachable.Contains(Point(o)));
                if(kept!=null){Grid.objects.Add(kept);continue;}
                var sites=Box(rect.min,rect.max-P.one).Where(p=>Dry(p)&&!busy.Contains(p)&&flagReachable.Contains(p))
                    .OrderBy(p=>((Vector2)p+Vector2.one*.5f-rect.center).sqrMagnitude).Take(1).ToArray();
                Require(sites.Length>0,"No accessible flag position. Widen this territory.");
                Grid.objects.Add(New("flag","neutral",sites[0]));
            }
        }
        internal void PatchPair(P a,P b,string mode,bool mirror)
        {
            Patch(a,b,mode);
            if(!mirror)return;
            var corner=new P(Grid.width-1,Grid.height-1);
            Patch(corner-b,corner-a,mode);
        }
        internal void Patch(P a,P b,string mode)
        {
            var busy=Occupied();
            foreach(var p in Box(a,b))
            {
                if(!Inside(p) || busy.Contains(p) || Grid.LavaAt(p.x,p.y)) continue;
                if(mode=="Dry ground" && Grid.ClassAt(p.x,p.y)==ZClass.Water)
                    Paint(p,ZClass.Ground);
                if(Grid.ClassAt(p.x,p.y)!=ZClass.Ground) continue;
                if(mode=="Slow water") Paint(p,ZClass.Water);
                if(mode=="Add rocks" && p.y>=2) Grid.objects.Add(New("rock","neutral",p));
            }
        }
        internal static readonly string[][] Types = {
            new[]{"grenades","rockets","hut","flag"}, OzPortfolioMap.CannonTypes,
            OzPortfolioMap.VehicleTypes, new[]{"grunt","psycho","sniper","tough","pyro","laser"},
            new[]{"radar","repair","robot_factory","vehicle_factory"}
        };
        static Obj New(string type,string owner,P p)
        {
            int ot,oid;
            if(type=="rock"){ot=7;oid=1;}
            else
            {
                int group=Array.FindIndex(Types,v=>v.Contains(type));
                ot=new[]{7,3,4,5,2}[group];
                oid=Array.IndexOf(Types[group],type);
                if(group==0) oid=new[]{2,3,4,0}[oid];
                if(group==4) oid+=2;
            }
            string category=ot switch {2=>"building",3=>"cannon",4=>"vehicle",5=>"robot",_=>"map_item"};
            return new Obj{ot=ot,oid=oid,kind=category+":"+type,owner=owner,x=p.x,y=p.y-(type=="rock"?2:0),health_percent=100};
        }
        void CheckSpace(Obj o)
        {
            var r=Bounds(o);
            foreach(var p in r.allPositionsWithin)
                Require(Dry(p) && (o.ot!=2 || !Road(p)), "Choose free dry ground.");
            Require(!Grid.objects.Any(v=>v!=o && Bounds(v).Overlaps(r)), "Occupied space.");
        }
        internal void PlacePair(P p,string type,string owner,bool mirror)
        {
            Place(p,type,owner);
            if(!mirror)return;
            var bounds=Bounds(Grid.objects.Last());
            var reflected=new P(Grid.width-bounds.xMax,Grid.height-bounds.yMax);
            if(reflected==p&&owner=="neutral")return;
            Place(reflected,type,
                Enemy(owner));
        }
        internal void Place(P p,string type,string owner)
        {
            var item=New(type,owner,p);
            if(type=="flag")
            {
                var home=Grid.zones.Select(z=>new RectInt(z.x,z.y,z.w,z.h)).FirstOrDefault(z=>z.Contains(p));
                Require(home.Contains(p)&&!Grid.objects.Any(v=>(v.Type=="flag"||Fort(v))&&home.Contains(Point(v))),
                    "Move the existing flag or choose a territory without a flag or fort.");
            }
            if(owner!="neutral")ManualDeployment(item);
            CheckSpace(item);
            Grid.objects.Add(item);
            Map.authoredPickups=true;
        }
        void ManualDeployment(Obj item)
        {
            if(item.ot!=4 && !(item.ot==5 && Map.startingVehicleSlots?.Length==8))return;
            Require((Map.startingVehicles?.Length is null or 0)&&Map.vehicleChoice==0,"Reset vehicle defaults first.");
            if(!Map.HasStartingVehicleSlots)return;
            Require(Map.startingVehicleSlots.All(string.IsNullOrEmpty),"Custom army active. Use Starting slots.");
            // Empty slots hide the generator's defaults. Switching to manual placement
            // must keep the same visible army, including any unaffected robot squads.
            Grid.objects.RemoveAll(o=>o!=item&&Map.SuppressedBySlots(o));
            Map.startingVehicleSlots=null;
        }
        internal void ChangeOwner(P p,string owner,string category=null)
        {
            var item=category==null?At(p):Pick(p,category);
            Require(item!=null&&item.ot is 3 or 4 or 5,"Choose a cannon, vehicle or squad.");
            Require(!Grid.objects.Any(v=>Fort(v)&&Bounds(v).Contains(Point(item))),"Use Fort turrets.");
            ManualDeployment(item);
            item.owner=owner;
            Map.authoredPickups=true;
        }
        internal void Slot(bool turret,bool blue,int slot,string choice)
        {
            Require(choice==""||Map.ProductionChoices().Contains(choice),"Unavailable at this factory technology.");
            string[] Team(bool side)=>turret?Map.FortTurretChoices(side):Map.StartingVehicleChoices(side);
            var slots=Team(false).Concat(Team(true)).Select(t=>t??"").ToArray();
            slots[slot+(blue?4:0)]=choice;
            if(turret)Map.fortTurretSlots=slots;
            else Map.startingVehicleSlots=slots;
        }
        bool Water(P p)=>Inside(p)&&(Grid.ClassAt(p.x,p.y) is ZClass.Water or ZClass.DeepWater||Grid.LavaAt(p.x,p.y));
        static int WetSides(ZMapData grid,Obj deck)
        {
            P along=deck.oid==6?P.up:P.right,across=deck.oid==6?P.right:P.up;
            bool Water(P p)=>p.x>=0&&p.x<grid.width&&p.y>=0&&p.y<grid.height&&
                (grid.ClassAt(p.x,p.y) is ZClass.Water or ZClass.DeepWater||grid.LavaAt(p.x,p.y));
            return Enumerable.Range(0,deck.extra_links+5).Count(i=>
                Water(Point(deck)+along*i-across)&&Water(Point(deck)+along*i+across*4));
        }
        void ProtectCrossings(OzPortfolioMap before)
        {
            foreach(var deck in Grid.objects.Where(Bridge))
            {
                var old=before.grid.objects.FirstOrDefault(o=>Bridge(o)&&o.x==deck.x&&o.y==deck.y);
                if(old!=null)
                {
                    Require(WetSides(Grid,deck)>=Math.Min(WetSides(before.grid,old),4),"Leave water on both sides of the bridge.");
                }
                else Require(WetSides(Grid,deck)>=4,"Bridge needs four wet rows on both sides.");
                P along=deck.oid==6?P.up:P.right,across=deck.oid==6?P.right:P.up;
                for(int lane=1;lane<=2;lane++)for(int i=1;i<=4;i++)
                    foreach(var j in new[]{-i,deck.extra_links+4+i})
                    {
                        var p=Point(deck)+along*j+across*lane;
                        bool free=Dry(p)&&!Grid.objects.Any(v=>(v.ot==2||Rock(v)||v.Type=="hut")&&Bounds(v).Contains(p));
                        if(!free&&old!=null&&old.extra_links==deck.extra_links&&Inside(p)&&
                            before.grid.ClassAt(p.x,p.y)==Grid.ClassAt(p.x,p.y)&&
                            !Grid.objects.Any(v=>(v.ot==2||Rock(v)||v.Type=="hut")&&Bounds(v).Contains(p)&&
                                !before.grid.objects.Any(o=>o.kind==v.kind&&o.x==v.x&&o.y==v.y)))continue;
                        Require(free,"Leave four clear tiles at each bridge entrance.");
                    }
            }
        }
        internal void Span(P a,P b,bool destroyed=false)
        {
            bool vertical=Math.Abs(b.y-a.y)>=Math.Abs(b.x-a.x);
            P along=vertical?P.up:P.right,across=vertical?P.right:P.up;
            int first=vertical?a.y:a.x,last=vertical?b.y:b.x;
            var origin=a+along*(Math.Min(first,last)-first)-across;
            int length=Math.Abs(last-first)+1;
            Require(length is >=6 and <=34,"Drag from bank to bank, up to 34 tiles.");
            var deck=Grid.objects.FirstOrDefault(o=>Bridge(o)&&Bounds(o).Contains(a));
            var previous=deck==null?new RectInt():Bounds(deck);
            if(deck!=null)
            {
                Require((deck.oid==6)==vertical,"Drag along the bridge to lengthen it.");
                var offset=origin-Point(deck);
                int start=vertical?offset.y:offset.x;
                int left=Math.Min(0,start),right=Math.Max(deck.extra_links+5,start+length);
                origin=Point(deck)+along*left;length=right-left;
                Require(length<=34&&length>deck.extra_links+5,"Extend the deck up to 34 tiles.");
                Grid.objects.Remove(deck);
            }
            else deck=new Obj{ot=2,oid=vertical?6:7,owner="neutral",health_percent=destroyed?0:100,
                kind=vertical?"building:bridge_vert":"building:bridge_horz"};
            var busy=Occupied();
            for(int i=0;i<length;i++)
            {
                var start=origin+along*i;
                if(i>0&&i<length-1)
                    Require(Water(start-across)&&Water(start+across*4),"Follow the river between two banks.");
                for(int j=0;j<4;j++)
                {
                    var q=start+across*j;
                    Require(Inside(q)&&!busy.Contains(q),"Clear the bridge footprint first.");
                    if(i==0||i==length-1)Require(Dry(q)||previous.Contains(q),"Start and end on dry banks.");
                    else Require(previous.Contains(q)||Water(q)||Dry(q),"Invalid deck surface.");
                    Paint(q,j is 1 or 2?ZClass.Road:ZClass.Impassable);
                    if(Grid.HasLava)Grid.lava[Index(q)]=0;
                }
            }
            deck.x=origin.x;deck.y=origin.y;deck.extra_links=length-5;
            Grid.objects.Add(deck);
        }
        internal void Toggle(P p)
        {
            var item=At(p);
            Require(item!=null && Bridge(item),"Click inside a bridge.");
            item.health_percent=item.health_percent==0?100:0;
        }
        // Relocate across a parallel span of identical length. Reconstruct the
        // old channel from the adjacent bank profile instead of leaving a hole.
        void MoveBridge(Obj bridge,P delta)
        {
            bool vertical=bridge.oid==6;
            P along=vertical?P.up:P.right,across=vertical?P.right:P.up;
            int shift=vertical?delta.x:delta.y;
            Require(Math.Abs(shift)>=4,"Drag across the river by at least four tiles.");
            int length=bridge.extra_links+5;
            var origin=Point(bridge);var dest=origin+across*shift;
            var busy=Occupied();
            bool Wet(P p)=>Inside(p)&&((Grid.ClassAt(p.x,p.y) is ZClass.Water or ZClass.DeepWater)||Grid.LavaAt(p.x,p.y));
            bool water=false;
            for(int y=0;y<length;y++)
            {
                var old=origin+along*y;var next=dest+along*y;
                var profile=shift>0?old-across:old+across*4;
                Require(Inside(profile),"No adjacent bank profile.");
                for(int j=0;j<4;j++)
                {
                    var q=next+across*j;
                    Require(Inside(q)&&!busy.Contains(q)&&(Wet(q)||Dry(q)),"Bridge would hit an obstacle.");
                    if(j==1||j==2)Require(Wet(q)==Wet(profile),"Choose a crossing of matching length.");
                    water|=Wet(q);
                }
            }
            Require(water,"Select another river crossing.");
            foreach(var end in new[]{-2,-1,length,length+1})
                foreach(var tile in Box(origin+along*end+across,dest+along*end+across*2)
                    .Concat(Box(origin+along*end+across*2,dest+along*end+across)))
                {
                    Require(Dry(tile)&&!busy.Contains(tile),"Leave both approaches clear.");
                    Paint(tile,ZClass.Road);
                }
            for(int y=0;y<length;y++)
            {
                var old=origin+along*y;var next=dest+along*y;
                var sample=shift>0?old-across:old+across*4;
                for(int j=0;j<4;j++)
                {
                    var previous=old+across*j;var p=next+across*j;
                    Paint(previous,Grid.ClassAt(sample.x,sample.y));
                    Paint(p,j==1||j==2?ZClass.Road:ZClass.Impassable);
                    if(Grid.HasLava){Grid.lava[Index(previous)]=Grid.lava[Index(sample)];Grid.lava[Index(p)]=0;}
                }
            }
            bridge.x=dest.x;bridge.y=dest.y;
        }

        internal void Move(P a,P b,bool remove,string category=null)
        {
            var o=category==null?At(a):Pick(a,category);
            Require(o!=null,"Click an object or a rock group.");
            if(Bridge(o))
            {
                Require(!remove,"Click Bridge to change the deck state.");
                MoveBridge(o,b-a);return;
            }
            var delta=b-a;
            Require(remove||delta!=P.zero,"Drag to a new location.");
            if(Map.SuppressedBySlots(o) || o.owner!="neutral" && o.ot==4 && (Map.startingVehicles?.Length>0 || Map.vehicleChoice!=0))
                throw new InvalidOperationException("Use Starting slots for deployment overrides.");
            if(Rock(o))
            {
                var cluster=PickTerrain(Point(o),Point(o),true,"Rocks");
                Grid.objects.RemoveAll(v=>Rock(v)&&cluster.Contains(Point(v)));
                if(remove)return;
                var busy=Occupied();
                var cells=cluster.Select(p=>p+delta).Where(p=>Inside(p)&&p.y>=2 && Grid.ClassAt(p.x,p.y)==ZClass.Ground&&!Grid.LavaAt(p.x,p.y)&&!busy.Contains(p)).ToList();
                Require(cells.Count>0 && cells.Count*3>=cluster.Count,"Too little space for this group.");
                foreach(var p in cells)Grid.objects.Add(New("rock","neutral",p));
                return;
            }
            var rect=Bounds(o);
            Require(o.ot!=3||!Grid.objects.Any(v=>Fort(v)&&Bounds(v).Contains(Point(o))),"Use Fort turrets.");
            Require(o.ot!=3 || !Grid.objects.Any(v=>Fort(v)&&Bounds(v).Contains(a)),"Use Fort turrets.");
            if(remove)
            {
                Require(!Fort(o)&&o.Type!="flag","Keep forts and territory flags.");
                Grid.objects.Remove(o);
                return;
            }
            var mounts=Grid.objects.Where(v=>Fort(o)&&v.ot==3&&rect.Contains(Point(v))).ToList();
            if(Fort(o)||o.Type=="flag")
            {
                var zone=Grid.zones.First(z=>new RectInt(z.x,z.y,z.w,z.h).Contains(Point(o)));
                var home=new RectInt(zone.x,zone.y,zone.w,zone.h);
                Require(home.Contains(rect.min+delta)&&home.Contains(rect.max+delta-P.one),"Stay in the same territory.");
            }
            Grid.objects.RemoveAll(mounts.Contains);
            if(o.ot==3&&Map.cannonGuards!=null)
                foreach(var guard in Map.cannonGuards.Where(c=>c.cannonX==o.x&&c.cannonY==o.y))
                {
                    guard.cannonX+=delta.x;guard.cannonY+=delta.y;
                }
            o.x+=delta.x;o.y+=delta.y;
            CheckSpace(o);
            if(Fort(o))
            {
                int sign=o.owner=="blue"?1:-1;
                P entry=new(o.x+4,o.y+(sign==1?12:-2));
                var busy=Occupied();
                foreach(var tile in Box(entry,entry+P.right+P.up*(sign*3)))
                    Require(Dry(tile)&&!busy.Contains(tile),"Leave the fort exit clear.");
                // Reconnect only when the old fort actually had a paved approach.
                P old=entry-delta;
                if(Road(old)&&Road(old+P.right))
                {
                    var turn=new P(entry.x,old.y);
                    var path=Box(entry,turn+P.right).Concat(Box(turn,old+P.up*sign))
                        .Concat(Box(turn+P.up*sign,old)).ToHashSet();
                    Require(path.All(p=>Dry(p)&&!busy.Contains(p)),"Move the approach road first.");
                    foreach(var tile in path)Paint(tile,ZClass.Road);
                }
            }
            foreach(var gun in mounts){gun.x+=delta.x;gun.y+=delta.y;Grid.objects.Add(gun);}
        }

        // Roads occupy two adjacent rows or columns, matching Layout.RoadCells.
        internal sealed class Run
        {
            internal P Start,End,Along,Across;
            internal int Length => (End-Start).sqrMagnitude==0 ? 1 : Math.Abs(End.x-Start.x)+Math.Abs(End.y-Start.y)+1;
            internal IEnumerable<P> Cells=>Box(Start,End+Across);
        }
        internal Run Section(P at)
        {
            if(!Road(at))return null;
            var runs=new List<Run>();
            foreach(var d in new[]{P.right,P.up})
            {
                var n=new P(d.y,d.x);
                foreach(var s in new[]{at,at-n})
                {
                    bool Lane(P p)=>Road(p)&&Road(p+n);
                    bool Junction(P p)=>Road(p-n)||Road(p+n*2);
                    if(!Lane(s)||Junction(s))continue;
                    var lo=s;var hi=s;
                    while(Lane(lo-d)&&!Junction(lo-d))lo-=d;
                    while(Lane(hi+d)&&!Junction(hi+d))hi+=d;
                    runs.Add(new Run{Start=lo,End=hi,Along=d,Across=n});
                }
            }
            return runs.OrderByDescending(r=>r.Length).FirstOrDefault();
        }
        internal IEnumerable<(P tile,string text)> BalanceAdvice()
        {
            if(!Warning)yield break;
            // A proposal cannot change an active match, a reviewed plan or the editor's undo history.
            var world=ZWorld.PortfolioDeployment(Map,Map.MatchGrid(),out _);
            var original=world.Objects.ToDictionary(o=>o.Id,o=>new P(o.LocX,o.LocY)/ZConst.TILE);
            world.CompleteOpeningTurrets();
            world.CompleteOpeningMobiles();
            world.BalanceNeutralStartingUnits();
            foreach(var o in world.Objects.Where(o=>o.IsUnit&&!o.IsMinion&&!o.IsFortDefender))
            {
                var cell=new P(o.LocX,o.LocY)/ZConst.TILE;
                string unit=o.Owner+" "+o.Type.Replace('_',' ');
                if(!original.TryGetValue(o.Id,out var from))
                    yield return (cell,"Add "+unit+(o.IsTowerGun?" on the fort":"")+" at "+cell+".");
                else if(from!=cell)
                    yield return (cell,"Move "+unit+" from "+from+" to "+cell+".");
            }
        }
        static bool CannonFits(P p,ZMapData.Zone zone)=>ZWorld.CannonInsideZone(
            p.x*ZConst.TILE,p.y*ZConst.TILE,zone.x*ZConst.TILE,zone.y*ZConst.TILE,zone.w*ZConst.TILE,zone.h*ZConst.TILE);

        void RepairSuggestions(P a,P b,List<Suggestion> report,bool mirror=false)
        {
            var area=new RectInt(a,b-a+P.one);
            var reserved=new HashSet<P>();
            var busy=Occupied();
            bool InScope(P p)=>area.Contains(p)||mirror&&area.Contains(Opposite(p));
            bool Free(P p)=>InScope(p)&&!reserved.Contains(p)&&!HasDetail(p);
            // Keep each bank's own reach, and each gun's own territory. A pair
            // needs one common choice after rotation, not two independent optima.
            var requests=new List<(string kind,P origin,IEnumerable<P> sites,Func<P,bool> valid)>();
            void Propose(string kind,P source,P? site)
            {
                if(site.HasValue)reserved.UnionWith(Box(site.Value,site.Value+P.one));
                report.Add(new Suggestion(kind,site.HasValue?new[]{source,site.Value}:new[]{source}));
            }
            bool MatchingGuns(P p,P q)
            {
                var first=Pick(p,"Cannons");
                var second=Pick(q,"Cannons");
                return first!=null&&second!=null&&ObjectSignature(first,true)==ObjectSignature(second);
            }
            void Allocate()
            {
                var done=new HashSet<(string,P)>();
                foreach(var request in requests)
                {
                    var (kind,origin,sites,_)=request;
                    if(!done.Add((kind,origin)))continue;
                    if(!mirror)
                    {
                        Propose(kind,origin,sites.Cast<P?>().FirstOrDefault());
                        continue;
                    }
                    var other=Opposite(origin)-P.one;
                    var twin=requests.FirstOrDefault(q=>q.kind==kind&&q.origin==other);
                    if(other==origin||twin.valid==null||kind=="Move cannon"&&!MatchingGuns(origin,other))
                    {
                        Propose(kind,origin,null);
                        continue;
                    }
                    bool Both(P p)
                    {
                        var q=Opposite(p)-P.one;
                        var local=area.Contains(origin)?p:q;
                        if(!area.Contains(local)||!area.Contains(local+P.one))return false;
                        return !new RectInt(p,P.one*2).Overlaps(new RectInt(q,P.one*2))&&twin.valid(q);
                    }
                    var site=sites.Where(Both).Cast<P?>().FirstOrDefault();
                    Propose(kind,origin,site);
                    Propose(kind,other,site.HasValue?Opposite(site.Value)-P.one:null);
                    done.Add((kind,other));
                }
            }

            // A generated field gun may touch a border. A move can overlap its own
            // previous footprint, but may never push a second object out of the way.
            foreach(var gun in Grid.objects.Where(o=>o.ot==3))
            {
                var origin=Point(gun);
                if(!InScope(origin)||!InScope(origin+P.one)||Grid.objects.Any(f=>Fort(f)&&Bounds(f).Contains(origin)))continue;
                var zone=Grid.zones.FirstOrDefault(z=>new RectInt(z.x,z.y,z.w,z.h).Contains(origin));
                if(zone==null||CannonFits(origin,zone))continue;
                var old=Bounds(gun);
                bool Valid(P p)=>Free(p)&&Dry(p)&&!Grid.LavaAt(p.x,p.y)&&(!busy.Contains(p)||old.Contains(p));
                bool Fits(P p)=>CannonFits(p,zone)&&Valid(p)&&Valid(p+P.right)&&Valid(p+P.up)&&Valid(p+P.one);
                var sites=Box(new P(zone.x,zone.y),new P(zone.x+zone.w-1,zone.y+zone.h-1))
                    .Where(Fits).OrderBy(p=>(p-origin).sqrMagnitude);
                requests.Add(("Move cannon",origin,sites,Fits));
            }
            if(!Grid.objects.Any(o=>Bridge(o)&&o.health_percent==0)){Allocate();return;}
            var grid=Map.MatchGrid();
            var gates=grid.objects.Where(Fort).Select(o=>Index(Gate(o)));
            var banks=OzPortfolioGenerator.RepairRoutes(grid,gates).ToArray();
            var cranes=grid.objects.Where(o=>o.Type=="crane"&&o.health_percent>0).Select(o=>Index(Point(o))).ToArray();
            // The same minimum-cost assignment as the opening race. Count a crane once,
            // even if the player scans only one of several adjacent crossings.
            var costs=new int[cranes.Length,banks.Length];
            for(int i=0;i<cranes.Length;i++)
                for(int j=0;j<banks.Length;j++)
                {
                    int d=banks[j].distance[cranes[i]];
                    costs[i,j]=d>=0&&d<=banks[j].reach?d:ZWorld.UnreachableOpeningCost;
                }
            var assigned=ZWorld.OpeningAssignment(costs);
            for(int j=0;j<banks.Length;j++)
            {
                var (landing,reach,distance)=banks[j];
                if(assigned[j]!=int.MaxValue||!(area.Contains(landing)||mirror&&area.Contains(Opposite(landing)-P.one)))continue;
                bool Available(P p)=>Free(p)&&!busy.Contains(p);
                bool Clear(P p)=>distance[Index(p)]>=0&&distance[Index(p)]<=reach&&
                    Available(p)&&Available(p+P.right)&&Available(p+P.up)&&Available(p+P.one);
                var sites=Enumerable.Range(0,distance.Length)
                    .Select(i=>new P(i%grid.width,i/grid.width)).Where(Clear)
                    .OrderBy(p=>Math.Abs(distance[Index(p)]*2-reach))
                    .ThenBy(p=>!Box(p-P.one,p+P.one*2).All(Dry))
                    .ThenBy(p=>Box(p,p+P.one).Count(Road));
                requests.Add(("Crane",landing,sites,Clear));
            }
            Allocate();
        }
        static P Gate(Obj fort)=>new(fort.x+4,fort.owner=="blue"?fort.y+12:fort.y-2);
        internal sealed class Suggestion
        {
            internal readonly string Kind;
            internal bool Crane=>Kind=="Crane";
            internal bool Placement=>Crane||Kind=="Move cannon";
            internal P[] Cells;
            // Half turns reverse the ordered endpoints, including those of a hooked spur.
            internal (string,P,P) Key=>(Kind,Cells[0],Placement?Cells[0]:Cells[Cells.Length-1]);
            internal (string,P,P) OppositeKey(OzMapRetouch editor)
            {
                var (kind,first,last)=Key;
                var offset=Placement?P.one:P.zero;
                return (kind,editor.Opposite(last)-offset,editor.Opposite(first)-offset);
            }
            internal Suggestion Partner;
            internal bool Mirror,Secondary,Available=true;
            bool wanted=true;
            internal bool Paired=>Mirror&&Partner!=null&&Partner.Available&&Partner!=this;
            internal bool CanApply=>(!Placement||Cells.Length==2)&&(!Mirror||Partner?.Available==true);
            internal bool Selected
            {
                get=>CanApply&&wanted&&(!Paired||Partner.wanted);
                set{wanted=value;if(Paired)Partner.wanted=value;}
            }
            internal Suggestion(string kind,IEnumerable<P> cells)
            {
                Kind=kind;
                Cells=cells.ToArray();
            }
        }

        // Retain original identities and choices even across undo/redo. New runs
        // enter the report only when the user explicitly scans again.
        internal sealed class RoadReport
        {
            internal readonly P Start,End;
            readonly List<Suggestion> findings=new();
            bool mirror;
            internal IEnumerable<Suggestion> Remaining=>findings.Where(s=>s.Available&&!(s.Paired&&s.Secondary));
            internal int Total=>mirror?findings.Count(s=>!s.Secondary):findings.Count;
            internal RoadReport(OzMapRetouch editor,P a,P b,bool mirror=false)
            {
                Start=P.Min(a,b);End=P.Max(a,b);
                this.mirror=mirror;
                var current=Collect(editor);
                var area=new RectInt(Start,End-Start+P.one);
                findings.AddRange(current.Values.Where(s=>s.Placement?
                    area.Contains(s.Cells[0])&&(s.Crane||area.Contains(s.Cells[0]+P.one)):s.Cells.All(area.Contains)));
                var byKey=findings.ToDictionary(s=>s.Key);
                foreach(var row in findings)
                {
                    row.Mirror=mirror;
                    if(row.Partner!=null)continue;
                    var key=row.OppositeKey(editor);
                    if(!byKey.TryGetValue(key,out var partner))
                    {
                        if(mirror&&current.TryGetValue(key,out var outside))row.Partner=outside;
                        continue;
                    }
                    row.Partner=partner;
                    partner.Partner=row;
                    if(partner!=row)partner.Secondary=true;
                }
            }
            internal void SetMirror(OzMapRetouch editor,bool enabled)
            {
                mirror=enabled;
                foreach(var row in findings)row.Mirror=enabled;
                Refresh(editor);
            }
            Dictionary<(string,P,P),Suggestion> Collect(OzMapRetouch editor)
            {
                var current=new List<Suggestion>();
                editor.RepairSuggestions(Start,End,current,mirror);
                editor.Scan(Start,End,false,current);
                if(mirror&&Start!=editor.Opposite(End))
                    editor.Scan(editor.Opposite(End),editor.Opposite(Start),false,current);
                var result=new Dictionary<(string,P,P),Suggestion>();
                foreach(var row in current)result.TryAdd(row.Key,row);
                return result;
            }
            internal void Refresh(OzMapRetouch editor)
            {
                var byKey=Collect(editor);
                foreach(var row in findings)
                {
                    if(row.Partner?.Partner==null)
                    {
                        row.Partner=null;
                        if(mirror&&byKey.TryGetValue(row.OppositeKey(editor),out var outside))row.Partner=outside;
                    }
                    row.Available=byKey.TryGetValue(row.Key,out var proposal);
                    if(row.Available&&row.Placement)row.Cells=proposal.Cells;
                }
            }
            internal void Apply(OzMapRetouch editor,Suggestion only=null)
            {
                Refresh(editor);
                var chosen=Remaining.Where(s=>only==null?s.Selected:s==only)
                    .SelectMany(s=>s.Paired?new[]{s,s.Partner}:new[]{s}).ToArray();
                Require(chosen.Length>0,"No matching sections. Run the scan again.");
                Require(chosen.All(s=>s.CanApply),mirror?"No matching fix. Expand the scan or disable Mirror.":"Clear space or scan a larger area.");
                editor.Clear(chosen.Where(s=>!s.Placement).SelectMany(s=>s.Cells));
                foreach(var s in chosen.Where(s=>s.Kind=="Move cannon"))editor.Move(s.Cells[0],s.Cells[1],false,"Cannons");
                foreach(var s in chosen.Where(s=>s.Crane))editor.Place(s.Cells[1],"crane","neutral");
            }
        }
        // Follow a dead end back to a parallel through lane. The entire two-tile
        // elbow must detach cleanly at a single edge of the surviving road.
        IEnumerable<P[]> HookedEnds(Run run)
        {
            var n=run.Across;
            foreach(var d in new[]{run.Along,-run.Along})
            {
                var tip=d==run.Along?run.Start:run.End;
                if(Road(tip-d)||Road(tip+n-d))continue;
                var bend=tip+d*run.Length;
                foreach(int side in new[]{-1,1})
                for(int gap=3;gap<=9;gap++)
                {
                    var lane=tip+n*(side*gap);
                    if(!Box(lane,lane+n+d*(run.Length+1)).All(Road))continue;
                    var mouth=bend+n*(side*gap);
                    if(!Road(lane-d)||!Road(lane+n-d))continue;
                    var end=mouth+n*(side>0?-1:2);
                    var cut=run.Cells.Concat(Box(bend+(side>0?P.zero:n),end+d)).ToHashSet();
                    if(!cut.All(Road))continue;
                    var contact=new HashSet<P>{end+n*side,end+n*side+d};
                    if(cut.Any(p=>Steps.Any(step=>Road(p+step)&&!cut.Contains(p+step)&&!contact.Contains(p+step))))continue;
                    yield return cut.OrderBy(p=>Index(p)).ToArray();
                    yield break;
                }
            }
        }
        // Use the pair's centre to make the same choice after a half turn.
        // On a compact loop, do not classify its crossbars as a second pair.
        P[] DoubleLane(Run run,HashSet<P> protectedCells)
        {
            if(run.Length<2)return null;
            var n=run.Across;
            var d=run.Along;
            var left=run.Start-d;var right=run.End+d;
            if(!Road(left)||!Road(right))return null;
            for(int gap=4;gap<=9;gap++)
            {
                if(run.Length+2<gap||run.Length+2==gap&&d==P.right)continue;
                foreach(int sign in new[]{-1,1})
                {
                    var offset=n*(sign*gap);
                    var centre=run.Start+run.End+n+offset;
                    if(!Road(run.Start+offset))continue;
                    var lo=P.Min(P.zero,offset);
                    var hi=P.Max(P.zero,offset)+n;
                    if(!Box(run.Start+offset,run.End+offset+n).All(Road)||
                       !Box(left-d+lo,left+hi).All(Road)||!Box(right+lo,right+d+hi).All(Road))continue;
                    var origin=left-d+lo;
                    var bounds=new RectInt(origin,right+d+hi-origin+P.one);
                    int Connections(P shift)
                    {
                        bool Linked(P a)=>Box(a+shift,a+shift+d+n).Any(p=>Steps.Any(step=>
                            !bounds.Contains(p+step)&&Road(p+step)));
                        return (Linked(left-d)?1:0)+(Linked(right)?1:0);
                    }
                    int links=Connections(P.zero),other=Connections(offset);
                    if(links>other||links==other&&NorthOfCentre(centre)!=(sign<0))continue;
                    var cut=run.Cells.ToHashSet();
                    var keep=Box(left-d+offset,right+d+offset+n).ToHashSet();
                    void TrimEnd(P a,P b)
                    {
                        var end=Box(a+lo,b+hi).Where(p=>!keep.Contains(p)).ToHashSet();
                        if(end.Overlaps(protectedCells)||end.Any(p=>Steps.Any(step=>
                            Road(p+step)&&!end.Contains(p+step)&&!cut.Contains(p+step)&&!keep.Contains(p+step))))return;
                        cut.UnionWith(end);
                    }
                    TrimEnd(left-d,left);
                    TrimEnd(right,right+d);
                    return cut.OrderBy(Index).ToArray();
                }
            }
            return null;
        }
        HashSet<P> ProtectedRoads()
        {
            var cells=Occupied();
            cells.UnionWith(OzPortfolioGenerator.Approaches(Grid));
            foreach(var fort in Grid.objects.Where(Fort))
                foreach(var p in new RectInt(fort.x+4,fort.y+(fort.owner=="blue"?12:-6),2,6).allPositionsWithin)
                    cells.Add(p);
            return cells;
        }
        internal HashSet<P> EraseTarget(P point,bool mirror)
        {
            HashSet<P> SectionAt(P p)
            {
                if(!Road(p))return new HashSet<P>();
                var run=Section(p);
                if(run!=null)return run.Cells.ToHashSet();
                return Steps.Any(d=>Road(p+d))?new HashSet<P>():new HashSet<P>{p};
            }
            var cells=SectionAt(point);
            if(cells.Count==0)return cells;
            if(mirror)
            {
                var other=SectionAt(Opposite(point));
                if(!other.SetEquals(cells.Select(Opposite)))return new HashSet<P>();
                cells.UnionWith(other);
            }
            if(cells.Overlaps(ProtectedRoads()))cells.Clear();
            return cells;
        }
        internal HashSet<P> Scan(P a,P b,bool manual,List<Suggestion> report=null)
        {
            var found=new HashSet<P>();
            var area=new RectInt(Math.Min(a.x,b.x),Math.Min(a.y,b.y),Math.Abs(a.x-b.x)+1,Math.Abs(a.y-b.y)+1);
            var visited=new HashSet<P>();
            var protectedCells=ProtectedRoads();
            if(!manual)
            {
                // A short connector can be visited before its longer dead end.
                // Claim the complete hook before classifying individual sections.
                var checkedRuns=new HashSet<P>();
                foreach(var p in Box(a,b))
                {
                    if(!Road(p)||checkedRuns.Contains(p)||visited.Contains(p))continue;
                    var run=Section(p);
                    if(run==null)continue;
                    checkedRuns.UnionWith(run.Cells);
                    foreach(var hook in HookedEnds(run))
                    {
                        if(hook.Any(visited.Contains))continue;
                        visited.UnionWith(hook);
                        if(hook.Any(q=>protectedCells.Contains(q)||!area.Contains(q)))continue;
                        found.UnionWith(hook);
                        report?.Add(new Suggestion("U spur",hook));
                    }
                }
            }
            foreach(var p in Box(a,b))
            {
                if(!Road(p)||!visited.Add(p))continue;
                var r=Section(p);
                if(r==null)
                {
                    if(!Steps.Any(d=>Road(p+d))&&!protectedCells.Contains(p))
                    {
                        found.Add(p);
                        report?.Add(new Suggestion("Isolated",new[]{p}));
                    }
                    continue;
                }
                visited.UnionWith(r.Cells);
                // Do not cut a lane at the rectangle boundary. Only manual picks expand.
                if(r.Cells.Any(p=>protectedCells.Contains(p)||(!manual&&!area.Contains(p))))continue;
                var d=r.Along;
                var left=r.Start-d;var right=r.End+d;
                bool stub=r.Length<=5 && (!Road(left)||!Road(right));
                if(manual){found.UnionWith(r.Cells);continue;}
                var duplicate=DoubleLane(r,protectedCells);
                if(duplicate!=null)
                {
                    if(!duplicate.All(area.Contains)||found.Overlaps(duplicate))continue;
                    visited.UnionWith(duplicate);
                    found.UnionWith(duplicate);
                    report?.Add(new Suggestion("Double road",duplicate));
                }
                else if(stub)
                {
                    found.UnionWith(r.Cells);
                    report?.Add(new Suggestion("Short end",r.Cells));
                }
            }
            return found;
        }
        internal void Clear(IEnumerable<P> cells)
        {
            foreach(var p in cells)if(Road(p))Paint(p,ZClass.Ground);
        }
        internal void DrawRoad(P a,P b)
        {
            // Anchor both endpoints at the top-left tile of a two-tile lane.
            var turn=Math.Abs(b.x-a.x)>=Math.Abs(b.y-a.y)?new P(b.x,a.y):new P(a.x,b.y);
            var cells=new HashSet<P>();
            foreach(var point in Box(a,turn).Concat(Box(turn,b)))
                cells.UnionWith(Box(point,point+P.one));
            var busy=Occupied();
            Require(cells.All(p=>Dry(p)&&!busy.Contains(p)),"A road needs two clear, dry tiles.");
            foreach(var p in cells)Paint(p,ZClass.Road);
        }
        internal void Shift(P a,P b)
        {
            var r=Section(a);
            Require(r!=null && r.Length>=3,"Select a straight road between junctions.");
            var d=r.Along;var n=r.Across;
            int shift=(b.x-a.x)*n.x+(b.y-a.y)*n.y;
            Require(shift!=0,"Drag perpendicular to the road.");
            var offset=n*shift;
            var old=r.Cells.ToHashSet();
            var target=Box(r.Start+offset,r.End+offset+n).ToHashSet();
            // A bend can shorten its existing approach. A junction stays pinned.
            foreach(var p in new[]{r.Start-d*2,r.End+d})
            {
                if(!Road(p)&&!Road(p+d))continue;
                var connector=Box(p+n*Math.Min(0,shift),p+d+n*(1+Math.Max(0,shift))).ToHashSet();
                var bend=Box(p+offset,p+offset+d+n).ToHashSet();
                // A staggered junction can already have a parallel approach one
                // road width farther out. Join it instead of paving a second lane.
                var outward=p==r.End+d?d*2:-d*2;
                if(!connector.All(Road)&&connector.All(q=>Road(q+outward)))
                {
                    target.UnionWith(bend);
                    continue;
                }
                var tail=connector.Except(bend).ToHashSet();
                bool shortening=connector.All(Road)&&tail.All(q=>Steps.All(step=>
                    !Road(q+step)||connector.Contains(q+step)||old.Contains(q+step)));
                if(shortening)
                {
                    old.UnionWith(tail);
                    target.UnionWith(bend);
                }
                else target.UnionWith(connector);
            }
            var blocked=Occupied();
            Require(!old.Any(blocked.Contains)&&target.All(p=>Dry(p)&&!blocked.Contains(p)),"Road blocked by water or an object.");
            Clear(old);
            foreach(var p in target)Paint(p,ZClass.Road);
        }

        const int Infinity=100000000;
        internal void Analyze(HashSet<P> reachable=null)
        {
            int w=Grid.width,h=Grid.height;
            var grid=Map.MatchGrid();
            var world=ZWorld.PortfolioDeployment(Map,grid,out _);
            var path=world.Path;
            var decks=world.Objects.Where(o=>o.IsBridge&&o.Destroyed&&o.Source!=null).ToList();
            var teams=new[]{"red","blue"};
            var starts=teams.Select(t=>{
                var fort=grid.objects.First(v=>Fort(v)&&v.owner==t);
                return Gate(fort);
            }).ToArray();
            int[] Explore(P gate,out int[] prev)
            {
                prev=Enumerable.Repeat(-1,w*h).ToArray();
                var costs=path.RobotTravelCosts(gate.x*ZConst.TILE,gate.y*ZConst.TILE,prev);
                var dist=new int[w*h];
                for(int y=0;y<h;y++)
                    for(int x=0;x<w;x++)dist[y*w+x]=Math.Min(costs[x,y],Infinity);
                return dist;
            }
            var flags=grid.objects.Where(v=>v.Type=="flag").ToList();
            var targets=flags.Concat(grid.objects.Where(v=>v.owner=="neutral"&&
                (v.ot is 3 or 4 || v.Type is "grenades" or "rockets"))).ToList();
            int[][] prevs=new int[2][];
            int[][] paths=new int[2][];
            bool Reach()
            {
                for(int s=0;s<2;s++)paths[s]=Explore(starts[s],out prevs[s]);
                return paths[0].Where((v,i)=>v<Infinity&&paths[1][i]==0).Any()
                    && flags.All(o=>paths[0][Index(Point(o))]<Infinity);
            }
            if(Reach())Access="Open";
            else
            {
                // Flood with a crane's 2x2 footprint. Open decks only as a crane
                // reaches an approach. A repaired span can unlock the next one.
                var visited=new HashSet<P>();
                var pending=new Queue<P>();
                void Seed(P p)
                {
                    if(path.StepOk(p.x,p.y,p.x,p.y,false,true)&&visited.Add(p))pending.Enqueue(p);
                }
                foreach(var fort in grid.objects.Where(Fort))
                    if(ZBuildLists.InList(fort.Type,fort.blevel,"crane"))
                        Seed(starts[fort.owner=="red"?0:1]);
                foreach(var unit in grid.objects.Where(o=>o.Type=="crane"&&o.health_percent>0))
                    if(unit.owner!="neutral"||paths.Any(v=>v[Index(Point(unit))]<Infinity))Seed(Point(unit));
                bool repaired=false;
                while(decks.Count>0)
                {
                    while(pending.Count>0)
                    {
                        var cur=pending.Dequeue();
                        foreach(var step in Steps)Seed(cur+step);
                    }
                    int count=decks.Count;
                    for(int i=count-1;i>=0;i--)
                    {
                        var o=decks[i].Source;
                        P along=o.oid==6?P.up:P.right,across=o.oid==6?P.right:P.up;
                        var first=Point(o)+across;
                        var last=first+along*(o.extra_links+4);
                        if(!visited.Contains(first-along*2)&&!visited.Contains(last+along))continue;
                        world.SurveyRepairedBridge(decks[i]);
                        Seed(first-along);Seed(last);
                        decks.RemoveAt(i);repaired=true;
                    }
                    if(count==decks.Count)break;
                }
                if(repaired&&Reach())Access="Repair required";
                else
                {
                    // Initial ruins also receive a timed repair in ZWorld.
                    foreach(var deck in decks)world.SurveyRepairedBridge(deck);
                    Access=decks.Count>0&&Reach()?"Auto repair only":"Disconnected";
                }
            }
            if(reachable!=null)
                for(int i=0;i<w*h;i++)
                    if(paths[0][i]<Infinity&&paths[1][i]<Infinity)reachable.Add(new P(i%w,i/w));
            var army=new[]{world.MilitaryValue(Team.Red),world.MilitaryValue(Team.Blue)};
            var guns=world.Objects.Where(o=>o.Kind==ZKind.Cannon&&!o.Destroyed).ToArray();
            int[] Guns(bool tower)=>new[]{Team.Red,Team.Blue}.Select(team=>guns
                .Where(o=>o.Owner==team&&o.IsTowerGun==tower).Sum(o=>ZWorld.FortTurretPower(o.Type))).ToArray();
            var defense=Guns(true);
            var field=Guns(false);
            var pickups=new[]{new List<string>(),new List<string>()};
            foreach(var o in targets.Skip(flags.Count))
            {
                int j=Index(Point(o)),red=paths[0][j],blue=paths[1][j];
                int second=Math.Max(red,blue);
                if(ZWorld.HasNeutralLead(Math.Min(red,blue),second>=Infinity?int.MaxValue:second,out _))
                    pickups[red<blue?0:1].Add(o.Type);
            }
            var avg=paths.Select(v=>flags.Select(f=>v[Index(Point(f))]).OrderBy(i=>i).Take(3).DefaultIfEmpty().Average()/100).ToArray();
            double Gap(double a,double b)=>100*Math.Abs(a-b)/Math.Max(1,Math.Max(a,b));
            var time=Gap(avg[0],avg[1]);var strength=Gap(army[0],army[1]);
            Warning=time>12.5||strength>10||defense[0]!=defense[1]||field[0]!=field[1]||Access!="Open"||
                !pickups[0].OrderBy(t=>t).SequenceEqual(pickups[1].OrderBy(t=>t));
            Report=$"R/B   Army {army[0]:0}/{army[1]:0}s   Fort {defense[0]}/{defense[1]}   Guns {field[0]}/{field[1]}   Pickups {pickups[0].Count}/{pickups[1].Count}   Flags {avg[0]:0.#}/{avg[1]:0.#} ({time:0.#}%)";
            for(int s=0;s<2;s++)Routes[s]=new List<P>();
            if(targets.Count==0)return;
            Focus=(Focus%targets.Count+targets.Count)%targets.Count;
            var goal=targets[Focus];
            int end=Index(Point(goal));
            string Cost(int side)=>paths[side][end]>=Infinity?"blocked":(paths[side][end]/100.0).ToString("0.#");
            Report+=$"    {goal.Type} {Focus+1}/{targets.Count}   {Cost(0)}/{Cost(1)}";
            for(int s=0;s<2;s++)
                if(paths[s][end]<Infinity)
                    for(int i=end;i>=0;i=prevs[s][i])Routes[s].Add(new P(i%w,i/w));
        }
    }
}
#endif
