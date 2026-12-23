using System;
using System.Collections.Generic;

namespace OpenZ.Sim
{
                 
                                                                                                                                              
                                                                                                                                            
                                                                                                                                       
                                                                                                                           
                                                                                                                                           
                                                                                                                                             
                                                                                                                                                                                                    
                                                                                                                                            
                                                                                                                                        
                                                                                                                                      
                                                                                                                                              
                                                                                                                                              
                                                                                          
                  
    public partial class ZObject
    {
        /// <summary>DV65: died under an enemy vehicle (the view's pancake, the crush death sound).</summary>
        public bool Squashed;
        /// <summary>DV65: the vehicle that hit this robot last (-1 = none), when, the push direction (px, unit) and a glancing (side) hit.</summary>
        public int RunOverBy = -1;
        public double RunOverAt = -1;
        public float RunOverDirX, RunOverDirY;
        public bool RunOverGlancing;
    }

    public sealed partial class ZWorld
    {
        /// <summary>DV65 (see ZWorld.RunOver.cs). PlayerPrefs oz_run_over; ZGame sets it at every start.</summary>
        public static bool RunOverDeviation = true;
        public const double RunOverHurtFrac = 0.25, RunOverGlanceFrac = 0.10, RunOverSquashDelay = 0.25, RunOverRehit = 3.0;                                                                                     
        /// <summary>DV65 hull box per chassis (fractions of ZPathing.VehicleRadiusOf): half width; the squash zone (lateral, along).</summary>
        public const double RunOverHalfWidth = 0.8, RunOverSquashLat = 0.7, RunOverSquashAlong = 0.8;                                                                                                            
                                                                                                                        
        public int RunOverHits { get; private set; }
        public int RunOverGlances { get; private set; }
        public int RunOverSquashes { get; private set; }

        /// <summary>DV65: v may drive into r (and r walk into v) without the spacing gate: a moving crewed vehicle and an enemy robot.</summary>
        // Original chart items retain their blocking tile, health, projectile rules
        // and replay ID. Only a moving tracked hull that actually reaches the
        // prop can trample it. Being near a hut or spawning beside it does nothing.
        List<ZObject>[] trample;
        int trampleStride;
        void IndexBrush()
        {
            if(!RunOverDeviation || !DetailPropsDeviation)return;
            switch(Map.file)
            {
                case "p02_bb_orig05.map": case "p02_bb_orig06.map": case "p02_bb_orig07.map":
                case "p02_bb_orig08.map": case "p02_bb_orig09.map": case "p02_bb_orig11.map":
                case "p02_bb_orig12.map": case "p02_bb_orig13.map": case "p02_bb_orig14.map":
                case "p02_bb_orig15.map": case "p02_bb_orig19.map":break;
                default:return;
            }
            trampleStride=(Map.width+7)>>3;
            trample=new List<ZObject>[trampleStride*((Map.height+7)>>3)];
            foreach(var p in Objects)
            {
                if(p.Destroyed||p.Kind!=ZKind.MapItem || !(p.Type=="hut" || IsTreeTile(p) ||
                   (Map.planet=="jungle" && (p.Type=="map_object19"||p.Type=="map_object20"||p.Type=="map_object18"))))continue;
                int x=p.CenterX>>7,y=p.CenterY>>7;
                if(x<0||y<0||x>=trampleStride||y*trampleStride>=trample.Length)continue;
                (trample[x+trampleStride*y]??=new List<ZObject>(4)).Add(p);
            }
        }
        void BrushContact(ZObject v,double hx,double hy,double front,double side)
        {
            bool saplingsOnly=v.Type!="light"&&v.Type!="medium"&&v.Type!="heavy"&&v.Type!=ZMTank.Type&&
                               v.Type!="apc"&&!ZBigTanks.Is(v.Type);
            if(saplingsOnly)
            {
                // L12 keeps its thaw larches off the walk grid. The other
                // ground vehicles can reach their trunks just like tanks.
                // Keep the outside wheel clear of the next 16 px lane.
                if(Map.file!="p02_bb_orig12.map" ||
                   (v.Type!="jeep" && v.Type!="crane" && v.Type!="missile_launcher"))return;
                side=Math.Min(side,12.0);
            }
            int x=v.CenterX,y=v.CenterY;
            // Each cell is eight tiles. Four buckets at most, in canonical order.
            int reach=(int)(front+side)+10;
            int x1=Math.Min(trampleStride-1,(x+reach)>>7),y1=Math.Min(trample.Length/trampleStride-1,(y+reach)>>7);
            for(int j=Math.Max(0,(y-reach)>>7);j<=y1;j++)
            for(int i=Math.Max(0,(x-reach)>>7);i<=x1;i++)
            {
                var cell=trample[i+j*trampleStride];
                if(cell==null)continue;
                for(int k=0;k<cell.Count;k++)
                {
                    var p=cell[k];
                    if(p.Destroyed||p.KillAt>=0)continue;
                    if(saplingsOnly && (p.Source!=null || p.Type!=DetailPropType ||
                       p.IsDestroyableImpass || !IsTreeTile(p)))continue;
                    int dx=p.CenterX-x,dy=p.CenterY-y;
                    double a=dx*hx+dy*hy,b=Math.Abs(dy*hx-dx*hy);
                    double r=p.Type=="hut"?6.5:3.75;
                    // Inset the collision hull. Do not clear the adjacent lane
                    // while driving tangentially past or turning away from a tree.
                    if(a<0||a>front*.91+r||b>side*.91+r)continue;
                    double da=Math.Max(0,a-front*.91),db=Math.Max(0,b-side*.91);
                    if(da*da+db*db>r*r)continue;
                    p.SetHealth(0);
                    UpdateObjectHealth(p,v.Id);
                }
            }
        }

