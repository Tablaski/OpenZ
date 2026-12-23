using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

namespace OpenZ
{
    /// <summary>
    /// pyro_fire_v2: shooter-project map 12's flame sprite pool, 1:1 with shooter-source/app/desert-v3/runtime/legacy-flame-pool.js
    /// (the earlier project's flipbook shader and bounded sprite simulation). One dynamic mesh, one draw call, four vertices per sprite;
    /// OpenZ/PyroFlame expands each sprite into a view-space quad (rotation + scale), picks the 4x2 flipbook frame, erodes it with
    /// the noise, blurs the sticky licks and fades the whole sprite before it meets its floor.
    /// Per sprite, as the shooter project: position, velocity, age / life, rotation + spin, base scale (grows .55 + 2.9 t), spawn-time floor (the
    /// jet keeps a floor at the muzzle and one at the jet end and slides between them: OpenZ has slopes and bridge decks; the shooter project
    /// kept only the muzzle floor), seed, HDR boost, softness (0 = crisp jet, 1 = blurred sticky lick) and an optional anchor
    /// (sticky fire rides the bone / hull it was spawned on, and dies when that anchor is hidden).
    /// Jet sprites fly straight with a buoyancy of .6 m/s^2; sticky sprites take drag exp(-2.6 dt) and rise at 3.4 m/s^2.
    /// Sprites never sink under their floor (+.22 m): downward fire licks along the ground.
    /// OpenZ: a jet sprite can carry a splash distance: the shooter project's stream ran its full 15 m through everything; Zod's flame stops on
    /// its target (EFlame -> EPyroFire, eflame.cpp:80-84). So each jet sprite keeps the shooter project's life, growth and colour ramp for the
    /// full range, and when it has travelled to the target it splashes there: its speed drops to 12 %, it spreads out sideways and
    /// up, and burns out in place (the burst on the target).
    /// </summary>
    public sealed class OpenZPyroFlamePool
    {
        public const int Frames = 8;
                                                                                                                                      
                                                                                                                                        
                                                                                                                                                           
                                                                                                                                                    
                                                                                                                                                
                                                                                                                                 
                                                                                                     
        public const float SplashAgeRate = 1.0f, SplashSpreadMin = 1.2f, SplashSpreadMax = 3.0f, SplashKeep = 0.6f;
                                                                                                                                      
                                                                                                                                              
                                                                                                             
        public float splashAgeRate = SplashAgeRate, splashKeep = SplashKeep;
        public readonly int Capacity;
        public int Count { get; private set; }
        public int Dropped { get; private set; }

        [StructLayout(LayoutKind.Sequential)]
        struct Vert { public Vector3 pos; public Vector4 d0, d1, d2, d3; }   /* fx16_pyro_flame_smooth: d3 = velocity xyz + streak length (0 = drawn as before) */   // d0 corner.xy scale rot, d1 frame alpha floorY lifeT, d2 seed boost soft over

        readonly Vector3[] pos, vel, anchorLocal, anchorAt, origin;
        struct StreamShape { public Vector3 turn, slide; public float width; }
        readonly StreamShape[] stream;
        readonly float[] age, life, rot, rotV, baseScale, floor0, floor1, seed, boost, soft, splash, over;   // over: shots_over_walls, 1 = this sprite draws over a wall
                                                                                                                                                 
                                                                                                                                               
                                                                                                                                                
                                                                                                                                               
                                              
        readonly float[] arcH, arcHf, arcNow;
        readonly Transform[] anchor;
        readonly Vert[] verts;
        readonly Mesh mesh;
        static readonly Vector2[] Corners = { new Vector2(-0.5f, -0.5f), new Vector2(0.5f, -0.5f), new Vector2(0.5f, 0.5f), new Vector2(-0.5f, 0.5f) };
        const MeshUpdateFlags Quiet = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontNotifyMeshUsers | MeshUpdateFlags.DontResetBoneBounds;

