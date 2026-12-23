using System.Collections;
using System.Collections.Generic;
using OpenZ.Sim;
using UnityEngine;
using UnityEngine.Rendering;

namespace OpenZ
{
                 
                                                      
                            
                                                                                                                                  
                                                                                                                            
                                                                                                                                  
                                                                                                                                        
                                                                                                                          
                                                                                                                         
                                                                                                                                           
                                                                                                                                
                                                                                                                                 
                                                                                                     
                                                                                                                           
                                                                                                                                  
                                                                                                                        
                                                                                    
               
                                                                                                                     
                  
    public partial class BuildingBreaker
    {
        public static bool RuinV1 = true, RuinAllBuildings = true;
        public static float RuinCharred = 0.45f, BigPartLifeMin = 14f, BigPartLifeMax = 20f;

        bool v1, prepared, sunk; float fireSpan = 14f, smokeUntil, smokeSpread = 3f; Vector3 smokeCenter;
        GameObject holder, ruinGo; MeshRenderer mainR;
        readonly List<Rigidbody> bigParts = new List<Rigidbody>();
        readonly List<Piece> rubble = new List<Piece>();
        Vector3 sinkFromPos; Quaternion sinkFromRot;
        static readonly Dictionary<string, GameObject> fracturePrefabs = new Dictionary<string, GameObject>();
        static readonly Dictionary<Material, Material> chunkMats = new Dictionary<Material, Material>();
        static Transform poolRoot;
        static MaterialPropertyBlock mpbV1;
        static readonly int BaseMapId = Shader.PropertyToID("_BaseMap"), BaseColorIdV1 = Shader.PropertyToID("_BaseColor"),
                            AccentLoIdV1 = Shader.PropertyToID("_AccentLo"), AccentHiIdV1 = Shader.PropertyToID("_AccentHi");

        public bool IsPrepared => prepared;
        /// <summary>The debris chunk materials made so far (OpenZEnding's warm render draws each once at level load).</summary>
        public static IEnumerable<Material> WarmMaterials() { foreach (var m in chunkMats.Values) if (m) yield return m; }

        static GameObject FracturePrefab(string key)
        {
            if (fracturePrefabs.TryGetValue(key, out var pf)) return pf;
            pf = Resources.Load<GameObject>("OpenZ/Fractures/F_" + key);
            fracturePrefabs[key] = pf;
            return pf;
        }

        static Transform PoolRoot()
        {
            if (poolRoot) return poolRoot;
            poolRoot = new GameObject("OpenZ_BuildingDebrisPool").transform;
            return poolRoot;
        }

                                                                                                                                   
        public void Prepare()
        {
            if (prepared || collapsed || obj == null) return;
            var pf = FracturePrefab(Key(obj.Type)); if (!pf) return;
            var t = transform;
            // the intact renderers as they are drawn now (the palette samples their textures once per building type)
            var live = new List<Renderer>(); foreach (var r in GetComponentsInChildren<Renderer>()) if (r.enabled && !BuildingRuins.IsGunPart(r.transform, t)) live.Add(r);
            var palette = Palette(live, obj.Type);                                                 // the ReadPixels GPU read-back happens here, at load
            holder = new GameObject(name + "_debris"); holder.transform.SetParent(PoolRoot(), false);
            // fracture cells: instantiated under an inactive parent, so nothing wakes up or simulates before the death
            var sleeper = new GameObject("sleeper"); sleeper.SetActive(false); sleeper.transform.SetParent(holder.transform, false);
            fracture = Instantiate(pf, sleeper.transform);
            fracture.name = name + "_fracture";
            fracture.SetActive(false);
            fracture.transform.SetParent(holder.transform, false);
            Destroy(sleeper);
            fracture.transform.SetPositionAndRotation(t.position, t.rotation);
            fracture.transform.localScale = t.lossyScale;
            var tp = fracture.GetComponent<TeamPaint>(); if (tp) { tp.enabled = false; Destroy(tp); }
            int layer = GetDebrisLayer(), i = 0; bool fort = obj.IsFort;
            pieces.Clear(); rubble.Clear();
            bool useLib = LibReady(); int heapsUsed = 0; if (useLib) ResetLibStats();                                             // task_fort_debris_v2: every cell becomes a library chunk
            foreach (Transform c in fracture.transform)
            {
                var go = c.gameObject; go.layer = layer;
                var mr = go.GetComponent<MeshRenderer>(); if (!mr) continue;
                mr.motionVectorGenerationMode = MotionVectorGenerationMode.Object;
                mr.shadowCastingMode = ShadowCastingMode.On;
                var lib = useLib ? LibCell(go, i, fort, ref heapsUsed) : null;
                if (lib == null) ChunkLook(go, i, palette, fort);
                var mf = go.GetComponent<MeshFilter>(); var mb = mf && mf.sharedMesh ? mf.sharedMesh.bounds : new Bounds(Vector3.zero, Vector3.one);
                var mc = go.AddComponent<BoxCollider>(); mc.center = mb.center; mc.size = lib != null ? mb.size * 0.85f : mb.size; mc.sharedMaterial = Bouncy();
                if (lib != null && lib.cls == "HEAP") mc.enabled = false;                                 // heaps: visual rubble only
                var rb = go.AddComponent<Rigidbody>();
                var ls = go.transform.lossyScale; var sz = Vector3.Scale(mb.size, new Vector3(Mathf.Abs(ls.x), Mathf.Abs(ls.y), Mathf.Abs(ls.z)));   // inactive: no renderer bounds yet
                rb.mass = Mathf.Clamp(sz.x * sz.y * sz.z * 5f, 0.8f, 160f);
                rb.linearDamping = 0.28f; rb.angularDamping = 0.95f;
                rb.interpolation = RigidbodyInterpolation.Interpolate;
                rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;               // was ContinuousDynamic on every cell
                rb.maxAngularVelocity = 14f;
                var p = go.AddComponent<Piece>(); p.owner = this; p.rb = rb; p.life = Lifetime(obj.Id, i); p.lib = lib;
                bool isRubble = i % (fort ? 4 : 6) == 0;                                                  // settled in the footprint from the start
                if (isRubble) { rb.isKinematic = true; p.enabled = false; rubble.Add(p); }
                else pieces.Add(p);
                i++;
            }
            BuildRuinObjects();
            if (useLib) LogChunkStats();
            prepared = true;
        }

