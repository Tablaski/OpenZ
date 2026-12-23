using System;
using System.Collections.Generic;

namespace OpenZ.Sim
{
                 
                                                                                                                                         
                                                                                                                                      
                                            
                                                                                                                                  
                                             
                                                                                                                                         
                                                                                                                                         
                                                                                        
                                                                                                                                           
                                                                                                                                            
                                                                                                                                         
                                                            
                                                                                                                                        
                                                                                                                                          
                                                                        
                                                                                           
                  
    public sealed partial class ZWorld
    {
        /// <summary>1.2 item 6: this world never ends its game (the playground). Default off.</summary>
        public bool NoGameEnd;
                                                                                                                                            
        public double FlagHoldSec;
        /// <summary>The obstacle's default hit points (the playground's holo obstacle).</summary>
        public const int PlaygroundObstacleHp = 10000;

        Dictionary<int, double> flagChangedAt;

                                                                                                                                           
                                                                                                                                             
        bool FlagCaptureAllowed(ZObject f)
        {
            if (FlagHoldSec <= 0 || f == null) return true;
            if (flagChangedAt == null) flagChangedAt = new Dictionary<int, double>();
            if (flagChangedAt.TryGetValue(f.Id, out double at) && Time - at < FlagHoldSec) return false;
            flagChangedAt[f.Id] = Time;
            return true;
        }

                                                                                                                                      
        public double FlagChangedAt(ZObject f) => f != null && flagChangedAt != null && flagChangedAt.TryGetValue(f.Id, out double at) ? at : -1;

                                                                                                                                             
                                                                                                                                        
                                                                                              
        public bool ObstacleSpotFree(int tx, int ty, int tiles, out string why)
        {
            why = null;
            if (Map == null || tiles < 1) { why = "edge"; return false; }
            if (tx < 1 || ty < 1 || tx + tiles > Map.width - 1 || ty + tiles > Map.height - 1) { why = "edge"; return false; }
            var probe = new ZObject { WidthPix = tiles * 16, HeightPix = tiles * 16 };
            probe.SetCords(tx * 16, ty * 16);
            foreach (var o in Objects)
                if (!o.Destroyed && o.KillAt < 0 && o.Type == WreckType && probe.IntersectsObject(o)) { why = "obstacle"; return false; }
            foreach (var o in Objects)
                if (!o.Destroyed && o.KillAt < 0 && o.Type == "flag" && probe.IntersectsObject(o)) { why = "flag"; return false; }
            foreach (var o in Objects)
                if (!o.Destroyed && o.KillAt < 0 && (o.Kind == ZKind.Vehicle || o.Kind == ZKind.Cannon) && o.Owner == Team.Neutral && probe.IntersectsObject(o)) { why = "empty"; return false; }
            foreach (var o in Objects)
                if (!o.Destroyed && o.KillAt < 0 && o.IsUnit && probe.IntersectsObject(o)) { why = "unit"; return false; }
            for (int j = ty; j < ty + tiles; j++)
                for (int i = tx; i < tx + tiles; i++)
                {
                    var c = Map.ClassAt(i, j);
                    if (c != ZClass.Ground && c != ZClass.Road) { why = "ground"; return false; }
                    if (!Path.TilePassable(i, j, true)) { why = "obstacle"; return false; }
                }
            return true;
        }

                                                                                                                                           
                                                                                                                                    
                                                                                                                                        
                                                 
        public ZObject PlaceObstacle(int tx, int ty, int tiles, int hp, out string why)
        {
            if (!ObstacleSpotFree(tx, ty, tiles, out why)) return null;
            var o = CreateObject("map_item", WreckType, tx * 16, ty * 16, Team.Neutral);
            o.WidthPix = o.HeightPix = tiles * 16; o.SetCords(tx * 16, ty * 16);
            o.IsDestroyableImpass = true;                                                 // SetClassFlags gave AttackedByExplosives
            o.MaxHealth = o.Health = Math.Max(1, hp);
            SetMapImpassables(o);                                                         // the whole footprint, destroyable
            return o;
        }

        /// <summary>Takes o out of the world at once, without a death: a squad member takes its whole squad (the members first, then the
        /// leader, so no hand-over happens), each through the game's DeleteObject (group, barriers: an obstacle's tiles get their map
        /// class back, every object forgets it). Its KillAt is set, so the view and the selection treat it as gone. The flag list, the flag
        /// hold and the playable-shuttle slot forget it too. Returns the objects removed (0 = not in this world).</summary>
        public int RemoveNow(ZObject o)
        {
            if (o == null) return 0;
            var lead = o.Leader != null && Get(o.Leader.Id) == o.Leader ? o.Leader : o;
            int n = 0;
            for (int i = lead.Minions.Count - 1; i >= 0; i--)
                if (TakeOutNow(lead.Minions[i])) n++;
            if (TakeOutNow(lead)) n++;
            return n;
        }

