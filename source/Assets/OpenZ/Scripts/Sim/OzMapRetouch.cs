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

        sealed partial class Layout
        {
            internal static IEnumerable<P> Approaches(ZMapData grid)
            {
                foreach(var bridge in grid.objects.Where(OzMapRetouch.Bridge))
                    foreach(var box in BridgeMouths(bridge))
                        foreach(var p in new RectInt(box.X,box.Y,box.W,box.H).allPositionsWithin)
                            yield return p;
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
            // The outside margins of an imported level need not be equal.
            var zones=Grid.zones;
            var first=new P(zones.Min(z=>z.x),zones.Min(z=>z.y));
            var end=new P(zones.Max(z=>z.x+z.w),zones.Max(z=>z.y+z.h));
            TerritoryBounds=new RectInt(first,end-first);
            TurnExtent=first+end;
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
        static bool Mounted(Obj cannon,Obj fort)=>cannon.ot==3&&Fort(fort)&&
            ZWorld.IsFortTurretOffset((cannon.x-fort.x)*ZConst.TILE,(cannon.y-fort.y)*ZConst.TILE);
        static bool Rock(Obj o) => o.kind == "map_item:rock";
        static P Point(Obj o) => new(o.x, o.y + (Rock(o) ? 2 : 0));
        internal static RectInt Bounds(Obj o)
        {
            var (w,h) = o.ot == 2 ? ZWorld.BuildingSize(o.Type,o.extra_links) :
                o.ot is 3 or 4 ? (2,2) : (1,1);
            return new RectInt(Point(o),new P(w,h));
        }
        internal static RectInt PlacementBounds(Vector2 pointer,string type)
        {
            var size=Bounds(New(type,"neutral",P.zero)).size;
            // Odd widths snap to tile centres, even widths to the nearest grid line.
            int Anchor(float at,int width)=>(int)Math.Floor(at-(width-1)*.5f);
            return new RectInt(new P(Anchor(pointer.x,size.x),Anchor(pointer.y,size.y)),size);
        }
        internal OzPortfolioMap Preview(Action edit)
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
                return Map;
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
            Require(Grid.objects.Count(Fort)==before.grid.objects.Count(Fort),"Forts cannot be added or deleted.");
            Require(OzPortfolioMap.ValidGrid(Grid, Map.fromGameMap,editorForts:true), "Unsupported layout or object outside map.");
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
                int y=fort.y+(fort.oid==0?12:-6);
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

        internal readonly RectInt TerritoryBounds;
        internal readonly P TurnExtent;
        internal P Opposite(P p)=>TurnExtent-P.one-p;
        bool NorthOfCentre(P twicePosition)=>twicePosition.y<TurnExtent.y-1||
            twicePosition.y==TurnExtent.y-1&&twicePosition.x<=TurnExtent.x-1;
        internal bool North(P p)=>NorthOfCentre(p*2);
        static string Enemy(string team)=>team=="red"?"blue":team=="blue"?"red":team;
        P OppositeAnchor(Obj o)
        {
            var box=Bounds(o);
            return new P(TurnExtent.x-box.xMax,TurnExtent.y-box.y-(Fort(o)?12:box.height));
        }
        static string TwinType(Obj o)=>Fort(o)?o.oid==0?"fort_back":"fort_front":o.Type;
        (P,string,string,int,int,int) ObjectSignature(Obj o,bool opposite=false)=>
            (opposite?OppositeAnchor(o):Point(o),opposite?TwinType(o):o.Type,opposite?Enemy(o.owner):o.owner,
                o.health_percent,o.blevel,o.extra_links);
        internal HashSet<P> Differences()
        {
            var result=new HashSet<P>();
            bool ice=Grid.planet=="arctic"&&Grid.tiles?.Length==Grid.classes.Length;
            bool Crossing(int i)=>ice&&Grid.classes[i]==(int)ZClass.Water&&Grid.tiles[i]==ZMapData.FreshIce;
            for(int i=0;i<Grid.classes.Length;i++)
            {
                var p=new P(i%Grid.width,i/Grid.width);
                var other=Opposite(p);
                if(!Inside(other))continue;
                int j=Index(other);
                if(Grid.classes[i]!=Grid.classes[j]||Grid.HasLava&&(Grid.lava[i]>0)!=(Grid.lava[j]>0)||Crossing(i)!=Crossing(j))
                    result.Add(p);
            }
            // An even grid has no single central tile. Only the neutral singleton in
            // the self-opposite territory can occupy either nearest tile on each axis.
            var centre=Grid.zones.FirstOrDefault(z=>2*z.x+z.w==TurnExtent.x&&2*z.y+z.h==TurnExtent.y);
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
            var edges=new HashSet<(P start,P step)>();
            foreach(var z in Grid.zones)
            {
                for(int x=z.x;x<z.x+z.w;x++)
                {
                    edges.Add((new P(x,z.y),P.right));
                    edges.Add((new P(x,z.y+z.h),P.right));
                }
                for(int y=z.y;y<z.y+z.h;y++)
                {
                    edges.Add((new P(z.x,y),P.up));
                    edges.Add((new P(z.x+z.w,y),P.up));
                }
            }
            foreach(var (start,step) in edges)
                if(!edges.Contains((TurnExtent-start-step,step)))
                    result.Add(P.Min(start,new P(Grid.width-1,Grid.height-1)));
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
                Require(Inside(q),"No opposite tile here. Turn off Mirror to edit this margin.");
                bool rock=current.Contains(p);
                if(Grid.classes[i]==Grid.classes[j]&&MirrorArt(Code(Grid,i))==Code(Grid,j)&&Heat(Grid,i)==Heat(Grid,j)&&rock==current.Contains(q))continue;
                Require(!walls.Contains(q)&&Heat(before.grid,i)==Heat(before.grid,j)&&(!rock||q.y>=2)&&
                    before.grid.classes[i]==before.grid.classes[j]&&old.Contains(p)==old.Contains(q),
                    "Opposite tile blocked or different. Check differences.");
                Paint(q,(ZClass)Grid.classes[i]);
                if(Grid.tiles?.Length==Grid.classes.Length)Grid.tiles[j]=MirrorArt(Grid.tiles[i]);
                if(Grid.HasLava)Grid.lava[j]=Grid.lava[i];
                if(rock&&current.Add(q))Grid.objects.Add(New("rock","neutral",q));
                else if(!rock&&current.Remove(q))Grid.objects.RemoveAll(o=>Rock(o)&&Point(o)==q);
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
                "Cannons"=>o.ot==3&&!Grid.objects.Any(v=>Mounted(o,v)),
                "Supplies"=>o.Type is "grenades" or "rockets",
                "Decor"=>o.Type=="hut",
                _=>false
            };
            return Grid.objects.FirstOrDefault(o=>Bounds(o).Contains(p)&&Matches(o));
        }
        internal const string ProtectedHint="Forts and flags are protected. Drag them in Forts or Territories.";
        internal HashSet<P> SelectItems(P a,P b,string category)
        {
            var cells=new HashSet<P>();
            if(category is "Tiles" or "Forest" or "Eraser")
            {
                foreach(var p in Box(a,b))
                    if(Inside(p)&&(category=="Eraser"||
                        (category=="Tiles"?HasDetail(p):Grid.tiles?.Length==Grid.classes.Length&&Grid.tiles[Index(p)]==OzPortfolioMap.JungleForest)))
                        cells.Add(p);
                return cells;
            }
            var area=new RectInt(P.Min(a,b),P.Max(a,b)-P.Min(a,b)+P.one);
            foreach(var o in Grid.objects)
            {
                var rect=Bounds(o);
                if(rect.Overlaps(area)&&Pick(rect.min,category)==o)
                    foreach(var p in rect.allPositionsWithin)cells.Add(p);
            }
            return cells;
        }
        internal void EditItems(HashSet<P> cells,string category,P delta,bool remove,bool mirror)
        {
            Require(!remove||category is not ("Forts" or "Flags"),ProtectedHint);
            if(category=="Eraser"&&remove){Erase(mirror?cells.Union(cells.Select(Opposite)).ToHashSet():cells);return;}
            if(category is "Forest" or "Tiles")
            {
                var source=new HashSet<P>(cells);
                if(mirror)source.UnionWith(cells.Select(Opposite));
                var updates=new Dictionary<P,int>();
                foreach(var p in source)
                {
                    Require(Inside(p)&&Grid.tiles?.Length==Grid.classes.Length,"No matching detail.");
                    int value=Grid.tiles[Index(p)];
                    Require(category=="Forest"?value==OzPortfolioMap.JungleForest:HasDetail(p),"No matching detail.");
                    if(!remove)updates.Add(cells.Contains(p)?p+delta:p-delta,value);
                    Grid.tiles[Index(p)]=0;
                }
                var free=BrushMask(category=="Tiles"?"Tile":"Forest");
                foreach(var entry in updates)
                {
                    Require(free.Contains(entry.Key)&&Grid.tiles[Index(entry.Key)]==0,"Drop the selection on clear ground.");
                    Grid.tiles[Index(entry.Key)]=entry.Value;
                }
                return;
            }
            var items=Grid.objects.Where(o=>cells.Contains(Point(o))&&Pick(Point(o),category)==o).ToArray();
            Require(items.Length>0,"Select an item in this category.");
            var moves=new Dictionary<Obj,P>();
            foreach(var o in items)
            {
                if(moves.ContainsKey(o))continue;
                moves.Add(o,delta);
                if(!mirror)continue;
                var other=OppositeAnchor(o);
                var twin=Pick(other,category);
                if(twin==o)continue;
                Require(twin!=null&&Point(twin)==other&&twin.Type==TwinType(o),"No matching partner. Turn off Mirror.");
                moves[twin]=-delta;
            }
            // Move the leading objects first so adjacent items can share a translation.
            foreach(var pair in moves.OrderByDescending(v=>Point(v.Key).x*v.Value.x+Point(v.Key).y*v.Value.y))
            {
                var p=Point(pair.Key);
                if(remove&&Bridge(pair.Key))
                {
                    Grid.objects.Remove(pair.Key);
                    foreach(var tile in Bounds(pair.Key).allPositionsWithin)Paint(tile,ZClass.Ground);
                }
                else Move(p,p+pair.Value,remove,category);
            }
        }
        internal void Erase(HashSet<P> cells)
        {
            var area=cells.Where(Inside).ToHashSet();
            foreach(var o in Grid.objects.Where(o=>Fort(o)||o.Type=="flag"))
                foreach(var p in Bounds(o).allPositionsWithin)area.Remove(p);
            Require(area.Count>0,ProtectedHint);
            foreach(var o in Grid.objects.ToArray())
            {
                if(Fort(o)||o.Type=="flag")continue;
                var rect=Bounds(o);
                if(!Box(rect.min,rect.max-P.one).Any(area.Contains))continue;
                if(o.ot==3&&Grid.objects.Any(v=>Mounted(o,v)))continue;
                if(Bridge(o))area.UnionWith(Box(rect.min,rect.max-P.one));
                Grid.objects.Remove(o);
            }
            foreach(var p in area)
            {
                Paint(p,ZClass.Ground);
                if(Grid.HasLava)Grid.lava[Index(p)]=0;
            }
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
        internal static void Stamp(HashSet<P> cells,P a,P b,int width)
        {
            int steps=Math.Max(Math.Abs(a.x-b.x),Math.Abs(a.y-b.y));
            for(int i=0;i<=steps;i++)
            {
                var center=P.RoundToInt(Vector2.Lerp(a,b,i/(float)Math.Max(1,steps)));
                for(int y=0;y<width;y++)for(int x=0;x<width;x++)
                {
                    float u=(2*x+1-width)/(float)width,v=(2*y+1-width)/(float)width;
                    if(u*u+v*v<=1)cells.Add(center+new P(x-width/2,y-width/2));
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
            if(mirror)available.RemoveWhere(p=>!North(p)&&available.Contains(Opposite(p)));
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
            if(mode=="Erase all")return Box(P.zero,new P(Grid.width-1,Grid.height-1)).ToHashSet();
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
            if(action=="Shrink")
            {
                var rim=selected.Where(p=>Steps.Any(d=>!selected.Contains(p+d))).ToHashSet();
                Stroke(rim,erase);
                return selected.Except(rim).ToHashSet();
            }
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

        bool CentralTile(P p)=>Math.Abs(2*p.x+1-TurnExtent.x)<=1&&Math.Abs(2*p.y+1-TurnExtent.y)<=1;
        internal enum BorderSymmetry { Horizontal, Vertical, HalfTurn }
        internal const int MinimumSide=12, MaximumBands=8;

        static int GridEdge(int i,int length,int count)=>i*2>count?length-GridEdge(count-i,length,count):i*length/count;
        internal bool CanRegrid(int columns,int rows,BorderSymmetry symmetry)
        {
            if(columns<2||rows<2||columns>MaximumBands||rows>MaximumBands)return false;
            var bounds=TerritoryBounds;
            if(bounds.width<columns*MinimumSide||bounds.height<rows*MinimumSide)return false;
            if(symmetry!=BorderSymmetry.Horizontal&&bounds.width%2!=0&&columns%2==0||
               symmetry!=BorderSymmetry.Vertical&&bounds.height%2!=0&&rows%2==0)return false;
            int Band(int pos,int length,int count)
            {
                for(int i=1;i<=count;i++)if(pos<GridEdge(i,length,count))return i-1;
                return count;
            }
            int home=-1;
            foreach(var obj in Grid.objects)
            {
                if(!Fort(obj))continue;
                var fort=Bounds(obj);
                var a=fort.min-bounds.min;var b=fort.max-bounds.min-P.one;
                int x=Band(a.x,bounds.width,columns),y=Band(a.y,bounds.height,rows);
                if(!bounds.Contains(fort.min)||!bounds.Contains(fort.max-P.one)||
                   x!=Band(b.x,bounds.width,columns)||y!=Band(b.y,bounds.height,rows)||home==y*columns+x)return false;
                home=y*columns+x;
            }
            return true;
        }
        internal (int columns,int rows) GridSize()
        {
            // Resized rows can have staggered column boundaries (and vice versa).
            var zones=Grid.zones;
            int columns=zones.Count(z=>z.y==TerritoryBounds.yMin);
            int rows=zones.Count(z=>z.x==TerritoryBounds.xMin);
            if(columns*rows!=zones.Count)return default;
            foreach(var zone in zones)
                if(zones.Count(z=>z.y<=zone.y&&zone.y<z.y+z.h)!=columns||
                   zones.Count(z=>z.x<=zone.x&&zone.x<z.x+z.w)!=rows)return default;
            return (columns,rows);
        }
        internal static OzPortfolioMap Blank(string biome,int width,int height,int columns,int rows,int count)
        {
            Require(OzPortfolioGenerator.Planets.Contains(biome),"Choose a biome.");
            Require(width>=64&&height>=64&&width<=192&&height<=192&&width%2==0&&height%2==0,"Choose an even map size.");
            Require(columns>=2&&rows>=2&&columns<=MaximumBands&&rows<=MaximumBands&&
                width>=MinimumSide*columns&&height>=MinimumSide*rows,"Each territory needs at least 12 tiles per side.");
            Require(count>=2&&count<=8&&count<columns*rows,"Keep at least one territory free for a flag.");
            var grid=new ZMapData{file="PMdraft",aiMap=true,skirmish=true,planet=biome,width=width,height=height,
                classes=new int[width*height],tiles=new int[width*height],objects=new List<Obj>(),
                zones=GridPlan(columns,rows,new RectInt(0,0,width,height))};

            // Group legal footprint centres by exact squared distance. Prefer evenly spaced
            // angles, then a wider ring. Even counts use diametrically opposite pairs.
            var rings=new Dictionary<int,List<(P position,int zone,double angle)>>();
            int cx=width/2,cy=height/2;
            for(int i=0;i<grid.zones.Count;i++)
            {
                var z=grid.zones[i];
                for(int y=z.y+6;y<=z.y+z.h-6;y++)
                for(int x=z.x+5;x<=z.x+z.w-5;x++)
                {
                    int dx=x-cx,dy=y-cy,r=dx*dx+dy*dy;
                    if(r<144)continue;
                    if(!rings.TryGetValue(r,out var ring))rings.Add(r,ring=new List<(P,int,double)>());
                    ring.Add((new P(x,y),i,Math.Atan2(dx,-dy)));
                }
            }
            double best=double.MaxValue,step=2*Math.PI/count;
            var sites=new P[count];
            var used=new int[count];
            foreach(var pair in rings)
            {
                var ring=pair.Value;
                if(ring.Count<count)continue;
                ring.Sort((a,b)=>a.angle.CompareTo(b.angle));
                for(int start=0;start<ring.Count;start++)
                {
                    double score=-.2*Math.Sqrt(pair.Key)/Math.Min(cx,cy);
                    int index(int i)=>(start+i*ring.Count/count)%ring.Count;
                    for(int i=0;i<count;i++)
                    {
                        var site=ring[index(i)];
                        if(Array.IndexOf(used,site.zone,0,i)>=0){score=double.MaxValue;break;}
                        // A vehicle must be able to leave through the two middle tiles.
                        for(int j=0;j<i;j++)
                        {
                            var delta=site.position-ring[index(j)].position;
                            if(Math.Abs(delta.x)<6&&Math.Abs(delta.y)<18){score=double.MaxValue;break;}
                        }
                        if(score==double.MaxValue)break;
                        used[i]=site.zone;
                        double gap=ring[index(i+1)].angle-site.angle;
                        if(gap<0)gap+=2*Math.PI;
                        score+=Math.Abs(gap-step);
                    }
                    if(score>=best)continue;
                    best=score;
                    for(int i=0;i<count;i++)sites[i]=ring[index(i)].position;
                }
            }
            Require(best<double.MaxValue,"No equal-radius layout fits. Increase the size or change the grid.");
            var owners=new[]{"blue","red","green","yellow","purple","teal","white","black"};
            int first=Array.FindIndex(sites,p=>p.y==sites.Min(s=>s.y));
            int red=count%2==0?(first+count/2)%count:Array.FindIndex(sites,p=>p.y==sites.Max(s=>s.y));
            int extra=2;
            for(int i=0;i<count;i++)
            {
                var p=sites[(first+i)%count];
                bool front=p.y<cy||p.y==cy&&p.x<cx;
                int team=i==0?0:(first+i)%count==red?1:extra++;
                grid.objects.Add(new Obj{x=p.x-5,y=p.y-6,ot=2,oid=front?0:1,owner=owners[team],
                    kind=front?"building:fort_front":"building:fort_back",blevel=1,health_percent=100});
            }
            foreach(var zone in grid.zones)
            {
                var rect=new RectInt(zone.x,zone.y,zone.w,zone.h);
                if(grid.objects.Any(o=>Fort(o)&&rect.Contains(Point(o))))continue;
                grid.objects.Add(New("flag","neutral",FlagCenter(rect,width,height)));
            }
            OzPortfolioGenerator.Decorate(grid);
            return new OzPortfolioMap{grid=grid,title="New "+char.ToUpperInvariant(biome[0])+biome.Substring(1),
                seed=Guid.NewGuid().ToString("N"),authoredPickups=true};
        }

        // Break centre ties towards opposite tiles in paired territories.
        static P FlagCenter(RectInt rect,int width,int height)
        {
            int dx=rect.xMin+rect.xMax-width,dy=rect.yMin+rect.yMax-height;
            int bias=dy>0||dy==0&&dx>0?0:1;
            return new P(rect.xMin+(rect.width-bias)/2,rect.yMin+(rect.height-bias)/2);
        }

        internal List<ZMapData.Zone> GridPlan(int columns,int rows)=>GridPlan(columns,rows,TerritoryBounds);
        static List<ZMapData.Zone> GridPlan(int columns,int rows,RectInt TerritoryBounds)
        {
            var zones=new List<ZMapData.Zone>();
            for(int j=0;j<rows;j++)for(int i=0;i<columns;i++)
            {
                int x=GridEdge(i,TerritoryBounds.width,columns),y=GridEdge(j,TerritoryBounds.height,rows);
                zones.Add(new ZMapData.Zone{x=TerritoryBounds.x+x,y=TerritoryBounds.y+y,
                    w=GridEdge(i+1,TerritoryBounds.width,columns)-x,h=GridEdge(j+1,TerritoryBounds.height,rows)-y});
            }
            return zones;
        }
        internal void Regrid(int columns,int rows,bool mirror=false,BorderSymmetry symmetry=BorderSymmetry.HalfTurn)
        {
            Require(CanRegrid(columns,rows,symmetry),"Choose a compatible preset that keeps both forts intact.");
            Grid.zones=GridPlan(columns,rows);
            SettleFlags(mirror,symmetry);
        }
        internal P MirrorCorner(P corner,BorderSymmetry symmetry)=>new(
            symmetry==BorderSymmetry.Horizontal?corner.x:TurnExtent.x-corner.x,
            symmetry==BorderSymmetry.Vertical?corner.y:TurnExtent.y-corner.y);
        internal (P start,P end) BorderSegment(P anchor,bool vertical)
        {
            int edge=vertical?anchor.x:anchor.y;
            int lo=vertical?anchor.y:anchor.x,hi=lo+1;
            // Expand across T junctions so an edge never leaves a gap.
            bool changed;
            do
            {
                changed=false;
                foreach(var z in Grid.zones)
                {
                    int first=vertical?z.x:z.y,last=first+(vertical?z.w:z.h);
                    int side=vertical?z.y:z.x,end=side+(vertical?z.h:z.w);
                    if((first!=edge&&last!=edge)||side>=hi||end<=lo)continue;
                    if(side<lo){lo=side;changed=true;}
                    if(end>hi){hi=end;changed=true;}
                }
            }while(changed);
            return vertical?(new P(edge,lo),new P(edge,hi)):(new P(lo,edge),new P(hi,edge));
        }
        internal void ResizeBorder(P a,P b,bool mirror=false,BorderSymmetry symmetry=BorderSymmetry.HalfTurn)
        {
            bool vertical=Math.Abs(b.x-a.x)>=Math.Abs(b.y-a.y);
            int length=vertical?TurnExtent.x:TurnExtent.y;
            int limit=vertical?TerritoryBounds.xMax:TerritoryBounds.yMax;
            int start=vertical?a.x:a.y,cross=vertical?a.y:a.x,delta=vertical?b.x-a.x:b.y-a.y;
            int Lo(ZMapData.Zone z)=>vertical?z.x:z.y;
            int Hi(ZMapData.Zone z)=>Lo(z)+(vertical?z.w:z.h);
            int Side(ZMapData.Zone z)=>vertical?z.y:z.x;
            int End(ZMapData.Zone z)=>Side(z)+(vertical?z.h:z.w);
            var edges=Grid.zones.Where(z=>Side(z)<=cross&&cross<End(z)).Select(Hi)
                .Where(e=>e<limit).OrderBy(e=>Math.Abs(e-start)).ToList();
            Require(edges.Count>0,"No divider here. Use Rebuild grid.");
            int edge=edges[0];
            var segment=BorderSegment(vertical?new P(edge,cross):new P(cross,edge),vertical);
            int lo=vertical?segment.start.y:segment.start.x,hi=vertical?segment.end.y:segment.end.x;
            var group=Grid.zones.Where(z=>(Lo(z)==edge||Hi(z)==edge)&&Side(z)<hi&&End(z)>lo).ToHashSet();
            bool reflect=vertical?symmetry!=BorderSymmetry.Horizontal:symmetry!=BorderSymmetry.Vertical;
            int partner=reflect?length-edge:edge;
            var opposite=group.Select(z=>MirrorZone(z,symmetry)).ToHashSet();
            Require(!reflect||edge!=partner||!opposite.Overlaps(group),"This divider lies on the mirror axis.");
            foreach(var z in Grid.zones)
            {
                int Shift(int e)
                {
                    if(group.Contains(z)&&e==edge)return delta;
                    if(opposite.Contains(z)&&e==partner)return reflect?-delta:delta;
                    return 0;
                }
                int from=Lo(z)+Shift(Lo(z)),to=Hi(z)+Shift(Hi(z));
                Require(to-from>=MinimumSide||to-from==Hi(z)-Lo(z),"Minimum territory size is "+MinimumSide+" x "+MinimumSide+" tiles.");
                if(vertical){z.x=from;z.w=to-from;}else{z.y=from;z.h=to-from;}
            }
            SettleFlags(mirror,symmetry);
        }
        ZMapData.Zone MirrorZone(ZMapData.Zone z,BorderSymmetry symmetry)
        {
            var corner=MirrorCorner(new P(z.x+z.w,z.y+z.h),symmetry);
            int x=corner.x-(symmetry==BorderSymmetry.Horizontal?z.w:0);
            int y=corner.y-(symmetry==BorderSymmetry.Vertical?z.h:0);
            var other=Grid.zones.FirstOrDefault(q=>q.x==x&&q.y==y&&q.w==z.w&&q.h==z.h);
            Require(other!=null,"Grid does not match this axis. Apply a preset first.");return other;
        }
        internal void CenterFlags()
        {
            var flags=Grid.objects.Where(o=>o.Type=="flag").ToArray();
            Require(flags.Length>0,"No flags to center.");
            var reachable=new HashSet<P>();
            var busy=new HashSet<P>();
            foreach(var o in Grid.objects.Where(o=>o.Type!="flag"))
                foreach(var tile in Bounds(o).allPositionsWithin)busy.Add(tile);
            Analyze(reachable,busy);
            foreach(var flag in flags)
            {
                var current=Point(flag);
                var zone=Grid.zones.FirstOrDefault(z=>new RectInt(z.x,z.y,z.w,z.h).Contains(current));
                Require(zone!=null,"A flag is outside its territory.");
                var rect=new RectInt(zone.x,zone.y,zone.w,zone.h);
                var site=Box(rect.min,rect.max-P.one)
                    .Where(p=>Dry(p)&&!Grid.LavaAt(p.x,p.y)&&!busy.Contains(p)&&reachable.Contains(p))
                    .OrderBy(p=>((Vector2)p+Vector2.one*.5f-rect.center).sqrMagnitude)
                    .ThenByDescending(p=>p==current).Select(p=>(P?)p).FirstOrDefault();
                Require(site.HasValue,"No reachable free tile for the flag at "+current+".");
                flag.x=site.Value.x;flag.y=site.Value.y;busy.Add(site.Value);
            }
        }
        void SettleFlags(bool mirror,BorderSymmetry symmetry)
        {
            Require(OzPortfolioMap.ValidGrid(Grid, Map.fromGameMap,editorForts:true),"Territories must cover the entire map.");
            var old=Grid.objects.Where(o=>o.Type=="flag").ToList();
            var forts=Grid.objects.Where(Fort).Select(Bounds).ToArray();
            Grid.objects.RemoveAll(o=>o.Type=="flag");
            var busy=Occupied();
            var open=new List<RectInt>();
            foreach(var z in Grid.zones)
            {
                MirrorZone(z,symmetry);
                var rect=new RectInt(z.x,z.y,z.w,z.h);
                var home=forts.Where(f=>f.Overlaps(rect)).ToArray();
                Require(home.Length<=1&&home.All(f=>rect.Contains(f.min)&&rect.Contains(f.max-P.one)),
                    "A border would split a fort or put both forts together.");
                if(home.Length==0)open.Add(rect);
            }
            Require(open.Count>0,"Keep at least one flag territory.");
            var flagReachable=new HashSet<P>();Analyze(flagReachable,busy);
            bool Free(P p)=>Dry(p)&&!Grid.LavaAt(p.x,p.y)&&!busy.Contains(p)&&flagReachable.Contains(p);
            var done=new HashSet<RectInt>();
            foreach(var rect in open)
            {
                if(!done.Add(rect))continue;
                if(mirror&&symmetry==BorderSymmetry.HalfTurn)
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
                var kept=old.FirstOrDefault(o=>rect.Contains(Point(o))&&Free(Point(o)));
                if(kept!=null){Grid.objects.Add(kept);continue;}
                var sites=Box(rect.min,rect.max-P.one).Where(Free)
                    .OrderBy(p=>((Vector2)p+Vector2.one*.5f-rect.center).sqrMagnitude).Take(1).ToArray();
                Require(sites.Length>0,"No accessible flag position. Widen this territory.");
                Grid.objects.Add(New("flag","neutral",sites[0]));
            }
        }
        internal void PatchPair(P a,P b,string mode,bool mirror)
        {
            Patch(a,b,mode);
            if(!mirror)return;
            var corner=TurnExtent-P.one;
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
            new[]{"grenades","hut","flag"}, OzPortfolioMap.CannonTypes,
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
                Require(group>=0,"This item is unavailable for placement.");
                ot=new[]{7,3,4,5,2}[group];
                oid=Array.IndexOf(Types[group],type);
                if(group==0) oid=new[]{2,4,0}[oid];
                if(group==4) oid+=2;
            }
            string category=ot switch {2=>"building",3=>"cannon",4=>"vehicle",5=>"robot",_=>"map_item"};
            return new Obj{ot=ot,oid=oid,kind=category+":"+type,owner=owner,x=p.x,y=p.y-(type=="rock"?2:0),health_percent=100};
        }
        void CheckSpace(Obj o)
        {
            var r=Bounds(o);
            foreach(var p in r.allPositionsWithin)
                Require(Dry(p) && (o.ot!=2 || Fort(o) || !Road(p)), "Choose free dry ground.");
            Require(!Grid.objects.Any(v=>v!=o && Bounds(v).Overlaps(r)), "Occupied space.");
        }
        internal void PlacePair(P p,string type,string owner,bool mirror)
        {
            Place(p,type,owner);
            if(!mirror)return;
            var bounds=Bounds(Grid.objects.Last());
            var reflected=TurnExtent-bounds.max;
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
            Require(!Grid.objects.Any(v=>Mounted(item,v)),"Use Fort turrets.");
            ManualDeployment(item);
            item.owner=owner;
            Map.authoredPickups=true;
        }
        internal IEnumerable<(P tile,bool blue,int slot)> Mounts()
        {
            foreach(var fort in Grid.objects.Where(o=>Fort(o)&&(o.owner=="blue"||o.owner=="red")))
                for(int slot=0;slot<4;slot++)
                {
                    var (x,y)=OzPortfolioMap.TurretTile(fort,slot);
                    yield return (new P(x,y),fort.owner=="blue",slot);
                }
        }
        internal void MountGun(P at,string type,bool mirror)
        {
            foreach(var mount in Mounts())
                if(new RectInt(mount.tile,P.one*2).Contains(at))
                {
                    Slot(true,mount.blue,mount.slot,type);
                    if(mirror)Slot(true,!mount.blue,mount.slot,type);
                    return;
                }
            throw new InvalidOperationException("Drop the cannon on a highlighted fort mount.");
        }
        internal void Slot(bool turret,bool blue,int slot,string choice)
        {
            Require(choice==""||Map.ProductionChoices().Contains(choice),"Unavailable at this factory technology.");
            string[] Team(bool side)=>turret?Map.FortTurretChoices(side):Map.StartingVehicleChoices(side);
            var slots=Team(false).Concat(Team(true)).Select(t=>t??"").ToArray();
            slots[slot+(blue?4:0)]=choice;
            if(turret)
            {
                if(!Map.fixedTurretMounts)
                {
                    var deployed=Map.MatchGrid();
                    foreach(var fort in deployed.objects.Where(o=>Fort(o)&&(o.owner=="blue"||o.owner=="red")))
                        for(int i=0;i<4;i++)
                        {
                            var (x,y)=OzPortfolioMap.TurretTile(fort,i);
                            slots[i+(fort.owner=="blue"?4:0)]=deployed.objects.FirstOrDefault(o=>o.ot==3&&o.x==x&&o.y==y)?.Type??"";
                        }
                    slots[slot+(blue?4:0)]=choice;
                }
                Map.fixedTurretMounts=true;
                Map.fortTurretSlots=slots;
            }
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
        internal const int MinSpan=6,MaxSpan=34;
        internal (RectInt area,bool vertical,int length) BridgePlan(P a,P b)
        {
            bool vertical=Math.Abs(b.y-a.y)>=Math.Abs(b.x-a.x);
            P along=vertical?P.up:P.right,across=vertical?P.right:P.up;
            int first=vertical?a.y:a.x,last=vertical?b.y:b.x;
            var origin=a+along*(Math.Min(first,last)-first)-across;
            int length=Math.Abs(last-first)+1;
            var existing=Grid.objects.FirstOrDefault(o=>Bridge(o)&&Bounds(o).Contains(a));
            if(existing!=null&&(existing.oid==6)==vertical)
            {
                var offset=origin-Point(existing);
                int start=vertical?offset.y:offset.x;
                int left=Math.Min(0,start),right=Math.Max(existing.extra_links+5,start+length);
                origin=Point(existing)+along*left;length=right-left;
            }
            return (new RectInt(origin,along*length+across*4),vertical,length);
        }
        internal void Span(P a,P b,bool destroyed=false)
        {
            var (area,vertical,length)=BridgePlan(a,b);
            var origin=area.min;
            var along=vertical?P.up:P.right;var across=vertical?P.right:P.up;
            Require(length is >=MinSpan and <=MaxSpan,"Drag from bank to bank, 6 to 34 tiles.");
            var deck=Grid.objects.FirstOrDefault(o=>Bridge(o)&&Bounds(o).Contains(a));
            var previous=deck==null?new RectInt():Bounds(deck);
            if(deck!=null)
            {
                Require((deck.oid==6)==vertical,"Drag along the bridge to lengthen it.");
                Require(length>deck.extra_links+5,"Drag past the end of the existing deck.");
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
        internal Obj OppositeBridge(Obj bridge)
        {
            var anchor=OppositeAnchor(bridge);
            return Grid.objects.FirstOrDefault(o=>Bridge(o)&&o!=bridge&&Point(o)==anchor&&
                o.Type==bridge.Type&&o.extra_links==bridge.extra_links);
        }
        internal void Toggle(P p,bool mirror=false)
        {
            var item=Pick(p,"Bridges");
            Require(item!=null && Bridge(item),"Click inside a bridge.");
            item.health_percent=item.health_percent==0?100:0;
            if(mirror&&OppositeBridge(item) is Obj twin)twin.health_percent=item.health_percent;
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
            Require(o!=null,"Click an object.");
            Require(!Rock(o),"Select rocks with Box or Wand, then drag the selection.");
            if(Bridge(o))
            {
                Require(!remove,"Click Bridge to change the deck state.");
                MoveBridge(o,b-a);return;
            }
            var delta=b-a;
            Require(remove||delta!=P.zero,"Drag to a new location.");
            if(Map.SuppressedBySlots(o) || o.owner!="neutral" && o.ot==4 && (Map.startingVehicles?.Length>0 || Map.vehicleChoice!=0))
                throw new InvalidOperationException("Use Starting slots for deployment overrides.");
            var rect=Bounds(o);
            Require(o.ot!=3||!Grid.objects.Any(v=>Mounted(o,v)),"Use Fort turrets.");
            if(remove)
            {
                Require(!Fort(o)&&o.Type!="flag","Keep forts and territory flags.");
                Grid.objects.Remove(o);
                return;
            }
            var mounts=Grid.objects.Where(v=>Mounted(v,o)).ToList();
            Obj transferred=null;
            RectInt previous=default;
            if(Fort(o))
            {
                RectInt Home(P at)=>Grid.zones.Select(z=>new RectInt(z.x,z.y,z.w,z.h)).FirstOrDefault(z=>z.Contains(at));
                previous=Home(rect.min);
                var next=Home(rect.min+delta);
                Require(next.Contains(rect.max+delta-P.one),"The whole fort must fit in one territory.");
                if(previous!=next)
                {
                    Require(!Grid.objects.Any(v=>v!=o&&Fort(v)&&next.Contains(Point(v))),"One fort per territory.");
                    transferred=Grid.objects.FirstOrDefault(v=>v.Type=="flag"&&next.Contains(Point(v)));
                    Require(transferred!=null||!Grid.objects.Any(v=>v.Type=="flag"),"The destination needs a flag to exchange.");
                    Grid.objects.Remove(transferred);
                }
            }
            if(o.Type=="flag")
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
                int sign=o.oid==0?1:-1;
                P entry=new(o.x+4,o.y+(sign==1?12:-2));
                var busy=Occupied();
                foreach(var tile in Box(entry,entry+P.right+P.up*(sign*3)))
                    Require(Dry(tile)&&!busy.Contains(tile),"Leave the fort exit clear.");
                foreach(var tile in Bounds(o).allPositionsWithin)Paint(tile,ZClass.Ground);
                if(transferred!=null)
                {
                    var reachable=new HashSet<P>();
                    Analyze(reachable,busy);
                    var center=FlagCenter(previous,Grid.width,Grid.height);
                    var site=Box(previous.min,previous.max-P.one)
                        .Where(p=>Dry(p)&&!Grid.LavaAt(p.x,p.y)&&!busy.Contains(p)&&reachable.Contains(p))
                        .OrderBy(p=>((Vector2)p+Vector2.one*.5f-previous.center).sqrMagnitude)
                        .ThenBy(p=>p==center?0:1)
                        .Select(p=>(P?)p).FirstOrDefault();
                    Require(site.HasValue,"No accessible flag site in the old territory.");
                    transferred.x=site.Value.x;transferred.y=site.Value.y;Grid.objects.Add(transferred);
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

        static P Gate(Obj fort)=>new(fort.x+4,fort.oid==0?fort.y+12:fort.y-2);
        HashSet<P> ProtectedRoads()
        {
            var cells=OzPortfolioGenerator.Approaches(Grid).ToHashSet();
            foreach(var obj in Grid.objects.Where(o=>Bridge(o)||Fort(o)))
                foreach(var tile in Bounds(obj).allPositionsWithin)cells.Add(tile);
            foreach(var fort in Grid.objects.Where(Fort))
                foreach(var p in new RectInt(fort.x+4,fort.y+(fort.oid==0?12:-6),2,6).allPositionsWithin)
                    cells.Add(p);
            return cells;
        }
        // Junction tiles belong to no straight run. Keep each connected junction
        // separately selectable, including irregular roads on imported maps.
        HashSet<P> RoadPart(P at)
        {
            if(!Road(at))return new HashSet<P>();
            var run=Section(at);
            if(run!=null)return run.Cells.ToHashSet();
            var part=new HashSet<P>{at};
            var todo=new Queue<P>();
            todo.Enqueue(at);
            while(todo.Count>0)
            {
                var p=todo.Dequeue();
                foreach(var d in Steps)
                {
                    var q=p+d;
                    if(Road(q)&&!part.Contains(q)&&Section(q)==null&&part.Add(q))todo.Enqueue(q);
                }
            }
            return part;
        }
        internal HashSet<P> SelectRoads(P a,P b,bool mirror)
        {
            var protectedCells=ProtectedRoads();
            var visited=new HashSet<P>();
            var result=new HashSet<P>();
            foreach(var p in Box(a,b))
            {
                if(!Road(p)||visited.Contains(p))continue;
                var part=RoadPart(p);
                visited.UnionWith(part);
                if(mirror)
                {
                    var other=RoadPart(Opposite(p));
                    if(!other.SetEquals(part.Select(Opposite)))continue;
                    part.UnionWith(other);
                }
                if(!part.Overlaps(protectedCells))result.UnionWith(part);
            }
            return result;
        }
        internal HashSet<P> WithOrphanJunctions(HashSet<P> selected)
        {
            var result=new HashSet<P>(selected);
            var visited=new HashSet<P>(selected);
            var protectedCells=ProtectedRoads();
            foreach(var p in selected)
                foreach(var d in Steps)
                {
                    var q=p+d;
                    if(!Road(q)||!visited.Add(q)||Section(q)!=null)continue;
                    var joint=RoadPart(q);
                    visited.UnionWith(joint);
                    if(joint.Overlaps(protectedCells))continue;
                    if(!joint.Any(t=>Steps.Any(v=>Road(t+v)&&!joint.Contains(t+v)&&!selected.Contains(t+v))))
                        result.UnionWith(joint);
                }
            return result;
        }
        internal HashSet<P> EraseTarget(P point,bool mirror)=>WithOrphanJunctions(SelectRoads(point,point,mirror));
        internal P RoadDelta(P start,P delta,bool mirror)=>mirror&&!North(start)?-delta:delta;
        internal P RoadDestination(P p,P delta,bool mirror)=>mirror&&!North(p)?p-delta:p+delta;
        internal HashSet<P> MoveRoads(HashSet<P> selected,P delta,bool mirror)
        {
            var blocked=ProtectedRoads();
            var occupied=Occupied();
            var moved=selected.Select(p=>RoadDestination(p,delta,mirror)).ToHashSet();
            Require(selected.Count>0&&selected.All(Road)&&!selected.Overlaps(blocked),"Select an editable road.");
            Require(moved.Count==selected.Count&&moved.All(p=>Inside(p)&&!blocked.Contains(p)&&
                (selected.Contains(p)||Grid.ClassAt(p.x,p.y)==ZClass.Ground&&!Grid.LavaAt(p.x,p.y)&&!occupied.Contains(p))),
                "Move roads onto clear ground.");
            Clear(selected.Except(moved));
            foreach(var p in moved.Except(selected))Paint(p,ZClass.Road);
            return moved;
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
        internal void Analyze(HashSet<P> reachable=null,HashSet<P> occupied=null)
        {
            int w=Grid.width,h=Grid.height;
            var grid=Map.MatchGrid();
            var world=ZWorld.PortfolioDeployment(Map,grid,out _);
            if(occupied!=null)
                foreach(var obj in world.Objects)
                {
                    if(obj.Type=="flag")continue;
                    int tile=ZConst.TILE;
                    for(int y=obj.LocY/tile;y<=(obj.LocY+obj.HeightPix-1)/tile;y++)
                        for(int x=obj.LocX/tile;x<=(obj.LocX+obj.WidthPix-1)/tile;x++)
                            occupied.Add(new P(x,y));
                }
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