        /// <summary>The ruin model and the big parts (inactive until the collapse), placed exactly on the main model renderer.</summary>
        void BuildRuinObjects()
        {
            mainR = BuildingRuins.MainRenderer(transform);
            var mf = mainR ? mainR.GetComponent<MeshFilter>() : null;
            var set = mf ? BuildingRuins.Get(Key(obj.Type), mf.sharedMesh) : null;
            if (set == null || !set.ruin) return;
            var mt = mainR.transform; var mats = mainR.sharedMaterials;
            ruinGo = new GameObject(name + "_ruin");
            ruinGo.transform.SetParent(holder.transform, false);
            ruinGo.transform.SetPositionAndRotation(mt.position, mt.rotation); ruinGo.transform.localScale = mt.lossyScale;
            ruinGo.layer = mainR.gameObject.layer;
            ruinGo.AddComponent<MeshFilter>().sharedMesh = set.ruin;
            var rr = ruinGo.AddComponent<MeshRenderer>(); rr.sharedMaterials = mats;
            rr.shadowCastingMode = mainR.shadowCastingMode; rr.receiveShadows = mainR.receiveShadows;
            ruinGo.SetActive(false);
            AttachShell(set, mt, mats.Length > 0 ? mats[0] : null);                              // the ruin's inside: wall thickness and a floor (BuildingBreaker.Shell.cs)
            if (ConcreteParts && (obj.IsFort || ConcreteAllBuildings) && LibReady()) {
                if (obj.IsFort) PrepareUpperFort(set, mt, mats);
                BuildLibraryChunks(set, mt);
                return;
            }   // task_fort_debris_v2
            int layer = GetDebrisLayer(); var s = mt.lossyScale;
            foreach (var pm in set.parts)
            {
                if (!pm) continue;
                var c = pm.bounds.center;
                var root = new GameObject(pm.name); root.layer = layer;
                root.transform.SetParent(holder.transform, false);
                root.transform.SetPositionAndRotation(mt.TransformPoint(c), mt.rotation);
                var vis = new GameObject("mesh"); vis.layer = layer;
                vis.transform.SetParent(root.transform, false);
                vis.transform.localPosition = -Vector3.Scale(c, s); vis.transform.localScale = s;
                vis.AddComponent<MeshFilter>().sharedMesh = pm;
                var r = vis.AddComponent<MeshRenderer>(); r.sharedMaterials = mats;
                r.shadowCastingMode = ShadowCastingMode.On; r.motionVectorGenerationMode = MotionVectorGenerationMode.Object;
                var size = Vector3.Scale(pm.bounds.size, new Vector3(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z)));
                bool concrete = ConcreteParts && (obj.IsFort || ConcreteAllBuildings);
                if (concrete) size = MakeConcretePart(root, vis, size, obj.Id * 131 + bigParts.Count * 17 + 5, mats.Length > 0 ? mats[0] : null);   // bundle_ending_bugs (6): a thick concrete block, not the torn shell
                var bc = root.AddComponent<BoxCollider>(); bc.size = Vector3.Max(size * (concrete ? 0.92f : 0.82f), Vector3.one * 0.3f); bc.sharedMaterial = Concrete();   // bundle_ending_bugs (6)
                var rb = root.AddComponent<Rigidbody>();
                // bundle_ending_bugs (6): heavy concrete (x3 mass, little air drag), quick settle (angular damping 0.7 -> 2.2, spin cap 6 -> 3)
                rb.mass = Mathf.Clamp(size.x * size.y * size.z * 9f, 150f, 3000f);
                rb.linearDamping = 0.05f; rb.angularDamping = 2.2f; rb.maxAngularVelocity = 3f;
                rb.interpolation = RigidbodyInterpolation.Interpolate;
                rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                var bp = root.AddComponent<BigPart>(); bp.owner = this; bp.rb = rb; bp.concrete = concrete;
                root.SetActive(false);
                bigParts.Add(rb);
            }
        }

                                                                                                                                 
                                                                                                                               