        /// <summary>1.3 item 2: the Unit editor's NUKE blasts queued so far in this world (checks).</summary>
        public int PlaygroundNukes;

                                                                                                                                      
                                                                                                                                        
                                                                                                                                            
                                                                                                                    
                                
                                                                                                                                            
                                                                                                                                        
                                                                                
                                                                                                                                          
                                                                                                                                         
                                                                                                                                         
                                                                                                                            
                                                                                                                                             
                                                                                                                                    
                                                                                   
                                                                                                                                  
                                                                                                                            
                   
                                                                                                                                            
                                                                                  
                                                                                                                                                        
                                                                                                                                                           
                                                                                                                                                       
                                                                                                                                                         
        public void PlaygroundNuke(int x, int y, int radiusPx, double pace = 1.0, int killPx = -1)
        {
            if (radiusPx <= 0) return;
            if (double.IsNaN(pace) || pace <= 0.0) pace = 1.0;
            pace = Math.Max(0.05, Math.Min(40.0, pace));
            if (killPx < 0 || killPx > radiusPx) killPx = radiusPx;
            var wv = new PlaygroundNukeWave { Number = PlaygroundNukes + 1, X = x, Y = y, RadiusPx = radiusPx, KillPx = killPx, T0 = Time, Pace = pace };
            for (int k = 1; k <= 100000; k++)
            {
                double front = NukeWaveRadiusM((k - 1) * ZConst.TICK / pace) * 8.0;                                 // px (8 a metre); the front one tick back: never ahead of the ring
                int r = front >= radiusPx ? radiusPx : (int)Math.Ceiling(front);                                   // a centre under it: the front of this very tick is at least 0.35 m further (x4, 15 m)
                missiles.Add(new ZMissile { x = x, y = y, radius = r, damage = ZConst.MAX_UNIT_HEALTH, team = Team.Neutral, nuke = true, explodeTime = Time + (k - 0.5) * ZConst.TICK });   // bursts in the k-th tick from now (the half tick: no float slip); added between ticks (the View's impact), so no queue tick
                wv.Steps++;
                if (r >= radiusPx) break;
            }
            (nukeWaves ??= new List<PlaygroundNukeWave>()).Add(wv);
            PlaygroundNukes++;
        }

        // 1.3 item 2: the numbers of the levels' shockwave ring (View/FxV3/OpenZFortShockwave.RadiusAt, the inverse of OpenZEnding.Delay):
        // 4 m at the blast, 4 + 91 (1 - (1 - t/1.8)^3) m up to 95 m at 1.8 s, then OpenZEnding.WaveOuterSpeed (35) m/s. Copied because the
        // Sim is pure C#; the counted check (View/OzUeNukeCheck.cs N9) proves this curve and the View's are the same.
        public const double NukeWaveStartM = 4.0, NukeWaveGrowM = 91.0, NukeWaveEaseSec = 1.8, NukeWaveOuterMps = 35.0;

        /// <summary>1.3 item 2: the front's radius (m) t seconds of the ring's clock after the blast (= OpenZFortShockwave.RadiusAt).</summary>
        public static double NukeWaveRadiusM(double t)
        {
            if (t <= 0.0) return NukeWaveStartM;
            if (t <= NukeWaveEaseSec) { double k = 1.0 - t / NukeWaveEaseSec; return NukeWaveStartM + NukeWaveGrowM * (1.0 - k * k * k); }
            return NukeWaveStartM + NukeWaveGrowM + (t - NukeWaveEaseSec) * NukeWaveOuterMps;
        }

                                                                                                                                           
                                                                   
        public static double NukeWaveTimeAt(double distM)
        {
            if (distM <= NukeWaveStartM) return 0.0;
            double top = NukeWaveStartM + NukeWaveGrowM;
            if (distM <= top) return NukeWaveEaseSec * (1.0 - Math.Pow(1.0 - (distM - NukeWaveStartM) / NukeWaveGrowM, 1.0 / 3.0));
            return NukeWaveEaseSec + (distM - top) / NukeWaveOuterMps;
        }

        /// <summary>1.3 item 2: one NUKE's wave in the rules: its number (1 = the first of this world), centre and kill radius (px), the rule
        /// time of the call, the pace (rule seconds per ring second), the steps queued, and the objects its front has reached.</summary>
        public sealed class PlaygroundNukeWave
        {
            /// <summary>KillPx: the inner ring that takes all the HP (1.3 final); RadiusPx: the wave's outer edge (the band between them is damaged).</summary>
            public int Number, X, Y, RadiusPx, KillPx, Steps;
            public double T0, Pace;
            /// <summary>CLEAR FIELD came before its last step: the rest was dropped.</summary>
            public bool Cancelled;
            internal readonly HashSet<int> reached = new HashSet<int>();
            public int Reached => reached.Count;
        }