        public static bool RunOverPair(ZObject v, ZObject r) =>
            RunOverDeviation && v != null && r != null && v.Kind == ZKind.Vehicle && r.Kind == ZKind.Robot && v.Owner != Team.Neutral && r.Owner != Team.Neutral
            && v.Owner != r.Owner && v.Drivers.Count > 0 && ZPathing.Moving(v) && !r.IsFortDefender && !r.IsEvilZod;

        /// <summary>ZWorld.Tick after the pathing layer's end of tick: hull contacts of moving crewed vehicles with enemy robots.</summary>
        void RunOverTick()
        {
            if (!RunOverDeviation) return;
            int n = Objects.Count;
            bool fast = PerfFastRules;                                                   // 1.3 item 25: the robots of Objects[0..n) listed once, same order (Sim/ZWorld.PerfRules.cs)
            if (fast) ListRunOverRobots(n);
            for (int i = 0, slot = 0; i < n && i < Objects.Count; i++)
            {
                // Appends cannot change the first n indices. On removal
                // resume at exactly the old loop's next raw index instead.
                if (fast && roRemoves == objRemoves)
                {
                    if (slot >= roVehicleIndices.Count) break;
                    i = roVehicleIndices[slot++];
                }
                var v = Objects[i];
                if (v.Kind != ZKind.Vehicle || v.Destroyed || v.KillAt >= 0 || v.Owner == Team.Neutral || v.Drivers.Count == 0) continue;
                if (!ZPathing.Moving(v) || v.PathHeld || v.RealMoveSpeed <= 0) continue;
                double dl = Math.Sqrt((double)v.Dx * v.Dx + (double)v.Dy * v.Dy);
                if (dl < 1e-6) continue;
                double hx = v.Dx / dl, hy = v.Dy / dl, px = -hy, py = hx;
                double halfLen = ZPathing.VehicleRadiusOf(v.Type), halfW = halfLen * RunOverHalfWidth;
                if (trample!=null) BrushContact(v,hx,hy,halfLen,halfW);
                bool listed = fast && roRemoves == objRemoves;                           // (nothing leaves Objects during the pass; if it ever did, Objects itself as before)
                var nbl = NbRunOverNear(v, n);                                           // 1.4 speed-up 5 (Sim/ZWorld.NeighbourGrid.cs): only the units in the 40 px box of the hull, same order
                int m = nbl != null ? nbl.Count : listed ? roRobots.Count : n;
                for (int j = 0; j < m && (nbl != null || listed || j < Objects.Count); j++)
                {
                    var r = nbl != null ? nbl[j] : listed ? roRobots[j] : Objects[j];
                    if (r.Kind != ZKind.Robot || r.Destroyed || r.KillAt >= 0 || r.Health <= 0 || r.Owner == Team.Neutral || r.Owner == v.Owner) continue;   // never the own team
                    if (r.IsFortDefender || r.PathInBuildingStage || r.FortRushOn || r.IsEvilZod) continue;
                    if (r.DriverOutOnHull) continue;                                                       // 1.4 DV171 final fix: a driver held while he climbs out of a tank is on its hull, not on the ground: not run over until his hold ends (Sim/ZObject.VehicleExit.cs)
                    double rx = r.CenterX - v.CenterX, ry = r.CenterY - v.CenterY;
                    if (Math.Abs(rx) > 40 || Math.Abs(ry) > 40) continue;
                    double along = rx * hx + ry * hy, lat = rx * px + ry * py, rr = ZPathing.Radius(r);
                    if (along < -halfLen * 0.3 || along > halfLen + rr || Math.Abs(lat) > halfW + rr) continue;   // not touching the hull (behind it: driving away)
                    bool fresh = r.RunOverBy != v.Id || Time - r.RunOverAt > RunOverRehit;
                    if (fresh)
                    {   // the hit: knocked down away from the impact, hurt
                        bool glancing = Math.Abs(lat) > halfW * 0.55;
                        double dx = hx, dy = hy;
                        if (glancing) { double s = lat >= 0 ? 1 : -1; dx = hx * 0.6 + px * s; dy = hy * 0.6 + py * s; double l = Math.Sqrt(dx * dx + dy * dy); dx /= l; dy /= l; }
                        r.RunOverBy = v.Id; r.RunOverAt = Time; r.RunOverDirX = (float)dx; r.RunOverDirY = (float)dy; r.RunOverGlancing = glancing;
                        if (r.KnockUntil <= Time + 1e-9)
                        {
                            uint h = unchecked((uint)r.Id * 2654435761u ^ (uint)v.Id * 40503u ^ (uint)(long)Math.Round(Time * 1000.0) * 374761393u);
                            h ^= h >> 15; h = unchecked(h * 2246822519u); h ^= h >> 13;
                            r.KnockAt = Time; r.KnockUntil = Time + KnockBaseSec + KnockSpreadSec * (h % 1000u) / 1000.0;
                        }
                        int hurt = Math.Max(1, (int)(r.MaxHealth * (glancing ? RunOverGlanceFrac : RunOverHurtFrac)));   // head-on 25 %, glancing 10 % (never below 1 HP)
                        r.SetHealth(Math.Max(1, r.Health - hurt));
                        r.LastEnemyHit = Time;
                        RunOverHits++; if (glancing) RunOverGlances++;
                        Events.Add(new ZEvent { type = ZEventType.RunOverHit, objId = r.Id, otherId = v.Id, x = r.CenterX, y = r.CenterY, value = hurt, flag = glancing });
                        continue;
                    }
                    if (Time - r.RunOverAt < RunOverSquashDelay) continue;                                // he falls first
                    if (Math.Abs(lat) > halfW * RunOverSquashLat || along > halfLen * RunOverSquashAlong || along < -halfLen * 0.6) continue;
                    r.Squashed = true;                                                                     // driven over: flattened
                    r.SetHealth(0);
                    UpdateObjectHealth(r, v.Id);                                                           // Death event, veterancy credit to the crew
                    RunOverSquashes++;
                }
            }
        }
    }
}