        void ChunkLook(GameObject go, int i, List<Color> pal, bool fort)
        {
            var mr = go.GetComponent<MeshRenderer>(); var t = go.transform;
            float f1 = (i * 0.7548776f) % 1f, f2 = (i * 0.5698403f + 0.31f) % 1f;
            float s = 0.6f + 0.45f * f1;                                                                                                                                              
            if (i % 5 == 1) s *= 0.7f;                                                                  // some small bits between them
            if (fort && i % 7 == 3) s *= 1.35f;                                                         // a few big boulders (was 1.55)
            t.localScale = Vector3.Scale(t.localScale, new Vector3(s, s * (0.82f + 0.3f * f2), s * (0.9f + 0.2f * f1)));
            t.localRotation *= Quaternion.Euler(f2 * 360f, f1 * 360f, (f1 + f2) * 180f);
            // colour: the light wall half most of the time, trim / dark quarter every 4th, a few scorched
            int n = pal.Count, q = Mathf.Max(1, n / 4);
            var c = i % 4 == 1 ? pal[(i * 37 + 11) % q] : pal[Mathf.Min(n - 1, n / 2 + (i * 37 + 11) % Mathf.Max(1, n - n / 2))];
            c *= 0.86f;
            float scorch = i % 6 == 5 ? 0.42f : 0.06f + 0.1f * f2;
            c = Color.Lerp(c, new Color(0.2f, 0.17f, 0.15f), scorch); c.a = 1f;
            var src = mr.sharedMaterial;
            if (src)
            {
                if (!chunkMats.TryGetValue(src, out var dm))
                {
                    dm = new Material(src) { name = src.name + "_chunk" };
                    if (dm.HasProperty("_TeamMode")) dm.SetFloat("_TeamMode", 0f);                     // flat palette colours: no hue band
                    if (dm.HasProperty("_Accent")) dm.SetFloat("_Accent", 0f);
                    if (dm.HasProperty("_FlatShade")) dm.SetFloat("_FlatShade", 1f);                   // low-poly facets
                    if (dm.HasProperty("_Smoothness")) dm.SetFloat("_Smoothness", 0.28f);
                    chunkMats[src] = dm;
                }
                mr.sharedMaterial = dm;
            }
            mpbV1 ??= new MaterialPropertyBlock();
            mpbV1.Clear();
            mpbV1.SetTexture(BaseMapId, Texture2D.whiteTexture);
            mpbV1.SetColor(BaseColorIdV1, c);
            mr.SetPropertyBlock(mpbV1);
        }

