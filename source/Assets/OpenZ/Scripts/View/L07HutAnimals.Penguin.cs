                                                                                                                                         
using System.Collections.Generic;
using OpenZ.Sim;
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                               
                                                                                                                                             
                                                                                                                                            
                                                                                                                                           
                                                                                                                                          
                                                                                                                                 
                                                                                                                              
                  
    public sealed partial class L07HutAnimals
    {
        public static bool PenguinMoves = true, PenguinLod = true;
                                                                                                                                                        
                                                                                                                                            
                                                                                                                       
        public static bool PenguinSimple = true;
        public static float LodFar = 40f;
                                                                                             
        public static int Slides, Dives, Surfaced, Dizzies, LodSwaps;
        const int PenSlideA = 211, PenSlideB = 235, PenDiveA = 241, PenDiveB = 270, PenDizzyA = 281, PenDizzyB = 340;
        const float SlideSpeed = 2.4f, SpinFor = 0.7f;
        const string SndSlide = "critter_l10_penguin_slide", SndSplash = "critter_l10_penguin_splash", SndFlap = "critter_l10_penguin_flap", SndDizzy = "critter_l10_penguin_dizzy";

        readonly List<Vector3> shore = new List<Vector3>(); readonly List<Vector3> shoreWater = new List<Vector3>();
        Vector3[] penWater; float[] penRise; bool[] penToWater, penLodOn;
        Mesh penLod0, penLod1;

        /// <summary>Start (level 10): shore places (a free ground tile beside open water), arrays, the far copy and off-screen skinning.</summary>
        void PenguinSetup()
        {
            if (PenguinEase) PenShoreLoad();   // 1.6 kit l10_owner28: the drawn shore line
            int n = all.Count; penWater = new Vector3[n]; penRise = new float[n]; penToWater = new bool[n]; penLodOn = new bool[n];
            var map = game.World.Map;
            var dirs = new[] { new Vector2Int(0, 1), new Vector2Int(0, -1), new Vector2Int(1, 0), new Vector2Int(-1, 0) };
            for (int ty = 1; ty < map.height - 1; ty++)
                for (int tx = 1; tx < map.width - 1; tx++)
                {
                    if (map.ClassAt(tx, ty) != ZClass.Ground || !game.World.Path.TilePassable(tx, ty, true)) continue;
                    foreach (var d in dirs)
                    {
                        float wx = (tx + d.x) * 2f + 1f, wz = -((ty + d.y) * 2f + 1f);
                        if (!OzL10Life.OpenWater(game, wx, wz)) continue;
                        var face = new Vector3(d.x, 0f, -d.y);
                        var p = new Vector3(tx * 2f + 1f, 0f, -(ty * 2f + 1f)) + face * 0.75f; p.y = game.GroundY(p.x, p.z);
                        if (PenguinEase) { if (PenShorePlace(ref p, face, out var wpt)) { shore.Add(p); shoreWater.Add(wpt); } else PenShoreDropped++; break; }   // 1.6 kit l10_owner28: only water seen as water
                        shore.Add(p); shoreWater.Add(new Vector3(wx, 0f, wz)); break;
                    }
                }
            foreach (var a in all)
            {
                if (a.kind != Kind.Penguin) continue;
                foreach (var rd in a.rig.rends)
                    if (rd is SkinnedMeshRenderer sk)
                    {
                        sk.updateWhenOffscreen = false;
                        var b = sk.localBounds; b.Expand(1.6f); sk.localBounds = b;
                        if (!penLod0) penLod0 = sk.sharedMesh;
                    }
            }
            penLod1 = null;
            if (PenguinLod && !PenguinSimple && penLod0)   // kit l10_owner28b: the simple penguin keeps one model
            {
                var pf = Resources.Load<GameObject>(Res + "Penguin_LOD1");
                var far = pf ? pf.GetComponentInChildren<SkinnedMeshRenderer>(true) : null;
                SkinnedMeshRenderer near = null; foreach (var a in all) if (a.kind == Kind.Penguin) { foreach (var rd in a.rig.rends) if (rd is SkinnedMeshRenderer s) { near = s; break; } break; }
                bool same = far && near && far.sharedMesh && far.bones.Length == near.bones.Length && far.sharedMesh.bindposes.Length == penLod0.bindposes.Length;
                if (same) for (int i = 0; i < far.bones.Length; i++) if (!far.bones[i] || !near.bones[i] || far.bones[i].name != near.bones[i].name) { same = false; break; }
                if (same) penLod1 = far.sharedMesh;
                else Debug.LogWarning("[OpenZ] L10 penguins: far copy Resources/" + Res + "Penguin_LOD1 " + (pf ? "has another bone order" : "missing") + ": the full model is drawn at every distance");
            }
            Debug.Log($"[OpenZ] L10 penguins (kit l10_u7u8): {shore.Count} shore places by open water, moves {(PenguinMoves ? "on" : "off")}, far copy {(penLod1 ? penLod1.GetIndexCount(0) / 3 + " triangles from " + LodFar + " m" : "off")}");
        }

        /// <summary>The door place of a hut (the igloo turns its door there; OzL10Life).</summary>
        public bool DoorOfHut(int simId, out Vector3 door)
        {
            foreach (var h in huts) if (h.id == simId) { door = h.door; return true; }
            door = Vector3.zero; return false;
        }

        float PenRoam(Animal a) => a.kind == Kind.Penguin && huts[a.hut].colony && OzL10Weather.W > 0.75f ? 2.5f : a.s.roam;

        /// <summary>Pose: the far copy past LodFar m from the camera (same bones, so the pose carries over).</summary>
        void PenguinLodPick(Animal a)
        {
            if (!penLod1 || !cam || penLodOn == null) return;
            float lf = PenguinEase ? (penLodOn[a.idx] ? LodFar - 3f : LodFar + 3f) : LodFar;   // 1.6 kit l10_owner28: 3 m hysteresis
            bool far = (cam.transform.position - a.pos).sqrMagnitude > lf * lf;
            if (penLodOn[a.idx] == far) return;
            penLodOn[a.idx] = far; LodSwaps++;
            foreach (var rd in a.rig.rends) if (rd is SkinnedMeshRenderer sk) sk.sharedMesh = far ? penLod1 : penLod0;
        }

        /// <summary>Pose: how far under the surface it is (coming up after a dive).</summary>
        float PenguinSink(Animal a) => penRise != null && penRise[a.idx] > 0f ? penRise[a.idx] / 0.6f * 0.7f : 0f;

        /// <summary>StartRun: a penguin slides (to the water and dives, or away). False = the normal run.</summary>
        bool PenguinFlee(Animal a, Hut h)
        {
            if (penWater == null) return false;
            var away = a.pos - a.threat; away.y = 0f; away = away.sqrMagnitude > 0.01f ? away.normalized : Vector3.forward;
            int best = -1; float bd = 9f * 9f;
            for (int i = 0; i < shore.Count; i++)
            {
                var d = shore[i] - a.pos; d.y = 0f; float m2 = d.sqrMagnitude;
                if (m2 >= bd || m2 < 0.25f || Vector3.Dot(d.normalized, away) < 0.1f) continue;
                if (!WalkLine(a, h, a.pos, shore[i])) continue;
                bd = m2; best = i;
            }
            a.leg = 0;
            if (best >= 0) { a.goal = shore[best]; penWater[a.idx] = shoreWater[best]; penToWater[a.idx] = true; }
            else
            {
                penToWater[a.idx] = false; bool found = false;
                for (int k = 0; k < 7 && !found; k++)
                {
                    var g = a.pos + Quaternion.Euler(0f, (k % 2 == 1 ? 1 : -1) * ((k + 1) / 2) * 25f, 0f) * away * 8f;
                    if (WalkLine(a, h, a.pos, g)) { a.goal = g; found = true; }
                }
                if (!found) return false;
            }
            if (PenguinEase && !PenSlideOk(a, a.goal))   // 1.6 kit l10_owner28: no belly slide on flat snow
            {
                if (!penToWater[a.idx]) return false;
                Set(a, St.Run); PenRunToWater++; return true;
            }
            Set(a, St.Slide); Slides++;
            if (Visible(a.pos)) { Snd(a, SndFlap, 1f); Snd(a, SndSlide, 1f); }
            return true;
        }

        /// <summary>A blast that did not kill: penguins near it spin off and sit dizzy.</summary>
        void PenguinBlast(Vector3 at, float reach)
        {
            if (!PenguinMoves || PenguinSimple || penWater == null) return;   // kit l10_owner28b: no dizzy spin in the simple mode
            float outer = Mathf.Max(6f, reach * 2.6f);
            foreach (var a in all)
            {
                if (a.kind != Kind.Penguin || a.leg == 1 || a.leg == 3) continue;
                if (a.st != St.Walk && a.st != St.Look && a.st != St.Idle && a.st != St.Alert && a.st != St.Run && a.st != St.Slide) continue;
                float d2 = Flat(a.pos, at); if (d2 > outer * outer || d2 < reach * reach) continue;
                a.threat = at; a.leg = 0; Set(a, St.Dizzy, SpinFor + (PenDizzyB - PenDizzyA) / Fps); Dizzies++;
                if (Visible(a.pos)) Snd(a, SndDizzy, 1f);
            }
        }

        /// <summary>Step: the penguin's own states. True = handled (the caller returns).</summary>
        bool PenguinStep(Animal a, Hut h, float dt)
        {
            if (penRise != null && penRise[a.idx] > 0f) penRise[a.idx] = Mathf.Max(0f, penRise[a.idx] - dt);
            switch (a.st)
            {
                case St.Run when PenguinEase && penToWater[a.idx]:   // 1.6 kit l10_owner28: waddle-run to the shore place, then the dive
                    if (Move(a, h, a.s.run * a.s.runRate * a.s.scale, dt)) { Set(a, St.Dive, (PenDiveB - PenDiveA) / Fps); a.threat = a.pos; }
                    return true;
                case St.Slide:
                    {
                        if (a.animT > 1.2f && Mathf.Repeat(a.animT, 1.2f) < dt && Visible(a.pos)) Snd(a, SndSlide, 0.8f);
                        if (Move(a, h, SlideSpeed, dt))
                        {
                            if (penToWater[a.idx]) { Set(a, St.Dive, (PenDiveB - PenDiveA) / Fps); a.threat = a.pos; }
                            else Set(a, St.Idle, Rf(a.rng, 1.2f, 2.5f));
                        }
                        return true;
                    }
                case St.Dive:
                    {   // forward off the edge over the water, splash as the body meets it
                        a.t += dt; var w = penWater[a.idx]; var from = a.threat; float k = Mathf.Clamp01(a.t / a.dur);
                        var p = Vector3.Lerp(from, new Vector3(w.x, from.y, w.z), Mathf.Min(1f, k * 0.6f)); a.pos = p;
                        var dir = w - from; dir.y = 0f; if (dir.sqrMagnitude > 0.01f) a.yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
                        if (a.t - dt < a.dur * 0.55f && a.t >= a.dur * 0.55f)
                        {
                            var fx = OpenZFxPlayer.I; if (fx) fx.Splash(p + dir.normalized * 0.4f, 0.35f * OzL10LifeR3.SplashK);   // kit l10_u7u8 round 3: x 2
                            if (Visible(a.pos)) Snd(a, SndSplash, 1f);
                        }
                        if (a.t >= a.dur) { a.rig.Show(false); a.st = St.Under; a.t = Rf(a.rng, 4f, 9f); Dives++; }
                        return true;
                    }
                case St.Under:
                    {
                        a.t -= dt; if (a.t > 0f) return true;
                        Vector3 up = a.threat; Vector3 wp = penWater[a.idx];
                        float reach = a.s.roam + 4f; int pick = -1;
                        for (int k = 0; k < 24; k++)
                        {
                            int i = a.rng.Next(Mathf.Max(1, shore.Count)); if (i >= shore.Count) break;
                            if (Flat(shore[i], h.pos) > reach * reach || Flat(shore[i], a.threat) < 5f * 5f || !Walk(a, h, shore[i].x, shore[i].z)) continue;
                            pick = i; break;
                        }
                        if (pick >= 0) { up = shore[pick]; wp = shoreWater[pick]; }
                        a.pos = up; a.pos.y = Ground(up.x, up.z);
                        var face = a.pos - wp; face.y = 0f; if (face.sqrMagnitude > 0.01f) a.yaw = a.drawYaw = Mathf.Atan2(face.x, face.z) * Mathf.Rad2Deg;
                        a.rig.Show(true); penRise[a.idx] = 0.6f; Surfaced++; penToWater[a.idx] = false; if (PenguinEase) PenSnapY(a);   // 1.6 kit l10_owner28
                        var fx = OpenZFxPlayer.I; if (fx) fx.Splash(Vector3.Lerp(a.pos, wp, 0.4f), 0.2f * OzL10LifeR3.SplashK);   // kit l10_u7u8 round 3: x 2
                        if (Visible(a.pos)) Snd(a, SndSplash, 0.6f);
                        Set(a, St.Idle, Rf(a.rng, 1.5f, 3f));
                        return true;
                    }
                case St.Dizzy:
                    {
                        a.t += dt;
                        if (a.t < SpinFor)
                        {   // sent spinning over the snow, away from the blast
                            float k = 1f - a.t / SpinFor;
                            var away = a.pos - a.threat; away.y = 0f; away = away.sqrMagnitude > 0.01f ? away.normalized : Vector3.forward;
                            var p = a.pos + away * 3.4f * k * dt;
                            if (Walk(a, h, p.x, p.z)) { p.y = Ground(p.x, p.z); a.pos = p; }
                            a.drawYaw += (PenguinEase ? 330f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(a.t / SpinFor)) : 900f * k) * dt; a.yaw = a.drawYaw;   // 1.6 kit l10_owner28: an eased half turn
                        }
                        if (a.t >= a.dur) Wander(a, h);
                        return true;
                    }
            }
            return false;
        }

        // ------------------------------------------------------------------ checks
        /// <summary>Check: the first visible penguin (or the first out) does one thing: 0 slide away, 1 slide to the water and dive, 2 dizzy.</summary>
        public bool ProofPenguin(int what, out Vector3 at)
        {
            at = Vector3.zero; Animal pick = null; float bd = float.MaxValue;
            foreach (var a in all)
            {
                if (a.kind != Kind.Penguin || a.st == St.Die || a.st == St.Gone || a.st == St.Under) continue;
                if (a.st == St.Hidden && !huts[a.hut].colony) continue;
                float d = 0f;
                if (what == 1) { d = float.MaxValue; foreach (var s in shore) d = Mathf.Min(d, Flat(s, a.pos)); }
                if (d < bd) { bd = d; pick = a; }
            }
            if (pick == null) return false;
            var h = huts[pick.hut]; if (pick.st == St.Hidden) ComeOut(pick, h);
            at = pick.pos; pick.leg = 0;
            switch (what)
            {
                case 0: pick.threat = pick.pos + Vector3.forward * 4f; penToWater[pick.idx] = false; if (!PenguinFlee(pick, h)) StartRun(pick, h); break;
                case 1:
                    {
                        int best = -1; float b2 = float.MaxValue;
                        for (int i = 0; i < shore.Count; i++) { float d = Flat(shore[i], pick.pos); if (d < b2) { b2 = d; best = i; } }
                        if (best < 0) return false;
                        pick.goal = shore[best]; penWater[pick.idx] = shoreWater[best]; penToWater[pick.idx] = true; Set(pick, St.Slide); Slides++;
                        at = shore[best]; break;
                    }
                default: pick.threat = pick.pos + Vector3.back * 3f; Set(pick, St.Dizzy, SpinFor + (PenDizzyB - PenDizzyA) / Fps); Dizzies++; Snd(pick, SndDizzy, 1f); break;
            }
            return true;
        }

        public static string PenguinStatus() => $"[L10 penguins] slides {Slides}, dives {Dives}, surfaced {Surfaced}, dizzy {Dizzies}, far-copy swaps {LodSwaps}, killed {Killed}, out {Out}";
    }
}