        /// <summary>1.3 item 2 (checks): one object the wave's front reached: the wave's number, the object, the rule seconds after the call,
        /// its centre's distance (px) at that tick, the step's front (px), and whether it was destroyed.</summary>
        public struct PlaygroundNukeHit
        {
            public int Wave, Id, StepRadiusPx;
            public string Type;
            public double AfterSec, DistPx;
            public bool Killed;
        }

        List<PlaygroundNukeWave> nukeWaves;
        List<PlaygroundNukeHit> nukeHits;
        static readonly PlaygroundNukeWave[] noWaves = new PlaygroundNukeWave[0];
        static readonly PlaygroundNukeHit[] noHits = new PlaygroundNukeHit[0];
        /// <summary>1.3 item 2 (checks): the NUKE waves of this world, oldest first.</summary>
        public IReadOnlyList<PlaygroundNukeWave> PlaygroundNukeWaves => nukeWaves != null ? (IReadOnlyList<PlaygroundNukeWave>)nukeWaves : noWaves;
        /// <summary>1.3 item 2 (checks): every object a NUKE wave's front reached, in the order of the ticks.</summary>
        public IReadOnlyList<PlaygroundNukeHit> PlaygroundNukeHits => nukeHits != null ? (IReadOnlyList<PlaygroundNukeHit>)nukeHits : noHits;

        /// <summary>The wave a NUKE step belongs to: the newest one at its centre that started at or before now.</summary>
        PlaygroundNukeWave NukeWaveOf(ZMissile m)
        {
            if (nukeWaves == null) return null;
            for (int i = nukeWaves.Count - 1; i >= 0; i--)
            {
                var w = nukeWaves[i];
                if (w.X == m.x && w.Y == m.y && w.T0 <= Time) return w;
            }
            return null;
        }

        /// <summary>ProcessMissileDamage hook (a NUKE step, after the radius and flag tests): true the first time the wave's front reaches o
        /// (the step then takes all its HP), false for every later step of the same wave (it was decided when the front passed it).</summary>
        bool PlaygroundNukeReach(ZMissile m, ZObject o)
        {
            var w = NukeWaveOf(m);
            return w == null || w.reached.Add(o.Id);
        }

        /// <summary>1.3 final: the outer band's share of the full HP, at the inner ring and at the wave's edge (%).</summary>
        public const int NukeBandMaxPct = 75, NukeBandMinPct = 25;

        /// <summary>ProcessMissileDamage hook (a NUKE step, after PlaygroundNukeReach): the HP the wave takes from o at distance mag (px). Inside the inner
        /// ring (or a wave without a band): all of it. In the band: NukeBandMaxPct % of its full HP at the inner ring, falling to NukeBandMinPct % at the
        /// edge, at most what it has. Integer per cent, no random draw.</summary>
        int PlaygroundNukeDamage(ZMissile m, ZObject o, float mag)
        {
            var w = NukeWaveOf(m);
            if (w == null || w.KillPx >= w.RadiusPx || mag < w.KillPx) return o.Health;
            double share = Math.Max(0.0, Math.Min(1.0, (w.RadiusPx - (double)mag) / (w.RadiusPx - w.KillPx)));   // 1 at the inner ring, 0 at the edge
            int pct = NukeBandMinPct + (int)Math.Floor((NukeBandMaxPct - NukeBandMinPct) * share);
            long dmg = ((long)o.MaxHealth * pct + 99) / 100;
            return (int)Math.Max(1, Math.Min(o.Health, dmg));
        }

        /// <summary>ProcessMissileDamage hook (a NUKE step, after the damage): the record the counted check reads.</summary>
        void PlaygroundNukeNote(ZMissile m, ZObject o, float mag, int hp0)
        {
            var w = NukeWaveOf(m);
            if (w == null) return;
            (nukeHits ??= new List<PlaygroundNukeHit>()).Add(new PlaygroundNukeHit
            {
                Wave = w.Number, Id = o.Id, Type = o.Type, AfterSec = Time - w.T0, DistPx = mag, StepRadiusPx = m.radius, Killed = hp0 > 0 && o.Health <= 0
            });
        }

        /// <summary>1.3 item 2: CLEAR FIELD (View/OzUePlayground.cs ClearQuiet): the steps of a running NUKE wave that have not burst yet are
        /// dropped, so a unit placed on the cleared field is not hit by a wave that came before it. Returns the steps dropped.</summary>
        public int PlaygroundNukeCancel()
        {
            int n = missiles.RemoveAll(m => m.nuke) + newMissiles.RemoveAll(m => m.nuke);
            if (n > 0 && nukeWaves != null) nukeWaves[nukeWaves.Count - 1].Cancelled = true;
            return n;
        }

        bool TakeOutNow(ZObject x)
        {
            if (x == null || Get(x.Id) != x) return false;
            if (x.KillAt < 0) x.KillAt = Time;
            DeleteObject(x);
            Flags.Remove(x);
            flagChangedAt?.Remove(x.Id);
            if (PlayableShuttle == x) PlayableShuttle = null;
            return true;
        }
    }
}