        /// <summary>endings_v1 collapse. false = not handled (no fracture set): the original path runs.</summary>
        bool CollapseV1(Vector3 blast, float power)
        {
            if (!RuinV1 || obj == null || (!RuinAllBuildings && !obj.IsFort)) return false;
            if (!prepared) Prepare();                                                               // not prewarmed (late building): prepare now
            if (!prepared || !fracture) return false;
            collapsed = true; v1 = true;
            var t = transform; bool fort = obj.IsFort;
            intact.Clear();
            foreach (var r in GetComponentsInChildren<Renderer>()) if (r.enabled && !BuildingRuins.IsGunPart(r.transform, t)) { intact.Add(r); r.enabled = false; }
            var accent = TeamColors.Of(obj.Owner); bool owned = obj.Owner != Team.Neutral;
            fracture.SetActive(true);
            var bounds = new Bounds(t.position, Vector3.zero);
            foreach (Transform c in fracture.transform) { var r = c.GetComponent<Renderer>(); if (r) bounds.Encapsulate(r.bounds); }
            float h = Mathf.Max(1f, bounds.size.y), size = Mathf.Max(bounds.size.x, bounds.size.z);
            var center = new Vector3(blast.x, t.position.y + h * 0.15f, blast.z);
            var foot = new Bounds(t.position, new Vector3(size * 0.8f, 100f, size * 0.8f));
            var game = ZGame.I;
            int i = 0;
            foreach (var p in pieces)
            {
                if (!p) continue;
                var go = p.gameObject;
                if (p.lib != null) { if (p.lib.band) ConcreteChunkLib.SetTrim(go.GetComponent<MeshRenderer>(), p.lib, owned ? accent : TeamColors.Neutral, new System.Random(obj.Id * 31 + i)); }   // task_fort_debris_v2: the band's Trim submesh only
                else if (owned && i % 8 == 3)
                {                                                        
                    var mr = go.GetComponent<MeshRenderer>(); mpbV1 ??= new MaterialPropertyBlock();
                    mr.GetPropertyBlock(mpbV1); mpbV1.SetColor(BaseColorIdV1, Color.Lerp(accent, Color.black, 0.18f)); mr.SetPropertyBlock(mpbV1);
                }
                var rb = p.rb; p.footprint = foot;
                float up01 = Mathf.Clamp01((go.transform.position.y - t.position.y) / h);
                var away = go.transform.position - center; away.y = 0;
                if (away.sqrMagnitude < 0.01f) away = Random.insideUnitSphere; away.y = 0; away.Normalize();
                float kick = power * (0.6f + 0.4f * size / 10f);
                if (fort)
                {   // task_endings_record_final EXTRA (a): the fort's cells land in and around the courtyard (they flew 60-80 m onto the L02 cliff tops)
                    kick = Mathf.Min(kick, 1.3f);
                    rb.linearVelocity = away * Random.Range(1.5f, 4f) * kick * (0.4f + 0.6f * up01) + Vector3.up * Random.Range(4f, 8f) * kick * (0.4f + 0.6f * up01);
                }
                else rb.linearVelocity = away * Random.Range(2f, 6.5f) * kick * (0.5f + up01) + Vector3.up * Random.Range(6f, 12.5f) * kick * (0.45f + up01);
                rb.angularVelocity = Random.insideUnitSphere * Random.Range(2f, 7f);
                i++;
            }
            // the rubble pile: chunks resting in the footprint, half sunk, from the first frame (hidden by the blast)
            var rnd = new System.Random(obj.Id * 7919 + 3);
            foreach (var p in rubble)
            {
                if (!p) continue;
                var tr = p.transform;
                float x = Mathf.Lerp(bounds.min.x, bounds.max.x, 0.14f + 0.72f * (float)rnd.NextDouble());
                float z = Mathf.Lerp(bounds.min.z, bounds.max.z, 0.14f + 0.72f * (float)rnd.NextDouble());
                float gy = game ? game.GroundY(x, z) : t.position.y;
                if (p.lib != null)
                {   // task_fort_debris_v2: a library chunk / heap rests in its own pose, random yaw, a little sunk
                    float yaw = (float)rnd.NextDouble() * 360f, ly = Mathf.Abs(tr.lossyScale.y);
                    float sink = p.lib.cls == "HEAP" ? 0.03f : 0.25f * (p.lib.size_xyz != null && p.lib.size_xyz.Length > 1 ? p.lib.size_xyz[1] : 0.3f) * ly;
                    tr.SetPositionAndRotation(new Vector3(x, gy - p.lib.rest_bottom_y * ly - sink, z), Quaternion.Euler(0f, yaw, 0f));
                    continue;
                }
                tr.localScale *= 1.0f + 0.4f * (float)rnd.NextDouble();                                                                 
                var mf = tr.GetComponent<MeshFilter>(); float half = mf && mf.sharedMesh ? mf.sharedMesh.bounds.extents.y * Mathf.Abs(tr.lossyScale.y) : 0.5f;
                tr.SetPositionAndRotation(new Vector3(x, gy + half * 0.35f, z), Quaternion.Euler((float)rnd.NextDouble() * 360f, (float)rnd.NextDouble() * 360f, (float)rnd.NextDouble() * 360f));
            }
            // the big parts: heavy, thrown up and out, tumbling slowly
            LaunchBigParts(center, power, fort);
            // fire, dust, sound (as before)
            var fx = FxManager.I; var au = CombatAudio.I;
            if (fx)
            {
                fx.DemolitionDust(t.position, bounds.size.x, bounds.size.z, Mathf.Clamp(size / 10f, 0.7f, 1.8f));
                StartCoroutine(Blasts(bounds, Mathf.Clamp(Mathf.RoundToInt(size), 5, 14)));
            }
            bool small = obj.Type == "radar";
            au?.Play("collapse", t.position, 1f, 0, obj.Id, fort ? new[] { "v3-collapse-large-a", "v3-collapse-large-b", "building-collapse-20260909" }
                                                          : small ? new[] { "v3-collapse-small-a", "v3-collapse-medium-a" } : new[] { "v3-collapse-medium-a", "v3-collapse-medium-b", "building-collapse-20260909" });
            if (AudioDirector.Has("dst_structure_groan")) AudioDirector.Fire("dst_structure_groan", t.position + Vector3.up * 2f, obj.Id);
            smokeCenter = bounds.center; smokeSpread = Mathf.Max(bounds.extents.x, bounds.extents.z) * 0.5f;
            StartCoroutine(SettleV1(t, h, bounds));
            fireSpan = fort ? 28f : 14f; fireUntil = Time.time + fireSpan; smokeUntil = Time.time + (fort ? 45f : 16f);
            RuinFireBegin(bounds);                                                                  // ground fires and smoke in the ruin for a while (BuildingBreaker.RuinFire.cs)
            if (fort) StartCoroutine(CookOff(bounds));
            if (fort) OzFortInferno.Spawn(bounds.center, Mathf.Max(bounds.extents.x, bounds.extents.z) * 0.4f);   // bundle_ending_bugs (11): the ruin centre roars
            return true;
        }

                                                                                                                                          
                                                                                                                                                 