        public OpenZPyroFlamePool(int capacity)
        {
            Capacity = capacity;
            stream = new StreamShape[capacity];
            pos = new Vector3[capacity]; vel = new Vector3[capacity]; anchorLocal = new Vector3[capacity]; anchorAt = new Vector3[capacity]; origin = new Vector3[capacity];
            splash = new float[capacity]; over = new float[capacity];
            arcH = new float[capacity]; arcHf = new float[capacity]; arcNow = new float[capacity];
            age = new float[capacity]; life = new float[capacity]; rot = new float[capacity]; rotV = new float[capacity]; baseScale = new float[capacity];
            floor0 = new float[capacity]; floor1 = new float[capacity]; seed = new float[capacity]; boost = new float[capacity]; soft = new float[capacity];
            anchor = new Transform[capacity];
            verts = new Vert[capacity * 4];
            mesh = new Mesh { name = "OZ_PyroFlamePool" };
            mesh.MarkDynamic();
            mesh.SetVertexBufferParams(capacity * 4,
                new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 4),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord1, VertexAttributeFormat.Float32, 4),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord2, VertexAttributeFormat.Float32, 4),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord3, VertexAttributeFormat.Float32, 4));   // fx16_pyro_flame_smooth
            var idx = new ushort[capacity * 6];
            for (int i = 0; i < capacity; i++)
            {
                int v = i * 4, k = i * 6;
                idx[k] = (ushort)v; idx[k + 1] = (ushort)(v + 1); idx[k + 2] = (ushort)(v + 2);
                idx[k + 3] = (ushort)v; idx[k + 4] = (ushort)(v + 2); idx[k + 5] = (ushort)(v + 3);
            }
            mesh.SetIndexBufferParams(capacity * 6, IndexFormat.UInt16);
            mesh.SetIndexBufferData(idx, 0, 0, idx.Length, Quiet);
            mesh.subMeshCount = 1;
            mesh.SetSubMesh(0, new SubMeshDescriptor(0, 0, MeshTopology.Triangles), Quiet);
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 1e4f);
        }

        public float Fill => Capacity > 0 ? Count / (float)Capacity : 1f;

        /// <summary>fx16_pyro_flame_smooth: the age of the sprite Spawn just made (a jet sprite born inside the last frame: OpenZPyroFire.EmitSmooth).</summary>
        public void AgeLast(float a) { if (Count > 0) age[Count - 1] = a; }

        internal void StreamLast(Vector3 turn, Vector3 slide, float pulse)
        {
            stream[Count - 1] = new StreamShape { turn=turn, slide=slide, width=1f+pulse };
        }

        /// <summary>spawnFlameJetSprite(px, py, pz, vx, vy, vz, life, baseScale, floorY, boost, spin, soft, anchor).
        /// `floorEnd` = the floor this sprite slides to by the end of its life (jet: ground under the jet end); `spin` &lt; 0 = the
        /// jet's own churn (+-1.6 rad/s).</summary>
        public bool Spawn(Vector3 p, Vector3 v, float lifeS, float scale, float floorStart, float floorEnd, float hdrBoost = 0f,
                          float spin = -1f, float softness = 0f, Transform anchorT = null, float rnd0 = -1f, float rnd1 = -1f, float rnd2 = -1f,
                          float splashDist = 0f, float arc = 0f, bool overWall = false)
        {
            if (Count >= Capacity) { Dropped++; return false; }
            int i = Count++;
            stream[i] = default;
            anchor[i] = anchorT;
            if (anchorT) { anchorAt[i] = p; anchorLocal[i] = anchorT.InverseTransformPoint(p); }
            pos[i] = p; vel[i] = v; age[i] = 0f; life[i] = Mathf.Max(0.02f, lifeS);
            rot[i] = (rnd0 >= 0f ? rnd0 : Random.value) * Mathf.PI * 2f;
            rotV[i] = ((rnd1 >= 0f ? rnd1 : Random.value) - 0.5f) * (spin < 0f ? 3.2f : spin);
            baseScale[i] = scale; floor0[i] = floorStart; floor1[i] = floorEnd;
            seed[i] = rnd2 >= 0f ? rnd2 : Random.value; boost[i] = hdrBoost; soft[i] = softness;
            origin[i] = p; splash[i] = splashDist; over[i] = overWall ? 1f : 0f;
            arcH[i] = splashDist > 0f ? Mathf.Max(0f, arc) : 0f; arcNow[i] = 0f;
            float vm = v.magnitude; arcHf[i] = vm > 1e-4f ? Mathf.Sqrt(v.x * v.x + v.z * v.z) / vm : 1f;
            return true;
        }

        static bool AnchorVisible(Transform t) => t && t.gameObject.activeInHierarchy;

        /// <summary>updateFlameJet(dt): ages, moves (anchored sprites ride their anchor), compacts and writes the vertex stream.</summary>
        public void Step(float dt)
        {
            float drag = Mathf.Exp(-dt * 2.6f);
            bool blend = OzFxSmooth.On; bool jetOn = OzPyroJetSmooth.StreakNow; float jetShutter = OzPyroJetSmooth.Shutter; OzPyroJetSmooth.BeginFrame(Count);   /* fx16_pyro_flame_smooth */                                             // MOTION BLUR option: the flipbook blends to the next frame instead of stepping
            int write = 0;
            Vector3 lo = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue), hi = -lo;
            for (int i = 0; i < Count; i++)
            {
                float a = age[i] + dt * (splash[i] < 0f ? splashAgeRate : 1f);      // a splashed sprite burns out fast (Zod's EPyroFire: .24-.36 s)
                var an = anchor[i];
                if (a >= life[i] || (!ReferenceEquals(an, null) && !AnchorVisible(an))) continue;
                Vector3 d = Vector3.zero;
                if (!ReferenceEquals(an, null))
                {
                    var now = an.TransformPoint(anchorLocal[i]);
                    d = now - anchorAt[i]; anchorAt[i] = now;
                }
                bool sticky = soft[i] > 0.001f; float flight = sticky ? drag : 1f;
                var v = vel[i];
                float sp = splash[i];
                if (sp > 0f && (pos[i] - origin[i]).sqrMagnitude >= sp * sp)
                {   // reached its target: the burst (speed x .12, a sideways / upward spread from the seed), once
                    var fwd = v.normalized; var side = Vector3.Cross(fwd, Vector3.up); if (side.sqrMagnitude < 1e-4f) side = Vector3.right; side.Normalize();
                    float a0 = seed[i] * 6.2832f, k = Mathf.Lerp(SplashSpreadMin, SplashSpreadMax, Mathf.Repeat(seed[i] * 7.31f, 1f));
                    v = v * splashKeep + (side * Mathf.Cos(a0) + Vector3.up * (0.35f + 0.65f * Mathf.Abs(Mathf.Sin(a0)))) * k;
                    sp = -1f;
                }
                v.x *= flight; v.z *= flight;
                v.y = v.y * flight + (sticky ? 3.4f : 0.6f) * dt;
                float t = a / life[i];
                float f0 = floor0[i] + d.y, f1 = floor1[i] + d.y;
                // the floor under the sprite: jet sprites slide from the muzzle's ground to the target's by the distance travelled
                float u = sp > 0f ? Mathf.Clamp01((pos[i] - origin[i]).magnitude / sp) : sp < 0f ? 1f : t;
                float fl = Mathf.Lerp(f0, f1, u);
                var p = pos[i];
                p.x += v.x * dt + d.x; p.z += v.z * dt + d.z;
                p.y = Mathf.Max(p.y + v.y * dt + d.y, fl + 0.22f);                // slide along the floor instead of sinking through it
                float ah = arcH[i], arcN = arcNow[i];
                if (ah > 0f)
                {   // bundle_fort_cannon_feel (5): the arc over the bank (its lift follows the way to the splash point, 0 at the target)
                    float hx = p.x - origin[i].x, hz = p.z - origin[i].z, spH = Mathf.Abs(splash[i] > 0f ? splash[i] : sp) * Mathf.Max(0.05f, arcHf[i]);
                    float uu = sp < 0f ? 1f : Mathf.Clamp01(Mathf.Sqrt(hx * hx + hz * hz) / Mathf.Max(0.05f, spH));
                    float b = 4f * ah * uu * (1f - uu);
                    p.y += b - arcN; arcN = b;
                    if (sp < 0f && b <= 0.001f) ah = 0f;
                }
                // compact
                anchor[write] = an; anchorLocal[write] = anchorLocal[i]; anchorAt[write] = anchorAt[i];
                pos[write] = p; vel[write] = v; age[write] = a; life[write] = life[i];
                rot[write] = rot[i] + rotV[i] * dt; rotV[write] = rotV[i]; baseScale[write] = baseScale[i];
                floor0[write] = f0; floor1[write] = f1; seed[write] = seed[i]; boost[write] = boost[i]; soft[write] = soft[i];
                origin[write] = origin[i]; splash[write] = sp; over[write] = over[i];
                arcH[write] = ah; arcHf[write] = arcHf[i]; arcNow[write] = arcN;
                // vertex data (legacy-flame-pool.js:238-253)
                float scale = baseScale[write] * (0.55f + t * 2.9f);                  // GROWS like the demo
                bool jetS = jetOn && !sticky && ReferenceEquals(an, null) && sp != 0f;              // fx16_pyro_flame_smooth: a jet sprite: a motion-blurred streak along its travel, its flipbook always blended
                Vector3 trail = v;
                float light = boost[write];
                if (write != i) stream[write] = stream[i];
                if (sp > 0f && stream[write].width > 0f)
                {
                    var sheet = stream[write];
                    // Conserve nominal emission over the new sprite area.
                    // Fade the variation at both ends.
                    float taper = Mathf.Clamp01(5f*(1f-Mathf.Max(t,u)));
                    float falloff = Mathf.Clamp01(5f*t)*taper;
                    float width = 1f+(sheet.width-1f)*falloff;
                    scale *= width;
                    light = (1f+light)/(width*width)-1f;
                    if (jetS && a > .01f)
                    {
                        // The curve through particles of increasing age has
                        // tangent V - dMuzzle/dTime - age*dV/dTime. Use only
                        // its lateral component so the motion stays forward.
                        Vector3 side = sheet.slide + sheet.turn * Mathf.Max(0f,a-.5f*jetShutter);
                        float speed2 = v.sqrMagnitude;
                        if (speed2 > .001f)
                        {
                            side -= v * (Vector3.Dot(side,v)/speed2);
                            float s2=side.sqrMagnitude;
                            if (s2>speed2*3.24f) side *= Mathf.Sqrt(speed2*3.24f/s2);
                            trail += side * (Mathf.Clamp01((a-.01f)*25f)*taper);
                            // Cap world-space streak speed at 1.15x during a
                            // fast swing to bound the extra texture samples.
                            if (s2>speed2*.3225f)
                            {
                                float l2=trail.sqrMagnitude;
                                if (l2>speed2*1.3225f) trail *= Mathf.Sqrt(speed2*1.3225f/l2);
                            }
                        }
                    }
                }
                float streak = jetS ? OzPyroJetSmooth.Streak(trail, scale, jetShutter, a) : 0f;
                float frame = blend || jetS ? Mathf.Min(Frames - 0.001f, t * Frames) : Mathf.Min(Frames - 1, Mathf.Floor(t * Frames));   // whole part = the frame, fraction = blend to the next (OpenZ/PyroFlame)
                float alpha = (t < 0.07f ? t / 0.07f : 1f) * (sticky ? 1f - t * t : 1f - SmoothStep(0.82f, 1f, t)) * 0.95f;
                var d0z = new Vector4(0f, 0f, scale, rot[write]);
                var d1 = new Vector4(frame, alpha, fl, t);
                var d2 = new Vector4(seed[write], light, soft[write], over[write]);
                var d3v = new Vector4(trail.x, trail.y, trail.z, streak);                              // fx16_pyro_flame_smooth
                int vb = write * 4;
                for (int c = 0; c < 4; c++)
                {
                    d0z.x = Corners[c].x; d0z.y = Corners[c].y;
                    verts[vb + c] = new Vert { pos = p, d0 = d0z, d1 = d1, d2 = d2, d3 = d3v };
                }
                float r = scale * 0.75f + streak;   /* fx16_pyro_flame_smooth: the streak trails the sprite */
                lo = Vector3.Min(lo, p - new Vector3(r, r, r)); hi = Vector3.Max(hi, p + new Vector3(r, r, r));
                write++;
            }
            for (int i = write; i < Count; i++) anchor[i] = null;
            Count = write;
            if (Count > 0)
            {
                mesh.SetVertexBufferData(verts, 0, 0, Count * 4, 0, Quiet);
                var sm = new SubMeshDescriptor(0, Count * 6, MeshTopology.Triangles) { firstVertex = 0, vertexCount = Count * 4 };
                mesh.SetSubMesh(0, sm, Quiet);
                var b = new Bounds(); b.SetMinMax(lo, hi); mesh.bounds = b;
            }
        }

        public static float SmoothStep(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3f - 2f * t); }

        /// <summary>Kills every sprite anchored under `root` (a unit that left the map / was hidden for good).</summary>
        public void RemoveAnchored(Transform root)
        {
            if (!root) return;
            for (int i = 0; i < Count; i++)
            {
                var an = anchor[i]; if (ReferenceEquals(an, null) || !an) continue;
                if (an == root || an.IsChildOf(root)) { life[i] = 0f; anchor[i] = null; }
            }
        }

        public void Clear() { for (int i = 0; i < Count; i++) anchor[i] = null; Count = 0; }

        public void Draw(Material mat)
        {
            if (Count == 0 || !mat) return;
            var rp = new RenderParams(mat) { layer = 0, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false, worldBounds = mesh.bounds };
            Graphics.RenderMesh(rp, mesh, 0, Matrix4x4.identity);
        }

        public void Dispose() { if (mesh) Object.Destroy(mesh); }
    }
}
