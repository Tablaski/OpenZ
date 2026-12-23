                                                                                                                                         
                                                                                                                                       
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                   
                                                                                                                                            
                                                                                                                                           
                                                                                                                                          
                                                           
                                                                                                                                        
                                                                                                                                          
                                                                                                                                           
                                                                                                                                         
                                                                                                                                            
                                                                                                                                          
                                                       
                                                                                
                  
    public sealed partial class L07HutAnimals
    {
        public static bool PenguinCalm = true;
        const float PenFaceFull = 20f, PenFaceStop = 60f;

        /// <summary>Share of the walk speed while the body still turns to its way: 1 within 20 deg, 0 past 60 deg.</summary>
        float PenFaceK(Animal a, Vector3 dir)
        {
            float way = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            float off = Mathf.Abs(Mathf.DeltaAngle(a.drawYaw, way));
            return Mathf.Clamp01((PenFaceStop - off) / (PenFaceStop - PenFaceFull));
        }

        bool PenCalmHere(Animal a) => a.kind == Kind.Penguin && PenguinCalm && PenguinSimple;
        bool PenColonyFlat(Animal a) => PenCalmHere(a) && huts[a.hut].colony;

                                                                                                                               
        //   4 SHORE HEIGHT: PenDrawPos follows the stepped shore relief (game.GroundY / the water surface) through a 0.15 s damp: the body
        //     bobs at every shore step. Calm: the same target through a 0.5 s damp (PenCalmDamp), the same 1.2 m snap and 4 m/s cap.
        //   5 SHORE PITCH: PenPitch probes the ground 1.1 m ahead and behind (2.2 m apart) and on water tiles takes the water level by the
        //     rules class, so the target jumps at tile borders as the body turns. Calm: a WALKING (or running) penguin stays upright (pitch
        //     eased to 0 in 0.3 s); an idle one keeps the eased ground tilt.
        //   Same switch PenguinCalm (and PenguinSimple), level 10 only (PenguinEase + penWater, Kind.Penguin): level 7 never passes here.
        public const float PenCalmDamp = 0.5f;

        /// <summary>Pose: the drawn place, height damped over 0.5 s (calm penguins).</summary>
        Vector3 PenCalmDrawPos(Animal a, float dt)
        {
            PenArrays();
            float y = PenSurf(a.pos.x, a.pos.z, a.pos.y); int i = a.idx;
            if (float.IsNaN(penY[i]) || Mathf.Abs(penY[i] - y) > 1.2f || dt <= 0f) { penY[i] = y; penYV[i] = 0f; PenSnaps++; }
            else penY[i] = Mathf.SmoothDamp(penY[i], y, ref penYV[i], PenCalmDamp, 4f, dt);
            return new Vector3(a.pos.x, penY[i], a.pos.z);
        }

                                                                                                                                                               
        float PenCalmPitch(Animal a, float dt) => 0f;

                                                                                                                                           
                                                                                                                      
                                                                                                                                                   
                                                                                                                                             
                                                                                                                                        
                                                                                                                                            
                                                                                                                                              
                                                                                                                                            
                                                                                     
                                                                                                                                               
                                                                                                                                                
                                                                                                                                                
                                                                                                                                               
                                                                                                                                               
                                                                                                                                   
                                                                                                                                             
                                                                                                                                            
                                                                                                                                            
                                                             
        public const float PenCalmShoreMargin = 0.5f, PenCalmIdleMin = 6f, PenCalmIdleMax = 10f;
                                                                                     
        public static int PenCalmMoved;
        float[] penTurnAt;

        /// <summary>Dry for a calm penguin: not open water and, where the drawn shore picture is known, 0.5 m inland of its water line.</summary>
        bool PenCalmDry(float x, float z)
        {
            if (OzL10Life.OpenWater(game, x, z)) return false;
            float d = PenS16(x, z); if (float.IsNaN(d)) d = ShoreNew(x, z);
            return float.IsNaN(d) || d >= PenCalmShoreMargin;
        }

        // the drawn line of kit l10_shores16 when it is on (global _OzL10Shore16 = 1): read from its picture by the Resources path (readable
        // import), so this kit does not need that kit's code; NaN = off / missing (then the _ShoreNew picture of PenShoreLoad)
        static Texture2D penS16; static bool penS16Tried;
        static readonly int PenS16OnId = Shader.PropertyToID("_OzL10Shore16");
        static float PenS16(float x, float z)
        {
            if (Shader.GetGlobalFloat(PenS16OnId) < 0.5f) return float.NaN;
            if (!penS16Tried) { penS16Tried = true; penS16 = Resources.Load<Texture2D>("OpenZ/Maps/L10_shore_s16"); if (penS16 && !penS16.isReadable) penS16 = null; }
            if (!penS16) return float.NaN;
            float u = (x + 24f) / 228f, v = (z + 244f) / 268f;
            if (u < 0f || v < 0f || u > 1f || v > 1f) return float.NaN;
            return (penS16.GetPixelBilinear(u, v).r - 0.5f) * 8f;
        }

        bool PenCalmMayTurn(Animal a)
        {
            if (penTurnAt == null || penTurnAt.Length != all.Count) penTurnAt = new float[all.Count];
            return clock >= penTurnAt[a.idx];
        }
        void PenCalmTurned(Animal a) { PenCalmMayTurn(a); penTurnAt[a.idx] = clock + Rf(a.rng, PenCalmIdleMin, PenCalmIdleMax); }

        /// <summary>Start: a colony penguin stands on a dry place near the colony middle, idle, any facing.</summary>
        void PenCalmScatter(Animal a, Hut h)
        {
            var c = h.pos;
            if (PenSpacing)
            {                                                                                                                                     
                // water round the middle): when the 8 tries all failed, every such penguin was left on the colony MIDDLE, the same point. Now up
                // to 24 tries on a widening square (2.5 -> 4.5 m); none free: the dry one farthest from the others; then PenCalmLand and PenCalmSpread.
                Vector3 best = c; float bestClear = -1f; bool found = false;
                for (int k = 0; k < 24 && !found; k++)
                {
                    float r = 2.5f + 2f * k / 23f;
                    var p = h.pos + new Vector3(Rf(a.rng, -r, r), 0f, Rf(a.rng, -r, r));
                    if (!WalkTile(h, p.x, p.z) || !PenCalmDry(p.x, p.z)) continue;
                    if (PenSepGoalFree(a, p)) { best = p; found = true; break; }
                    float cl = PenSepClear(a, p); if (cl > bestClear) { bestClear = cl; best = p; }
                }
                c = best;
            }
            else
                for (int k = 0; k < 8; k++)
                {
                    var p = c + new Vector3(Rf(a.rng, -2.5f, 2.5f), 0f, Rf(a.rng, -2.5f, 2.5f));
                    if (WalkTile(h, p.x, p.z) && PenCalmDry(p.x, p.z) && PenSepGoalFree(a, p)) { c = p; break; }                                                  
                }
            a.pos = c; PenCalmLand(a, h);
            if (PenSpacing) PenCalmSpread(a, h);
            a.pos.y = Ground(a.pos.x, a.pos.z); a.goal = a.pos; a.leg = 0;
            a.yaw = a.drawYaw = Rf(a.rng, 0f, 360f); a.pitch = 0f;
            PenCalmTurned(a); Set(a, St.Idle, Rf(a.rng, 0.5f, PenCalmIdleMax));
        }

        /// <summary>A penguin on water (or within 0.5 m of the drawn water line) goes to the nearest dry tile centre within 6 tiles.</summary>
        void PenCalmLand(Animal a, Hut h)
        {
            if (WalkTile(h, a.pos.x, a.pos.z) && PenCalmDry(a.pos.x, a.pos.z)) return;
            int tx0 = Mathf.FloorToInt(a.pos.x / 2f), ty0 = Mathf.FloorToInt(-a.pos.z / 2f);
            Vector3 best = a.pos; float bd = float.MaxValue;
            for (int dy = -6; dy <= 6; dy++)
                for (int dx = -6; dx <= 6; dx++)
                {
                    var p = new Vector3((tx0 + dx) * 2f + 1f, 0f, -((ty0 + dy) * 2f + 1f));
                    float d = Flat(p, a.pos);
                    if (PenSpacing && !PenSepGoalFree(a, p)) d += 1000f;   // FIX3: a tile centre another penguin stands on only when no free one is left
                    if (d >= bd) continue;
                    if (!WalkTile(h, p.x, p.z) || !PenCalmDry(p.x, p.z)) continue;
                    bd = d; best = p;
                }
            if (bd == float.MaxValue) return;
            a.pos = best; a.pos.y = Ground(best.x, best.z); a.goal = a.pos; PenCalmMoved++; PenSnapY(a);
        }

        /// <summary>Next for a calm penguin: mostly still.</summary>
        void PenCalmNext(Animal a, Hut h)
        {
            double r = a.rng.NextDouble();
            if (r < 0.1 && !h.colony && !h.outside && !HutGone(h)) { GoHome(a, St.Walk); return; }   // an igloo's penguin still goes home now and then
            if (r < 0.3) { StartLook(a); return; }
            if (r < 0.8 || !PenCalmMayTurn(a)) { PenCalmIdle(a, true); return; }
            PenCalmWander(a, h);
        }

        /// <summary>Stand 6-10 s; when a new facing is due, a third of the stands turn 20-70 deg (eased by PenTurn, at most 90 deg/s).</summary>
        void PenCalmIdle(Animal a, bool mayTurn)
        {
            if (mayTurn && PenCalmMayTurn(a) && a.rng.NextDouble() < 0.35) { a.yaw = a.drawYaw + (a.rng.NextDouble() < 0.5 ? -1f : 1f) * Rf(a.rng, 20f, 70f); PenCalmTurned(a); }
            Set(a, St.Idle, Rf(a.rng, PenCalmIdleMin, PenCalmIdleMax));
        }

        /// <summary>A short waddle (1.5-4 m from where it stands, inside its colony's roam, dry all the way).</summary>
        void PenCalmWander(Animal a, Hut h)
        {
            a.leg = 0;
            float roam = PenRoam(a);
            for (int k = 0; k < 12; k++)
            {
                float ang = Rf(a.rng, 0f, Mathf.PI * 2f), d = Rf(a.rng, 1.5f, 4f);
                var g = a.pos + new Vector3(Mathf.Cos(ang) * d, 0f, Mathf.Sin(ang) * d);
                if (Flat(g, h.pos) > roam * roam) continue;
                if (!PenSepGoalFree(a, g)) { PenSepRefused++; continue; }                                                                            
                if (WalkLine(a, h, a.pos, g)) { a.goal = g; PenCalmTurned(a); Set(a, St.Walk); return; }
            }
            PenCalmIdle(a, false);
        }

                                                                                                                                             
        //   each other and their bodies merge for about 2 s).
                                                                                                                                         
        //     PenSepGoal of it or is walking to a goal within PenSepGoal of it; a walking or stepping-away penguin whose next step would bring
        //     it within PenSepBody of another one AND closer than now stops (Move reports the way shut: Arrived -> PenCalmNext / PenCalmIdle,
        //     6-10 s still; the other one stops the same way, steps that lead apart are always allowed). Cheap: one pass over the penguins
        //     of the list per walking penguin per frame. Same switch PenguinCalm (level 7 never passes here: PenCalmHere asks Kind.Penguin).
        public const float PenSepBody = 0.85f, PenSepGoal = 1.1f;
                                                                                                                                                 
        public static int PenSepStops, PenSepRefused;

        bool PenSepOther(Animal a, Animal b) => b != a && b.hut == a.hut && b.kind == Kind.Penguin && b.st != St.Hidden && b.st != St.Gone && b.st != St.Under;

        /// <summary>No other penguin of a's group stands within PenSepGoal of g or walks to a goal within PenSepGoal of g.</summary>
        bool PenSepGoalFree(Animal a, Vector3 g)
        {
            const float r2 = PenSepGoal * PenSepGoal;
            for (int i = 0; i < all.Count; i++)
            {
                var b = all[i];
                if (b == null || !PenSepOther(a, b)) continue;
                if (Flat(b.pos, g) < r2) return false;
                if ((b.st == St.Walk || b.st == St.Run) && Flat(b.goal, g) < r2) return false;
            }
            return true;
        }

        /// <summary>The step a.pos -> p comes within PenSepBody of another penguin of a's group and closer than now.</summary>
        bool PenSepBlocked(Animal a, Vector3 p)
        {
            const float r2 = PenSepBody * PenSepBody;
            for (int i = 0; i < all.Count; i++)
            {
                var b = all[i];
                if (b == null || !PenSepOther(a, b)) continue;
                float next = Flat(b.pos, p);
                if (next < r2 && next < Flat(b.pos, a.pos)) return true;
            }
            return false;
        }

                                                                                                                                                  
                                                                                                                                        
                                                                                                                                            
                                                                                                                                           
                                                                                                                                              
                                                                                                                                            
        public static bool PenSpacing = true;
        public static float PenSepOverlap = 0.7f;
        public static int PenSepPushes, PenSpreadMoved;
        float[] penSepAt;

        /// <summary>Distance (m) from p to the nearest other penguin of a's group (100 = none).</summary>
        float PenSepClear(Animal a, Vector3 p)
        {
            float best = 100f * 100f;
            for (int i = 0; i < all.Count; i++) { var b = all[i]; if (b == null || !PenSepOther(a, b)) continue; best = Mathf.Min(best, Flat(b.pos, p)); }
            return Mathf.Sqrt(best);
        }

        /// <summary>Start only: a place within PenSepGoal of another penguin moves to the nearest free dry walkable place 1-3 m away.</summary>
        void PenCalmSpread(Animal a, Hut h)
        {
            if (PenSepGoalFree(a, a.pos)) return;
            for (float r = 1f; r <= 3.01f; r += 0.5f)
                for (int k = 0; k < 12; k++)
                {
                    float ang = (k + 0.5f * (r - 1f)) * Mathf.PI / 6f;
                    var p = a.pos + new Vector3(Mathf.Cos(ang) * r, 0f, Mathf.Sin(ang) * r);
                    if (!WalkTile(h, p.x, p.z) || !PenCalmDry(p.x, p.z) || !PenSepGoalFree(a, p)) continue;
                    a.pos = p; PenSpreadMoved++; return;
                }
        }

        /// <summary>Idle / Look: overlapping another penguin of its group: the later one in the list waddles 1.0-1.4 m away (true = it walks now).</summary>
        bool PenSepPushApart(Animal a, Hut h)
        {
            if (!PenSpacing) return false;
            if (penSepAt == null || penSepAt.Length != all.Count) penSepAt = new float[all.Count];
            if (clock < penSepAt[a.idx]) return false;
            penSepAt[a.idx] = clock + 0.5f;
            Animal near = null; float nd = PenSepOverlap * PenSepOverlap;
            for (int i = 0; i < all.Count; i++)
            {
                var b = all[i]; if (b == null || !PenSepOther(a, b) || b.idx > a.idx) continue;   // only the later one of a pair moves
                float d = Flat(b.pos, a.pos); if (d < nd) { nd = d; near = b; }
            }
            if (near == null) return false;
            var away = a.pos - near.pos; away.y = 0f;
            if (away.sqrMagnitude < 1e-4f) { float r0 = Rf(a.rng, 0f, Mathf.PI * 2f); away = new Vector3(Mathf.Cos(r0), 0f, Mathf.Sin(r0)); }
            away.Normalize();
            for (int k = 0; k < 7; k++)
            {
                var g = a.pos + Quaternion.Euler(0f, (k % 2 == 1 ? 1 : -1) * ((k + 1) / 2) * 35f, 0f) * away * Rf(a.rng, 1.0f, 1.4f);
                if (!PenCalmDry(g.x, g.z) || !PenSepGoalFree(a, g) || !WalkLine(a, h, a.pos, g)) continue;
                a.leg = 0; a.goal = g; PenCalmTurned(a); Set(a, St.Walk); PenSepPushes++;
                return true;
            }
            return false;
        }

        public static string PenguinCalmStatus() => $"[L10 penguins calm] moved off the water at the start {PenCalmMoved}, steps stopped by another penguin {PenSepStops}, goals refused {PenSepRefused}, start places spread {PenSpreadMoved}, push-apart waddles {PenSepPushes}";
    }
}