        static bool LightSkip(Rigidbody rb, ref int smallSeen)
        {
            var bp = rb.GetComponent<BigPart>();
            if (!bp || bp.lib == null || (bp.lib.cls != "S" && bp.lib.cls != "XS")) return false;
            if ((smallSeen++ & 1) == 1) return true;
            rb.interpolation = RigidbodyInterpolation.None;
            foreach (var r in rb.GetComponentsInChildren<MeshRenderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return false;
        }

        void LaunchBigParts(Vector3 center, float power, bool fort)
        {
            if (bigParts.Count == 0) return;
            RocksBigParts(center, fort);                                                                           // items 331 + 332: the big ones meet the rocks (BuildingBreaker.Rocks.cs)
            float k = Mathf.Clamp(power, 0.8f, fort ? 1.1f : 1.8f);                                       // task_endings_record_final: a fort's big parts stay in and around the courtyard
            bool lightDebris = OzEndingDebris.Light && OpenZEnding.Running; int smallSeen = 0;               // v1.3 ENDING DEBRIS: LIGHT (Options, default FULL = this is false and nothing below changes)
            foreach (var rb in bigParts)
            {
                if (!rb) continue;
                if (lightDebris && LightSkip(rb, ref smallSeen)) continue;                                   // v1.3: every second small chunk stays in its holder, unthrown
                var go = rb.gameObject; go.SetActive(true);
                var bp = go.GetComponent<BigPart>(); if (bp) bp.Arm(Random.Range(BigPartLifeMin, BigPartLifeMax), fort);
                if (bp && bp.lib != null) { LaunchLibChunk(rb, bp, center, k); continue; }                  // task_fort_debris_v2
                if (!bp || !bp.concrete) PaintLike(go.GetComponentInChildren<MeshRenderer>(), RuinCharred * 0.6f);   // the building's own paint, scorched (concrete blocks keep their own tone)
                var away = go.transform.position - center; away.y = 0;
                if (away.sqrMagnitude < 0.01f) away = Random.insideUnitSphere; away.y = 0; away.Normalize();
                float up01 = Mathf.Clamp01((go.transform.position.y - transform.position.y) / 8f);
                // bundle_ending_bugs (6): heavy slabs heave and topple (lower, slower spin), they do not flutter
                rb.linearVelocity = away * Random.Range(1.4f, 3.6f) * k + Vector3.up * Random.Range(3.5f, 6.5f) * k * (0.6f + 0.6f * up01);
                rb.angularVelocity = Random.insideUnitSphere * Random.Range(0.3f, 1.1f);
            }
        }

        // The large concrete pieces represent ejected material. Keep the
        // matching sections of roof and tower on the actual cut for the
        // first part of the blast, then let them buckle into the courtyard.
        // These are pre-cut render meshes only, no extra physics or AI bodies.
        struct FortPanel
        {
            public MeshFilter filter;
            public Mesh withoutPedestal;
            public int removed;
            public MeshRenderer renderer;
            public Vector3 start, pivot, axis, radial;
            public Quaternion rotation;
            public float delay, kick, depth, spin;
        }
        FortPanel[] upperFort;
        void PrepareUpperFort(BuildingRuins.Set set, Transform model, Material[] materials)
        {
            upperFort = new FortPanel[set.parts.Count];
            var centre = mainR.bounds.center;
            for (int i=0;i<upperFort.Length;i++)
            {
                var part = set.parts[i];
                if (!part) continue;
                var go = new GameObject(part.name + "_buckling");
                go.SetActive(false);
                go.layer = mainR.gameObject.layer;
                var tr = go.transform;
                tr.SetParent(holder.transform,false);
                tr.SetPositionAndRotation(model.position,model.rotation);
                tr.localScale = model.lossyScale;
                var filter = go.AddComponent<MeshFilter>();
                filter.sharedMesh = part;
                // Parts stay in FortBase space. Cache the same cut used by the
                // live mount now, before we know whether the gun will come off.
                var cut = FortGunMount.CutPedestal(part, out int removed);
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterials = materials;
                r.shadowCastingMode = mainR.shadowCastingMode;
                var joint = model.TransformPoint(part.bounds.center);
                var radial = Vector3.ProjectOnPlane(joint-centre,Vector3.up).normalized;
                if (radial.sqrMagnitude<.5f) radial=Vector3.forward;
                float high = Mathf.InverseLerp(mainR.bounds.min.y,mainR.bounds.max.y,joint.y);
                upperFort[i] = new FortPanel {
                    filter=filter, withoutPedestal=cut, removed=removed,
                    renderer=r, start=tr.position, rotation=tr.rotation, pivot=joint,
                    radial=radial, axis=Vector3.Cross(Vector3.up,radial),
                    delay=.017f*((i*5)%7), kick=1.6f+high*2.7f,
                    depth=joint.y-mainR.bounds.min.y+part.bounds.extents.magnitude*model.lossyScale.magnitude,
                    spin=(i%2==0?1f:-1f)*(35f+4f*(i%5))
                };
            }
        }

        Material fallingWreckPaint;
        void CarryFortSocket()
        {
            foreach (var mount in FortGunMount.All)
            {
                if (!mount || mount.Fort != obj || !mount.isActiveAndEnabled) continue;
                int removed=0, best=0;
                Transform support=null;
                foreach (var p in upperFort)
                {
                    if (!p.filter || !p.withoutPedestal) return;
                    removed += p.removed;
                    if (p.removed>best) { best=p.removed; support=p.filter.transform; }
                }
                // BuildingRuins doubles the front and back faces. Never change
                // the shared panels or partially cut an incompatible model.
                if (removed != FortGunMount.ExpectedCut*2 || !support) return;
                fallingWreckPaint = mount.CarryWreck(mainR,support);
                if (!fallingWreckPaint) return;
                foreach (var p in upperFort)
                    if (p.removed>0) p.filter.sharedMesh=p.withoutPedestal;
#if UNITY_EDITOR
                Debug.Log($"[OpenZ] fort #{obj.Id} broken mount follows {support.name}, {removed} panel faces removed");
#endif
                return;
            }
        }

        void ReleaseWreckPaint()
        {
            if (fallingWreckPaint) Destroy(fallingWreckPaint);
            fallingWreckPaint=null;
        }

        IEnumerator BuckleFort()
        {
            CarryFortSocket();
            foreach (var panel in upperFort)
            {
                if (!panel.renderer) continue;
                PaintLike(panel.renderer,.14f);
                panel.renderer.gameObject.SetActive(true);
            }
            float start=Time.time;
            while (collapsed)
            {
                yield return null;
                bool any=false;
                foreach (var p in upperFort)
                {
                    if (!p.renderer || !p.renderer.gameObject.activeSelf) continue;
                    float t = Mathf.Max(0f,Time.time-start-p.delay);
                    float altitude = t*(p.kick-11.8f*t);
                    if (altitude < -p.depth) { p.renderer.gameObject.SetActive(false); continue; }
                    var q = Quaternion.AngleAxis(p.spin*t,p.axis);
                    var centre = p.pivot + p.radial*(1.9f*t) + Vector3.up*altitude;
                    p.renderer.transform.SetPositionAndRotation(centre+q*(p.start-p.pivot),q*p.rotation);
                    any=true;
                }
                if (!any) { ReleaseWreckPaint(); yield break; }
            }
        }


        // A struck fort always has a base. Other buildings still settle under dust.
        IEnumerator SettleV1(Transform t, float h, Bounds b)
        {
            bool fort = obj.IsFort;
            if (!fort) yield return new WaitForSeconds(0.9f);
            if (!collapsed) yield break;
            if (ruinGo)
            {
                ruinGo.SetActive(true);
                PaintLike(ruinGo.GetComponent<MeshRenderer>(), RuinCharred);
                if (fort && upperFort != null) StartCoroutine(BuckleFort());
            }
            else
            {   // no ruin mesh: the model sinks half into the ground, tilted a little, lightly charred (never the black squashed slab)
                sunk = true; sinkFromPos = t.position; sinkFromRot = t.rotation;
                t.position -= Vector3.up * h * 0.5f;
                t.rotation = Quaternion.AngleAxis(3.5f, Vector3.Cross(Vector3.up, Random.onUnitSphere).normalized) * t.rotation;
                var tp = GetComponent<TeamPaint>(); if (tp) tp.Charred = RuinCharred;
                foreach (var r in intact) if (r) r.enabled = true;
            }
            if (fort) yield return new WaitForSeconds(0.9f);
            if (!collapsed) yield break;
            FxManager.I?.DemolitionDust(t.position, b.size.x * 0.8f, b.size.z * 0.8f, 0.6f, 0.35f, 1.4f);
            yield return new WaitForSeconds(1.2f);
            CombatAudio.I?.Play("settle", t.position, 0.8f, 0, obj.Id, "building-settle-20260909");
        }

        /// <summary>The model's own look (team colour, panels) from its intact renderer, scorched by `charred`, no accent band
        /// (the band belongs to the missing top). Keeps TeamPaint's per-material blocks.</summary>
        void PaintLike(MeshRenderer r, float charred)
        {
            if (!r || !mainR) return;
            mpbV1 ??= new MaterialPropertyBlock();
            var mats = r.sharedMaterials; float k = 1f - 0.78f * charred;
            for (int i = 0; i < mats.Length; i++)
            {
                mainR.GetPropertyBlock(mpbV1, i);
                mpbV1.SetFloat(AccentLoIdV1, 1e6f); mpbV1.SetFloat(AccentHiIdV1, -1e6f);
                if (mats[i] && mats[i].HasProperty(BaseColorIdV1)) mpbV1.SetColor(BaseColorIdV1, mats[i].GetColor(BaseColorIdV1) * new Color(k, k, k, 1f));
                r.SetPropertyBlock(mpbV1, i);
            }
        }

        /// <summary>Fort: ammunition cooking off in the ruin for a few seconds after the blast (Z's side explosions, later ones).</summary>
        IEnumerator CookOff(Bounds b)
        {
            yield return new WaitForSeconds(2.2f);
            for (int i = 0; i < 6 && collapsed; i++)
            {
                var p = new Vector3(Random.Range(b.min.x, b.max.x), 0f, Random.Range(b.min.z, b.max.z));
                p.y = (ZGame.I ? ZGame.I.GroundY(p.x, p.z) : b.min.y) + Random.Range(0.8f, 2.4f);
                var fxp = OpenZFxPlayer.I;
                if (fxp && fxp.isActiveAndEnabled) fxp.Blast(p, 0f, i % 2 == 0 ? FxBlastKind.Barrel : FxBlastKind.Rocket, 7100 + i);
                else FxManager.I?.Explosion(p, 1.1f);
                if (AudioDirector.Has("exp_fort_side_booms")) AudioDirector.Fire("exp_fort_side_booms", p, -1, 0.8f);
                else CombatAudio.I?.Play("fortboom", p, 0.7f, 0.1f, -1, "explosion-v1-20260909", "explosion-v2-20260909");
                yield return new WaitForSeconds(Random.Range(0.45f, 1.1f));
            }
        }

                                                                                                                                  
        float nextSmoke;
        void LateUpdate()
        {
            if (!v1 || !collapsed || Time.time > smokeUntil || Time.time < nextSmoke) return;
            nextSmoke = Time.time + 0.3f;
            var fxp = OpenZFxPlayer.I; if (!fxp || !fxp.isActiveAndEnabled) return;
            float k = Mathf.Clamp01((smokeUntil - Time.time) / 12f);
            var c = smokeCenter; float spread = smokeSpread;
            var gy = ZGame.I ? ZGame.I.GroundY(c.x, c.z) : c.y;
            float a = Time.time * 1.7f + obj.Id;
            var p = new Vector3(c.x + Mathf.Cos(a) * spread * Random.value, gy + 2.2f, c.z + Mathf.Sin(a) * spread * Random.value);
            fxp.WreckSmoke(p, (obj.IsFort ? 2.6f : 1.6f) * (0.5f + 0.5f * k), Time.time < fireUntil);
        }

        void RestoreV1()
        {
            collapsed = false; v1 = false;
            StopAllCoroutines();
            if (sunk) { transform.SetPositionAndRotation(sinkFromPos, sinkFromRot); sunk = false; }
            foreach (var r in intact) if (r) r.enabled = true;
            var tp = GetComponent<TeamPaint>(); if (tp) tp.Charred = 0f;
            if (ruinGo) ruinGo.SetActive(false);
            if (upperFort != null)
            {
                foreach (var panel in upperFort) if (panel.renderer) panel.renderer.gameObject.SetActive(false);
                ReleaseWreckPaint();
                upperFort = null;
            }
            foreach (var pc in pieces) if (pc && pc.gameObject.activeInHierarchy) PopOut.Begin(pc.transform, PopOut.Style.Debris, null, false, false);
            foreach (var pc in rubble) if (pc && pc.gameObject.activeInHierarchy) PopOut.Begin(pc.transform, PopOut.Style.Debris, null, false, false);
            foreach (var rb in bigParts) if (rb && rb.gameObject.activeInHierarchy) PopOut.Begin(rb.transform, PopOut.Style.Debris, null, false, false);
            if (holder) Destroy(holder, PopOut.Duration + 0.05f);
            holder = null; fracture = null; ruinGo = null; pieces.Clear(); rubble.Clear(); bigParts.Clear();
            prepared = false; fireUntil = 0; smokeUntil = 0;
            if (!OzBuildingRestore.QuietDust(obj)) FxManager.I?.DemolitionDust(transform.position, 6f, 6f, 0.6f);   // 1.5 kit factory_restore_crane_r3: no haze puff, the restore draws it
            StartCoroutine(Reprepare());
        }

        IEnumerator Reprepare()
        {
            yield return new WaitForSeconds(2.5f);                                                    // after the pop: a fresh set for the next death
            if (!collapsed) Prepare();
        }

        void OnDestroy() { ReleaseWreckPaint(); if (holder) Destroy(holder); }

        /// <summary>A big model part: first hard landings crash (sound, dust, camera kick); after its life it freezes as part of the
        /// fort's ruin, or sinks into the ground (other buildings, which may be rebuilt).</summary>
        public class BigPart : MonoBehaviour
        {
            public BuildingBreaker owner; public Rigidbody rb; public bool concrete;
            public ConcreteChunkLib.Entry lib; public Vector3 partCenter;                              // task_fort_debris_v2: a library chunk
            float age, life = 16f, contactAt = -10f; int crashes; bool keep, done;
            public void Arm(float lifeSeconds, bool stays) { life = lifeSeconds; keep = stays; age = 0f; crashes = 0; done = false; }
            bool RockPop() { if (!OzRockBody.OnRockNow(gameObject) || !OzRockBody.PopIfOnRock(gameObject, () => gameObject.SetActive(false))) return false; done = true; return true; }                                                                              
            void Start() { OzWaterLanding.Watch(transform, "building part", rb); }                  // b27: the shared water landing rule (the part is switched on at the collapse)

            void OnCollisionEnter(Collision c)
            {
                float speed = c.relativeVelocity.magnitude;
                if (age < 0.2f || speed < 2.5f || crashes >= 2 || age - contactAt < 0.4f) return;
                contactAt = age; crashes++;
                var p = c.contactCount > 0 ? c.GetContact(0).point : transform.position;
                if (OzWaterLanding.UnderSurface(p)) return;                                         // b27: it touched the bed under a drawn water surface: no crash, dust or shake there (its splash is made at the surface)
                if (lib != null) { LibCrash(p, speed); return; }
                var fx = FxManager.I; if (fx) { fx.DemolitionDust(p, 3f, 3f, Mathf.Clamp(speed * 0.08f, 0.4f, 1.1f)); fx.Dust(p, 1.2f); }
                var fxp = OpenZFxPlayer.I; if (fxp && fxp.Shake != null) fxp.Shake.Impact(p, crashes == 1 ? 1.1f : 0.6f);
                float vol = Mathf.Clamp01(0.45f + speed * 0.05f);
                if (crashes == 1 && AudioDirector.Has("dst_collapse_large")) AudioDirector.Fire("dst_collapse_large", p, GetInstanceID(), vol);
                else if (AudioDirector.Has("dst_debris_concrete")) AudioDirector.Fire("dst_debris_concrete", p, GetInstanceID(), vol);   // bundle_ending_bugs (6): a concrete thud / crack (was metal)
                else if (AudioDirector.Has("dst_debris_metal")) AudioDirector.Fire("dst_debris_metal", p, GetInstanceID(), vol);
                else CombatAudio.I?.Play("debris", p, vol, 0, GetInstanceID(), "v3-collapse-large-a", "final-metal-land-a");
            }

                                                                                                                                           
                                                                                                                                                      
            void LibCrash(Vector3 p, float speed)
            {
                var fx = FxManager.I; int id = GetInstanceID();
                float vol = Mathf.Clamp01(0.45f + speed * 0.05f);
                if (lib.cls == "L" && crashes == 1 && owner && owner.HeavyBudget(true))
                {
                    if (fx) fx.DemolitionDust(p, 3f, 3f, Mathf.Clamp(speed * 0.08f, 0.4f, 1.1f));
                    if (AudioDirector.Has("dst_collapse_large")) AudioDirector.Fire("dst_collapse_large", p, id, vol);
                    else AudioDirector.Fire("dst_debris_concrete", p, id, vol);
                    LibCrashes[0]++;
                }
                else if (lib.Heavy && owner && owner.HeavyBudget(false))
                {
                    if (fx) fx.Dust(p, 1.0f);
                    AudioDirector.Fire("dst_debris_concrete", p, id, vol * (lib.cls == "L" ? 1f : 0.85f));
                    LibCrashes[1]++;
                }
                else if (!lib.Heavy)
                {
                    if (fx) fx.Dust(p, 0.5f);
                    if (owner && owner.TrySound()) { AudioDirector.Fire("dst_debris_concrete", p, id, Mathf.Clamp(0.18f + speed * 0.025f, 0.18f, 0.4f) * (lib.cls == "XS" ? 0.8f : 1f)); LibCrashes[2]++; }   // quieter for small chunks
                }
            }

            void Update()
            {
                if (done) return;
                age += Time.deltaTime;
                if (age > 5f && rb && !rb.isKinematic && rb.IsSleeping()) rb.isKinematic = true;          // settled: no more physics cost
                if (age < life || OzLavaMelt.Busy(transform)) return;                               // level 7, kit LV5: a late landing melts first
                if (keep) { if (rb) rb.isKinematic = true; done = true; return; }                     // the fort's ruin keeps its parts
                if (rb) rb.isKinematic = true;
                if (!done && RockPop()) return;                                                                      // items 331 + 332: on a rock it pops away, never sinks through it
                float t = age - life;
                transform.position += Vector3.down * 0.6f * Time.deltaTime;                             // sinks ~1.8 m over 3 s
                if (t > 3f) { gameObject.SetActive(false); done = true; }
            }
        }
    }
}
