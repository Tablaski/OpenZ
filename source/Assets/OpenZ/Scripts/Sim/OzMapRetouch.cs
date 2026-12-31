// OpenZ-VK (GPL-3.0).
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Obj = OpenZ.Sim.ZMapData.Obj;
using P = UnityEngine.Vector2Int;

namespace OpenZ.Sim
{
    // One transaction per release, including changes to connected terrain.
    internal sealed class OzMapRetouch
    {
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
        internal OzMapRetouch(OzPortfolioMap source)
        {
            Map = Baseline = Copy(source);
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
                Require(OzPortfolioMap.ValidGrid(Grid), "Unsupported layout or object outside map.");
                foreach(var fort in Grid.objects.Where(Fort))
                {
                    int y=fort.y+(fort.owner=="blue"?12:-6);
                    var apron=new RectInt(fort.x,y,10,6);
                    foreach(var p in apron.allPositionsWithin)
                        Require(Dry(p)&&!Grid.LavaAt(p.x,p.y),"Keep six dry rows outside each fort.");
                    var lane=new RectInt(fort.x+4,y,2,6);
                    Require(!Grid.objects.Any(v=>(Rock(v)||v.ot==2||v.Type=="hut")&&Bounds(v).Overlaps(lane)),
                        "Leave a two-tile exit for fort vehicles.");
                }
                if (!Map.ValidCannonGuards()) Map.cannonGuards = Array.Empty<OzPortfolioMap.CannonGuard>();
                Require(Map.startingVehicles==null||Map.startingVehicles.Length==0||
                    Map.startingVehicles.Length==OzPortfolioMap.VehicleSlots(Grid).Length,"Reset vehicle defaults first.");
                Require(JsonUtility.ToJson(Map) != JsonUtility.ToJson(before), "Nothing to change here.");
                Analyze();
                Require(Access != "Disconnected", "No route even after bridge repairs.");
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
                if(!Inside(p) || busy.Contains(p)) continue;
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
                owner=="blue"?"red":owner=="red"?"blue":"neutral");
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
            if((item.ot is 4 or 5) && owner!="neutral")
            {
                // Deployment slots supersede placed vehicles. Do not lose existing custom armies.
                Require(!Map.HasStartingVehicleSlots || Map.startingVehicleSlots.All(string.IsNullOrEmpty),
                    "Custom army active. Use Starting slots.");
                Map.startingVehicleSlots=null;
                Require((Map.startingVehicles?.Length is null or 0) && Map.vehicleChoice==0,"Reset vehicle defaults first.");
            }
            CheckSpace(item);
            Grid.objects.Add(item);
            Map.authoredPickups=true;
        }
        internal void ChangeOwner(P p,string owner)
        {
            var item=At(p);
            Require(item!=null&&item.ot is 3 or 4 or 5,"Choose a cannon, vehicle or squad.");
            Require(!Grid.objects.Any(v=>Fort(v)&&Bounds(v).Contains(Point(item))),"Use Fort turrets.");
            if(item.ot is 4 or 5)
            {
                Require(!Map.HasStartingVehicleSlots||Map.startingVehicleSlots.All(string.IsNullOrEmpty),
                    "Custom army active. Use Starting slots.");
                Require((Map.startingVehicles?.Length is null or 0)&&Map.vehicleChoice==0,"Reset vehicle defaults first.");
                Map.startingVehicleSlots=null;
            }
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

        internal void Move(P a,P b,bool remove)
        {
            var o=At(a);
            Require(o!=null,"Click an object or a rock group.");
            if(Bridge(o))
            {
                Require(!remove,"Click Bridge to change the deck state.");
                MoveBridge(o,b-a);return;
            }
            var delta=b-a;
            Require(remove||delta!=P.zero,"Drag to a new location.");
            if(o.owner!="neutral" && (o.ot==4 && (Map.HasStartingVehicleSlots || Map.startingVehicles?.Length>0 || Map.vehicleChoice!=0) || o.ot==5 && Map.startingVehicleSlots?.Length==8))
                throw new InvalidOperationException("Use Starting slots for deployment overrides.");
            if(Rock(o))
            {
                var all=Grid.objects.Where(Rock).ToDictionary(Point);
                var cluster=new HashSet<P>{Point(o)};
                var queue=new Queue<P>(cluster);
                while(queue.Count>0)
                {
                    var p=queue.Dequeue();
                    foreach(var q in Box(p-P.one,p+P.one))
                        if(all.ContainsKey(q)&&cluster.Add(q))queue.Enqueue(q);
                }
                Grid.objects.RemoveAll(v=>Rock(v)&&cluster.Contains(Point(v)));
                if(remove)return;
                var busy=Occupied();
                var cells=cluster.Select(p=>p+delta).Where(p=>p.y>=2 && Grid.ClassAt(p.x,p.y)==ZClass.Ground&&!busy.Contains(p)).ToList();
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
        internal sealed class Suggestion
        {
            internal readonly string Kind;
            internal readonly P[] Cells;
            internal bool Selected=true,Available=true;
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
            internal IEnumerable<Suggestion> Remaining=>findings.Where(s=>s.Available);
            internal int Total=>findings.Count;
            internal RoadReport(OzMapRetouch editor,P a,P b)
            {
                Start=P.Min(a,b);End=P.Max(a,b);
                editor.Scan(Start,End,false,findings);
            }
            internal void Refresh(OzMapRetouch editor)
            {
                var current=new List<Suggestion>();
                editor.Scan(Start,End,false,current);
                var keys=current.Select(s=>(s.Kind,s.Cells[0],s.Cells.Last(),s.Cells.Length)).ToHashSet();
                foreach(var s in findings)
                    s.Available=keys.Contains((s.Kind,s.Cells[0],s.Cells.Last(),s.Cells.Length));
            }
            internal void Apply(OzMapRetouch editor)
            {
                Refresh(editor);
                var chosen=Remaining.Where(s=>s.Selected).ToArray();
                Require(chosen.Length>0,"No matching sections. Run the scan again.");
                editor.Clear(chosen.SelectMany(s=>s.Cells));
            }
        }
        internal HashSet<P> Scan(P a,P b,bool manual,List<Suggestion> report=null)
        {
            var found=new HashSet<P>();
            var area=new RectInt(Math.Min(a.x,b.x),Math.Min(a.y,b.y),Math.Abs(a.x-b.x)+1,Math.Abs(a.y-b.y)+1);
            var visited=new HashSet<P>();
            var protectedCells=Occupied();
            if(!manual)
                foreach(var fort in Grid.objects.Where(Fort))
                    foreach(var p in new RectInt(fort.x+4,fort.y+(fort.owner=="blue"?12:-6),2,6).allPositionsWithin)
                        protectedCells.Add(p);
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
                var d=r.Along;var n=r.Across;
                var left=r.Start-d;var right=r.End+d;
                bool stub=r.Length<=5 && (!Road(left)||!Road(right));
                bool duplicate=false;
                // Keep the first through lane. Remove only a second lane connected at both ends.
                for(int gap=4;gap<=9&&!duplicate;gap++)
                    duplicate=Box(r.Start-n*gap,r.End-n*(gap-1)).All(Road)
                        &&Box(left-n*gap,left+n).All(Road)&&Box(right-n*gap,right+n).All(Road);
                if(duplicate||stub)report?.Add(new Suggestion(duplicate?"Double road":"Short end",r.Cells));
                if(manual||stub||duplicate)found.UnionWith(r.Cells);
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
        internal void Analyze()
        {
            int w=Grid.width,h=Grid.height;
            var grid=Map.MatchGrid();
            var path=new ZPathFinder();
            path.Reset(w,h);
            for(int i=0;i<w*h;i++)
            {
                var tile=(ZClass)grid.classes[i];
                path.SetTileInfo(i%w,i/w,tile switch {
                    ZClass.Road=>PfTile.Road, ZClass.Ground=>PfTile.Normal,
                    ZClass.Water=>PfTile.Water, _=>PfTile.Impassable });
            }
            var decks=new List<Obj>();
            foreach(var o in grid.objects)
            {
                if(!Rock(o)&&o.ot!=2&&o.Type!="hut")continue;
                if(Bridge(o)&&o.health_percent==0)decks.Add(o);
                foreach(var p in Bounds(o).allPositionsWithin)
                {
                    if(Bridge(o)&&Center(o,p)&&o.health_percent>0)continue;
                    if(o.Type=="radar"&&p.x==o.x+3&&p.y==o.y+2)continue;
                    path.SetImpassable(p.x,p.y,true,Rock(o)||o.Type=="hut");
                }
            }
            bool Center(Obj bridge,P p)=>(bridge.oid==6?p.x-bridge.x:p.y-bridge.y) is 1 or 2;
            var teams=new[]{"red","blue"};
            var starts=teams.Select(t=>{
                var fort=grid.objects.First(v=>Fort(v)&&v.owner==t);
                return new P(fort.x+4,t=="blue"?fort.y+12:fort.y-2);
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
                        var o=decks[i];
                        P along=o.oid==6?P.up:P.right,across=o.oid==6?P.right:P.up;
                        var first=Point(o)+across;
                        var last=first+along*(o.extra_links+4);
                        if(!visited.Contains(first-along*2)&&!visited.Contains(last+along))continue;
                        foreach(var p in Bounds(o).allPositionsWithin)
                            if(Center(o,p))path.SetImpassable(p.x,p.y,false);
                        Seed(first-along);Seed(last);
                        decks.RemoveAt(i);repaired=true;
                    }
                    if(count==decks.Count)break;
                }
                if(repaired&&Reach())Access="Repair required";
                else
                {
                    // Initial ruins also receive a timed repair in ZWorld.
                    foreach(var deck in decks)
                        foreach(var p in Bounds(deck).allPositionsWithin)
                            if(Center(deck,p))path.SetImpassable(p.x,p.y,false);
                    Access=decks.Count>0&&Reach()?"Auto repair only":"Disconnected";
                }
            }
            int Value(Obj v)=>v.ot switch {3=>ZWorld.FortTurretPower(v.Type)+1,4=>new[]{2,3,5,7,3,6,1}[v.oid],
                5=>1+v.oid,_=>0};
            int[] power=teams.Select(t=>grid.objects.Where(v=>v.owner==t).Sum(Value)).ToArray();
            for(int s=0;s<2;s++)
                if(Map.HasStartingVehicleSlots)
                    foreach(var kind in Map.StartingVehicleChoices(s==1))
                        if(!string.IsNullOrEmpty(kind))power[s]+=Types[2].Contains(kind)||Types[3].Contains(kind)
                            ?Value(New(kind,teams[s],P.zero)):4;
            var defense=teams.Select(t=>{
                var fort=grid.objects.First(v=>Fort(v)&&v.owner==t);
                return grid.objects.Where(v=>v.ot==3&&v.owner==t&&Bounds(fort).Contains(Point(v))).Sum(Value);
            }).ToArray();
            var army=new[]{power[0]-defense[0],power[1]-defense[1]};
            var pickups=new int[2];
            foreach(var o in targets.Skip(flags.Count))
            {
                int j=Index(Point(o)),delta=paths[0][j]-paths[1][j];
                if(Math.Abs(delta)>Math.Max(ZWorld.NeutralStartCostTolerance,Math.Min(paths[0][j],paths[1][j])/8))pickups[delta<0?0:1]+=Math.Max(1,Value(o));
            }
            var avg=paths.Select(v=>flags.Select(f=>v[Index(Point(f))]).OrderBy(i=>i).Take(3).DefaultIfEmpty().Average()/100).ToArray();
            double Gap(double a,double b)=>100*Math.Abs(a-b)/Math.Max(1,Math.Max(a,b));
            var time=Gap(avg[0],avg[1]);var strength=Gap(power[0],power[1]);
            Warning=time>12.5||strength>10||defense[0]!=defense[1]||pickups[0]!=pickups[1]||Access!="Open";
            Report=$"R/B   Army {army[0]}/{army[1]}   Fort {defense[0]}/{defense[1]}   Pickups {pickups[0]}/{pickups[1]}   Flags {avg[0]:0.#} / {avg[1]:0.#}  ({time:0.#}%)";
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
