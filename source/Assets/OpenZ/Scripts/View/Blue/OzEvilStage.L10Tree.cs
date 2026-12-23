                                                                                                                                                 
                                                                                                                                                
                                                                                                                                             
                                                                                                                         
                                                                                                                
                                                                                                                                               
                                                                                                                                          
                                                                                                                                             
                                                                                                                                           
                                                                                                        
                                                                                                                                            
                                                                                                                                        
                                                                                              
                                                                                           
                                                                                                                                        
                                                                                                                                         
                                                                                                                                       
                                                                                                                                          
                                                                                
                                                                                                                                         
                                                                                                                                                    
                                                                                                                                             
                                                                                                                                              
                                                                                                                                             
                                                                                                                                         
                                                                         
                                                                                                                                 
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace OpenZ
{
    public sealed partial class OzEvilStage
    {
                                                                                                                                                     
                                                                                                   
                                                                                                                                              
                                                              
        public static Vector3 TreePos = new Vector3(1.55f, 0f, -2.3f), TreeSkMark = new Vector3(2.75f, 0f, -1.85f), StormFrom = new Vector3(0f, 0f, -3.95f);
        /// <summary>The bomb's height upright (m), the dolly's top, the bulbs' radius as a share of the bomb's widest span, the chase (steps a second).</summary>
        // round 3: BulbRadiusK 0.3 -> 0.44 (the span counts the fins: at 0.3 most of the helix sat inside the body, only the fin ring showed)
        public static float TreeHeight = 2.3f, DollyTop = 0.18f, BulbRadiusK = 0.44f, ChaseHz = 3f, JingleDb = -2f;
        /// <summary>Round 4: the bomb's paint (multiplies its texture), the bulbs (count, size, glow), the baubles (count, size).</summary>
        public static Color TreeTint = new Color(0.30f, 0.74f, 0.40f, 1f);
        public static int TreeBulbCount = 64, TreeBaubleCount = 18; public static float TreeBulbSize = 0.115f, TreeBulbGlow = 4.6f, TreeBaubleSize = 0.15f, TreeHelixTurns = 6f;
                                                                                                                                                
                                                                                                                                            
                                                                                                                                         
                                                                                                                                         
                                                                                                                                          
                                                                                                                  
                                                                                                                                             
                                                                                                                                                 
                                                                                                                                         
                                                                                                                                         
                                                                                                                                      
                                                                                                       
        public static float NukeSignSize = 0.40f, NukeSignHn = 0.47f, NukeSignAzimuth = 100f, NukeSignRadiusK = 0.345f, NukeSignGlow = 0.5f;
        public static float NukeHelixFrom = 0.22f, NukeHelixTo = 0.84f, NukeBaubleFrom = 0.26f, NukeTagDb = -13f, NukeTagSeconds = 1.0f;
                                                                                                                                               
                                                                                                                                               
                                                                                                                                            
                                                                                                                                                
                                                                                                                                               
                                                                                                                                               
                                                                                                                                        
                                                                                                                                                          
        public static bool NukeSignDecal = true;
                                                                                                                                      
                                                                                                                                              
                                                                                                                                            
                                                                                                                                             
                                                                                                                                            
                                                                                                                                           
                                                                             
        public static bool NukeYellowFins = true, NukeReframe = true;
        public static string NukeFinsRes = "OpenZ/L10Cut/legacy_nuke_l10tree";
        public static float NukeIntroJingleDb = -4f;
        public static Vector4 NukeOpenFree = new Vector4(0.06f, 0.06f, 0.08f, 0.04f), NukeTwoFree = new Vector4(0.07f, 0.07f, 0.10f, 0.06f);
        public static float NukeOpenFov = 30f, NukeOpenElev = -3f, NukeOpenYaw = 12f;
        public static Vector2 NukeBoxEz = new Vector2(0.34f, 1.09f), NukeBoxSk = new Vector2(0.33f, 1.08f);
        public static string NukeFinsUsed = "blue";
        public static float NukeDecalLift = 0.005f, NukeDecalRing = 0.90f, NukeDecalKeep = 0.08f;
        Transform decalHost; Vector3 decalC; float decalR, decalUnit;
        public bool L10TreeOn { get; private set; }

        sealed class Bauble { public Transform pivot; public float kickAt = -10f, amp; public Vector3 axis; }
        Transform treeRoot; float treeBase, treeH, treeR; bool l10HidBomb;
        readonly List<MeshRenderer> bulbs = new List<MeshRenderer>(); readonly List<int> bulbColour = new List<int>(); Material[] bulbOn, bulbOff; int chasePhase = -1;
        readonly List<Bauble> baubles = new List<Bauble>(); Bauble lateBauble; Light treeGlow;
        AudioSource jingle; float jingleOutAt = -1f; float l10DoorsAt = -10f;
        bool stormOn; Vector3 stormTo; int stormParity = -1; float stormSkidAt = -10f;
        float hangAt = -10f, hangContact = -10f; bool hangDone;
        bool pushOn; float pushEnd; Vector3 pushOffset; float pushSqueakAt;
        int pushClinks;

        static readonly Color32[] TreeColours = { new Color32(220, 40, 40, 255), new Color32(240, 190, 60, 255), new Color32(60, 120, 235, 255), new Color32(40, 190, 90, 255) };

        // ================================================================================================ scene start
        /// <summary>BeginScene: the tree scene starts (or, for every other scene, the room exactly as before).</summary>
        void BeginL10Tree(OzBlueScene s)
        {
            bool want = s != null && s.id == OzL10Briefing.BlueScene;
            if (!want)
            {
                if (L10TreeOn || treeRoot) DisposeTree();
                if (l10HidBomb) { if (bomb) bomb.gameObject.SetActive(true); if (bombCradle) bombCradle.gameObject.SetActive(true); l10HidBomb = false; }
                L10TreeOn = false; return;
            }
            L10TreeOn = true;
            if (bomb) bomb.gameObject.SetActive(false); if (bombCradle) bombCradle.gameObject.SetActive(false); l10HidBomb = true;   // the alcove stands empty: he comes out of it
            if (!treeRoot) BuildTree();
            if (treeRoot) treeRoot.localPosition = TreePos;
            stormOn = false; stormSkidAt = -10f; l10DoorsAt = -10f; hangAt = hangContact = -10f; hangDone = false; pushOn = false; chasePhase = -1; pushClinks = 0;
            if (lateBauble != null && lateBauble.pivot) lateBauble.pivot.gameObject.SetActive(false);
            if (ez != null && ez.Ok) { ez.Root.localPosition = StormFrom; ezYaw = ezYawGoal = 0f; ApplyYaw(ez, 0f); }          // behind the closed doors until the slam
            if (sk != null && sk.Ok) { sk.Root.localPosition = TreeSkMark; skYaw = skYawGoal = -25f; ApplyYaw(sk, skYaw); }
            if (jingle) jingle.Stop();
            L10HoldScreen();
            Debug.Log($"[EvilZod] L10 tree scene: tree {(treeRoot ? "built" : "MISSING")} ({bulbs.Count} bulbs, {baubles.Count} baubles), the alcove's bomb hidden{(l10Held ? ", full screen held for the opening fly-by" : "")}");
        }

                                                                                                                                       
                                                                                                                                          
                                                                                                                                  
                                                                                                                                      
                                                                                                                                   
                                                                                                                                         
        bool l10Held;
        void L10HoldScreen()
        {
            l10Held = false;
            if (!OnScreen || !cam) return;
            l10Held = true; cam.enabled = false;
            if (mainMasked) { if (mainSaved) mainSaved.cullingMask = mainMaskSaved; mainMasked = false; mainSaved = null; }
        }

        bool L10ScreenBeat(OzBlueBeat b)
        {
            switch (b.beat)
            {
                case "l10_screen_on":
                    if (l10Held) { l10Held = false; SetLive(true, true); Debug.Log($"[EvilZod] L10: the HQ full screen at {clock:F2} s of the scene"); }
                    return true;
                case "l10_screen_off":
                    if (OnScreen && cam && cam.enabled) { SetLive(false); Debug.Log($"[EvilZod] L10: the game's camera back at {clock:F2} s of the scene"); }
                    return true;
            }
            return false;
        }

        void DisposeTree()
        {
            if (treeRoot) Destroy(treeRoot.gameObject);
            treeRoot = null; bulbs.Clear(); bulbColour.Clear(); baubles.Clear(); lateBauble = null; treeGlow = null;
            if (jingle) { jingle.Stop(); Destroy(jingle); jingle = null; }
        }

        // ================================================================================================ the tree (built in code from the game's own bomb)
        GameObject Prim(PrimitiveType t, string name, Transform parent, Vector3 lp, Vector3 ls, Material m, bool shadows)
        {
            var g = GameObject.CreatePrimitive(t); g.name = name;
            var c = g.GetComponent<Collider>(); if (c) Destroy(c);
            g.layer = Layer; g.transform.SetParent(parent, false); g.transform.localPosition = lp; g.transform.localScale = ls;
            var r = g.GetComponent<MeshRenderer>();
            if (r) { r.sharedMaterial = m; r.renderingLayerMask = LightMask; r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off; r.lightProbeUsage = LightProbeUsage.Off; }
            return g;
        }

        void BuildTree()
        {
            var lib = Resources.Load<GameObject>("OpenZ/FX/legacy_nuke");
            if (!lib) { Debug.LogWarning("[EvilZod] L10 tree: Resources/OpenZ/FX/legacy_nuke missing: no tree"); return; }
            treeRoot = new GameObject("L10Tree") { layer = Layer }.transform; treeRoot.SetParent(transform, false); treeRoot.localPosition = TreePos;
            bool nuke = OzL10BlueNuke.On;                                                                 // kit l10_brief_blue: the bomb reads as a bomb
            // the dolly: a steel plate on four casters, a tow handle on its wing side (+X)
            var steel = Lit(new Color32(70, 74, 82, 255), 0.45f, 0.6f); var rubber = Lit(new Color32(24, 24, 26, 255), 0.2f, 0f);
            Prim(PrimitiveType.Cube, "DollyPlate", treeRoot, new Vector3(0f, DollyTop - 0.035f, 0f), new Vector3(1.0f, 0.07f, 1.0f), steel, true);
            foreach (var x in new[] { -0.4f, 0.4f }) foreach (var z in new[] { -0.4f, 0.4f })
            {
                var w = Prim(PrimitiveType.Cylinder, "Caster", treeRoot, new Vector3(x, 0.07f, z), new Vector3(0.14f, 0.03f, 0.14f), rubber, true);
                w.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            }
            var shaft = Prim(PrimitiveType.Cube, "HandleShaft", treeRoot, new Vector3(0.66f, 0.36f, 0f), new Vector3(0.42f, 0.035f, 0.035f), steel, true);
            shaft.transform.localRotation = Quaternion.Euler(0f, 0f, 42f);
            Prim(PrimitiveType.Cube, "HandleBar", treeRoot, new Vector3(0.82f, 0.52f, 0f), new Vector3(0.04f, 0.04f, 0.34f), rubber, true);
            // the bomb, upright: nose (its local +Z) up
            var holder = new GameObject("TreeBomb").transform; holder.SetParent(treeRoot, false);
            var model = Instantiate(lib, holder, false); model.name = "legacy_nuke";
            var blue = Resources.Load<Texture2D>("OpenZ/FX/legacy_nuke_blue");
            NukeFinsUsed = "blue";
            if (nuke && NukeYellowFins)
            {                                                                                                                     
                var yellow = Resources.Load<Texture2D>(NukeFinsRes);
                if (yellow) { blue = yellow; NukeFinsUsed = "yellow"; Debug.Log("[EvilZod] L10 tree: the bomb's fins and legs in yellow (" + NukeFinsRes + ")"); }
                else Debug.LogWarning("[EvilZod] L10 tree: Resources/" + NukeFinsRes + " missing: the fins stay blue");
            }
            var rs = model.GetComponentsInChildren<Renderer>(true);
            foreach (var r in rs)
            {
                r.shadowCastingMode = ShadowCastingMode.On; r.receiveShadows = true; r.renderingLayerMask = LightMask; r.lightProbeUsage = LightProbeUsage.Off;
                var mats = r.materials;
                foreach (var m in mats)
                {
                    if (!m) continue;
                    if (blue && m.HasProperty("baseColorTexture")) m.SetTexture("baseColorTexture", blue);
                                                                                                                                              
                                                                                           
                                                                                                                                                  
                    if (m.HasProperty("baseColorFactor") && !OzL10Briefing.Polish28Blue) m.SetColor("baseColorFactor", TreeTint);
                }
                r.materials = mats;
            }
            holder.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            Bounds Measure() { var b = new Bounds(); bool any = false; foreach (var r in rs) { if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds); } return b; }
            var b0 = Measure();
            holder.localScale = Vector3.one * (TreeHeight / Mathf.Max(0.05f, b0.size.y));
            var b1 = Measure();
            holder.position += new Vector3(treeRoot.position.x - b1.center.x, treeRoot.position.y + DollyTop - b1.min.y, treeRoot.position.z - b1.center.z);
            var bb = Measure();
            treeBase = bb.min.y - treeRoot.position.y; treeH = bb.size.y; treeR = BulbRadiusK * Mathf.Max(bb.size.x, bb.size.z);
            float RadiusAt(float hn) => treeR * (hn < 0.68f ? 1f : Mathf.Lerp(1f, 0.25f, (hn - 0.68f) / 0.32f)) + 0.035f;
            // round 3: the radiation sign painted on the skin (NukeSignDecal): its disc on the hull, read from the bake through the bomb's own
            // transform; a bulb or a tinsel flake that would lie on it moves out to its rim (in the skin's arc length and height), so the
            // string runs round the sign and nothing covers it
            bool decal = nuke && NukeSignDecal && L10DecalZone(rs);
            float decalAz = decal ? Mathf.Atan2(decalC.z, decalC.x) : 0f, decalRim = decal ? Mathf.Max(0.3f, new Vector2(decalC.x, decalC.z).magnitude) : 1f;
            bool OffDecal(ref float a, ref float hn, float keep)
            {
                if (!decal) return false;
                float s = Mathf.DeltaAngle(decalAz * Mathf.Rad2Deg, a * Mathf.Rad2Deg) * Mathf.Deg2Rad * decalRim, dy = treeBase + hn * treeH - decalC.y, rho = Mathf.Sqrt(s * s + dy * dy);
                if (rho >= keep) return false;
                if (rho < 1e-4f) { s = keep; dy = 0f; } else { s *= keep / rho; dy *= keep / rho; }
                a = decalAz + s / decalRim; hn = (decalC.y + dy - treeBase) / treeH; return true;
            }
            // the lights: 40 bulbs on a helix of five turns, a dark green wire between them, four colours chasing
            bulbOn = new Material[4]; bulbOff = new Material[4];
            for (int c = 0; c < 4; c++)
            {
                var col = (Color)TreeColours[c];
                bulbOn[c] = Glow(TreeColours[c], col.linear, TreeBulbGlow);
                bulbOff[c] = Lit(new Color32((byte)(TreeColours[c].r / 4), (byte)(TreeColours[c].g / 4), (byte)(TreeColours[c].b / 4), 255), 0.7f, 0.1f);
            }
            var wire = Lit(new Color32(20, 52, 30, 255), 0.3f, 0f);
            int N = Mathf.Max(8, TreeBulbCount); Vector3 prev = Vector3.zero;
            for (int i = 0; i < N; i++)
            {
                float k = i / (float)(N - 1), hn = Mathf.Lerp(nuke ? NukeHelixFrom : 0.08f, nuke ? NukeHelixTo : 0.9f, k), a = k * TreeHelixTurns * Mathf.PI * 2f, r = RadiusAt(hn);
                if (OffDecal(ref a, ref hn, decalR + TreeBulbSize * 0.5f + NukeDecalKeep)) r = RadiusAt(hn);           // round 3: round the painted sign
                var p = new Vector3(Mathf.Cos(a) * r, treeBase + hn * treeH, Mathf.Sin(a) * r);
                var g = Prim(PrimitiveType.Sphere, "Bulb" + i, treeRoot, p, Vector3.one * TreeBulbSize, bulbOn[i % 4], false);   // round 3: 0.09 (0.06 read as dots in the window); round 4: 64 of 0.115
                bulbs.Add(g.GetComponent<MeshRenderer>()); bulbColour.Add(i % 4);
                if (i > 0)
                {
                    var seg = Prim(PrimitiveType.Cube, "Wire" + i, treeRoot, (p + prev) * 0.5f, new Vector3(0.012f, 0.012f, Vector3.Distance(p, prev)), wire, false);
                    seg.transform.localRotation = Quaternion.LookRotation(p - prev, Vector3.up);
                }
                prev = p;
            }
            // tinsel: two loops of a sparkling ribbon (small gold and silver flakes on a flatter helix)
            var gold = Glow(new Color32(235, 200, 90, 255), new Color(1f, 0.78f, 0.3f), 0.35f); var silver = Glow(new Color32(210, 215, 225, 255), new Color(0.8f, 0.82f, 0.9f), 0.25f);
            for (int loop = 0; loop < 2; loop++)
                for (int i = 0; i < 46; i++)
                {
                    float k = i / 45f, hn = loop == 0 ? Mathf.Lerp(0.2f, 0.45f, k) : Mathf.Lerp(0.5f, 0.75f, k), a = k * 2f * Mathf.PI * 2f + loop * 1.3f, r = RadiusAt(hn) + 0.03f;
                    if (OffDecal(ref a, ref hn, decalR + NukeDecalKeep)) r = RadiusAt(hn) + 0.03f;                        // round 3: round the painted sign
                    var p = new Vector3(Mathf.Cos(a) * r, treeBase + hn * treeH, Mathf.Sin(a) * r);
                    var f = Prim(PrimitiveType.Cube, "Tinsel" + loop + "_" + i, treeRoot, p, new Vector3(0.055f, 0.012f, 0.035f), i % 2 == 0 ? gold : silver, false);
                    f.transform.localRotation = Quaternion.Euler(i * 37f, -a * Mathf.Rad2Deg, i * 53f);
                }
            // baubles on short hooks (glossy red, gold, blue, green), each swinging on its own pivot; one more for BS-01 to hang
            int nb = Mathf.Max(2, TreeBaubleCount);
            for (int i = 0; i < nb; i++)
            {
                bool late = i == nb - 1;
                float hn = late ? 0.42f : Mathf.Lerp(nuke ? NukeBaubleFrom : 0.14f, 0.8f, (i * 0.37f) % 1f), a = late ? 0f : i * 2.4f + 0.6f, r = RadiusAt(hn) + 0.07f;
                if (nuke && !late && !decal)
                {   // the warning plate stays clear: a bauble that would hang over it moves round to the plate's side
                    float da = Mathf.DeltaAngle(a * Mathf.Rad2Deg, NukeSignAzimuth), dy = Mathf.Abs(hn - NukeSignHn) * treeH;
                    if (Mathf.Abs(da) < 44f && dy < NukeSignSize * 0.5f + TreeBaubleSize + 0.1f) a = (NukeSignAzimuth + (da <= 0f ? 52f : -52f)) * Mathf.Deg2Rad;
                }
                if (decal && !late)
                {   // round 3: the painted sign stays clear: a bauble whose hook and ball would hang in front of the disc moves round to its side
                    float half = (decalR + TreeBaubleSize * 0.5f + 0.06f) / r * Mathf.Rad2Deg, da = Mathf.DeltaAngle(decalAz * Mathf.Rad2Deg, a * Mathf.Rad2Deg);
                    float midY = treeBase + hn * treeH - (0.06f + TreeBaubleSize) * 0.5f;
                    if (Mathf.Abs(da) < half && Mathf.Abs(midY - decalC.y) < decalR + (0.06f + TreeBaubleSize) * 0.5f + 0.04f)
                        a = decalAz + (da < 0f ? -1f : 1f) * (half + 6f) * Mathf.Deg2Rad;
                }
                var piv = new GameObject("Bauble" + i) { layer = Layer }.transform; piv.SetParent(treeRoot, false);
                piv.localPosition = new Vector3(Mathf.Cos(a) * r, treeBase + hn * treeH, Mathf.Sin(a) * r);
                Prim(PrimitiveType.Cube, "Hook", piv, new Vector3(0f, -0.03f, 0f), new Vector3(0.01f, 0.06f, 0.01f), steel, false);
                Prim(PrimitiveType.Sphere, "Ball", piv, new Vector3(0f, -0.06f - TreeBaubleSize * 0.5f, 0f), Vector3.one * TreeBaubleSize, Lit(TreeColours[i % 4], 0.88f, 0.45f), true);
                var bl = new Bauble { pivot = piv, axis = new Vector3(Mathf.Sin(a), 0f, -Mathf.Cos(a)) };
                baubles.Add(bl); if (late) { lateBauble = bl; piv.gameObject.SetActive(false); }
            }
            // the star on the nose
            var star = new GameObject("Star") { layer = Layer }; star.transform.SetParent(treeRoot, false);
            star.transform.localPosition = new Vector3(0f, treeBase + treeH + 0.1f, 0f);
            star.AddComponent<MeshFilter>().sharedMesh = StarMesh(0.16f, 0.07f, 0.035f);
            var sr = star.AddComponent<MeshRenderer>(); sr.sharedMaterial = Glow(new Color32(250, 205, 70, 255), new Color(1f, 0.8f, 0.3f), 1.1f);
            sr.renderingLayerMask = LightMask; sr.shadowCastingMode = ShadowCastingMode.Off;
            // a soft coloured glow of the bulbs on the room
            treeGlow = AddLight("TreeGlow", LightType.Point, new Vector3(0f, treeBase + treeH * 0.55f, 0.45f), Vector3.zero, new Color(1f, 0.78f, 0.55f), 1.2f, 2.6f, 50f, false, treeRoot);
            if (nuke) { if (decal) BuildNukeDecal(); else BuildNukeSign(steel); }                        // round 3: painted on the skin; NukeSignDecal false = round 2's plate
            foreach (var t in treeRoot.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = Layer;
        }

        // ================================================================================================ kit l10_brief_blue: the bomb reads as a bomb
        static Texture2D nukeSignTex;
        /// <summary>The radiation warning sign, drawn once by code (no picture file): a black square plate, a yellow disc, the black trefoil
        /// in the standard proportions (centre disc R, three 60 deg blades from 1.5 R to 5 R, one blade straight down). Mirror-symmetric,
        /// no lettering: it reads the same whichever way the quad's picture runs.</summary>
        static Texture2D NukeSignTexture()
        {
            if (nukeSignTex) return nukeSignTex;
            const int N = 256, SS = 3; var px = new Color32[N * N];
            Color black = new Color(0.06f, 0.06f, 0.07f), yellow = new Color(1f, 0.80f, 0.02f);
            const float disc = 0.90f, R = 0.15f;
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    Color sum = Color.black;
                    for (int sy = 0; sy < SS; sy++)
                        for (int sx = 0; sx < SS; sx++)
                        {
                            float u = ((x + (sx + 0.5f) / SS) / N) * 2f - 1f, v = ((y + (sy + 0.5f) / SS) / N) * 2f - 1f, d = Mathf.Sqrt(u * u + v * v);
                            Color c = black;
                            if (d < disc)
                            {
                                c = yellow;
                                if (d < R) c = black;
                                else if (d > 1.5f * R && d < 5f * R)
                                {
                                    float ang = Mathf.Atan2(v, u) * Mathf.Rad2Deg;                          // blades centred on 270 (down), 30 and 150 deg
                                    if (Mathf.Abs(Mathf.DeltaAngle(ang, 270f)) < 30f || Mathf.Abs(Mathf.DeltaAngle(ang, 30f)) < 30f || Mathf.Abs(Mathf.DeltaAngle(ang, 150f)) < 30f) c = black;
                                }
                            }
                            sum += c;
                        }
                    sum /= SS * SS; sum.a = 1f; px[y * N + x] = sum;
                }
            nukeSignTex = new Texture2D(N, N, TextureFormat.RGBA32, true) { name = "L10NukeSign", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4, hideFlags = HideFlags.DontSave };
            nukeSignTex.SetPixels32(px); nukeSignTex.Apply(true, false);
            return nukeSignTex;
        }

        /// <summary>The plate on the bomb's lens side (a steel backing, the sign on it, two struts back into the hull: it looks bolted on from
        /// every side) and the black-and-yellow hazard blocks round the dolly's edge. The plate stands outside the hull on that side and outside the
        /// lights' helix, so nothing covers it; the bulbs behind it are hidden by it.</summary>
        void BuildNukeSign(Material steel)
        {
            float az = NukeSignAzimuth * Mathf.Deg2Rad, y = treeBase + NukeSignHn * treeH, s = NukeSignSize;
            float r = Mathf.Max(NukeSignRadiusK * treeH + 0.02f, treeR + 0.035f + TreeBulbSize * 0.5f + 0.03f);
            Vector3 n = new Vector3(Mathf.Cos(az), 0f, Mathf.Sin(az)), at = n * r + Vector3.up * y;
            var face = Quaternion.LookRotation(n, Vector3.up);
            var back = Prim(PrimitiveType.Cube, "NukeSignPlate", treeRoot, at - n * 0.016f, new Vector3(s + 0.05f, s + 0.05f, 0.024f), Lit(new Color32(30, 31, 34, 255), 0.35f, 0.5f), true);
            back.transform.localRotation = face;
            var mat = Glow(new Color32(255, 255, 255, 255), Color.white, NukeSignGlow);
            if (mat) { var tex = NukeSignTexture(); mat.SetTexture("_BaseMap", tex); mat.SetTexture("_EmissionMap", tex); mat.SetFloat("_Smoothness", 0.25f); }
            // Unity's quad shows its picture toward its own -Z: it looks back along n, so the sign faces out
            var sign = Prim(PrimitiveType.Quad, "NukeSign", treeRoot, at, new Vector3(s, s, 1f), mat, false);
            sign.transform.localRotation = Quaternion.LookRotation(-n, Vector3.up);
            float len = Mathf.Max(0.1f, r - 0.19f * treeH);                                               // back to inside the hull's slimmest side (0.2 of the length out)
            float su = s >= 0.6f ? 0.2f : s * 0.3f;                                                       // round 2: the struts stay behind a smaller plate (0.66 m: 0.2 as before)
            foreach (float up in new[] { -su, su })
            {
                var strut = Prim(PrimitiveType.Cube, "NukeSignStrut", treeRoot, at - n * (0.03f + len * 0.5f) + Vector3.up * up, new Vector3(0.05f, 0.05f, len), steel, true);
                strut.transform.localRotation = face;
            }
            BuildDollyHazard();
        }

        // ================================================================================================ round 3: the sign painted ON the bomb's skin
        static Texture2D nukeDecalTex; static float nukeDecalTexRing = -1f;
        /// <summary>The painted sign's picture: the yellow disc fills the picture's circle (the decal's UVs: the disc = 0..1, centre 0.5), a thin
        /// black rim from NukeDecalRing of its radius out, the black trefoil in the standard proportions (centre disc R, three 60 deg blades from
        /// 1.5 R to 5 R, one straight down), alpha 0 outside the disc (black there, so the filtering at the edge stays black). No black square:
        /// the decal mesh itself ends at the disc's edge.</summary>
        static Texture2D NukeDecalTexture()
        {
            if (nukeDecalTex && nukeDecalTexRing == NukeDecalRing) return nukeDecalTex;
            const int N = 256, SS = 3; var px = new Color32[N * N];
            Color black = new Color(0.06f, 0.06f, 0.07f), yellow = new Color(1f, 0.80f, 0.02f);
            float ring = Mathf.Clamp(NukeDecalRing, 0.85f, 1f); const float R = 0.16f;
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    Color sum = new Color(0f, 0f, 0f, 0f);
                    for (int sy = 0; sy < SS; sy++)
                        for (int sx = 0; sx < SS; sx++)
                        {
                            float u = ((x + (sx + 0.5f) / SS) / N) * 2f - 1f, v = ((y + (sy + 0.5f) / SS) / N) * 2f - 1f, d = Mathf.Sqrt(u * u + v * v);
                            Color c = black; c.a = d < 1f ? 1f : 0f;
                            if (d < ring)
                            {
                                c = yellow;
                                if (d < R) c = black;
                                else if (d > 1.5f * R && d < 5f * R)
                                {
                                    float ang = Mathf.Atan2(v, u) * Mathf.Rad2Deg;                          // blades centred on 270 (down), 30 and 150 deg
                                    if (Mathf.Abs(Mathf.DeltaAngle(ang, 270f)) < 30f || Mathf.Abs(Mathf.DeltaAngle(ang, 30f)) < 30f || Mathf.Abs(Mathf.DeltaAngle(ang, 150f)) < 30f) c = black;
                                }
                            }
                            sum += c;
                        }
                    px[y * N + x] = sum / (SS * SS);
                }
            nukeDecalTex = new Texture2D(N, N, TextureFormat.RGBA32, true) { name = "L10NukeDecal", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4, hideFlags = HideFlags.DontSave };
            nukeDecalTex.SetPixels32(px); nukeDecalTex.Apply(true, false); nukeDecalTexRing = NukeDecalRing;
            return nukeDecalTex;
        }

        /// <summary>Finds the bomb's renderer whose mesh is the one the decal was baked on (its bounds match the bake's to 3 mm) and reads the
        /// disc's centre and radius into the tree's frame. False (round 2's plate instead, with a warning) if the data or the mesh does not fit.</summary>
        bool L10DecalZone(Renderer[] rs)
        {
            decalHost = null;
            float[] P = OzL10NukeDecal.V, B0 = OzL10NukeDecal.BoundsMin, B1 = OzL10NukeDecal.BoundsMax, C = OzL10NukeDecal.Centre;
            if (P == null || P.Length < 9 || P.Length % 3 != 0 || OzL10NukeDecal.N.Length != P.Length || OzL10NukeDecal.UV.Length != P.Length / 3 * 2 || OzL10NukeDecal.T.Length < 3 || OzL10NukeDecal.T.Length % 3 != 0)
            { Debug.LogWarning("[EvilZod] L10 tree: the decal data OzL10NukeDecal is malformed: round 2's plate instead"); return false; }
            Vector3 lo = new Vector3(B0[0], B0[1], B0[2]), hi = new Vector3(B1[0], B1[1], B1[2]);
            foreach (var r in rs)
            {
                var mf = r ? r.GetComponent<MeshFilter>() : null; var m = mf ? mf.sharedMesh : null;
                if (!m || Vector3.Distance(m.bounds.min, lo) > 0.003f || Vector3.Distance(m.bounds.max, hi) > 0.003f) continue;
                decalHost = r.transform; break;
            }
            if (!decalHost) { Debug.LogWarning("[EvilZod] L10 tree: no renderer of legacy_nuke has the mesh the decal was baked on (its bounds differ): round 2's plate instead"); return false; }
            decalC = treeRoot.InverseTransformPoint(decalHost.TransformPoint(new Vector3(C[0], C[1], C[2])));
            decalUnit = treeRoot.InverseTransformVector(decalHost.TransformVector(Vector3.right)).magnitude;   // the mesh's unit in the tree's metres
            decalR = OzL10NukeDecal.Radius * decalUnit;
            return true;
        }

        /// <summary>The painted sign: the baked hull triangles (OzL10NukeDecal, in the bomb mesh's own space) become a mesh under the bomb's own
        /// renderer, lifted NukeDecalLift along the hull's normals, drawn with the stage's glow template and the sign's picture (the yellow glows
        /// NukeSignGlow, as the plate's did); then the dolly's hazard blocks as in round 2. No plate, no backing, no struts.</summary>
        void BuildNukeDecal()
        {
            float[] P = OzL10NukeDecal.V, Nm = OzL10NukeDecal.N, U = OzL10NukeDecal.UV; int nv = P.Length / 3;
            float lift = NukeDecalLift / Mathf.Max(1e-4f, decalUnit);                                         // metres -> the mesh's own units
            var v = new Vector3[nv]; var nn = new Vector3[nv]; var uv = new Vector2[nv];
            for (int i = 0; i < nv; i++)
            {
                nn[i] = new Vector3(Nm[i * 3], Nm[i * 3 + 1], Nm[i * 3 + 2]);
                v[i] = new Vector3(P[i * 3], P[i * 3 + 1], P[i * 3 + 2]) + nn[i] * lift;
                uv[i] = new Vector2(U[i * 2], U[i * 2 + 1]);
            }
            var mesh = new Mesh { name = "L10NukeDecal" }; mesh.vertices = v; mesh.normals = nn; mesh.uv = uv; mesh.triangles = OzL10NukeDecal.T; mesh.RecalculateBounds();
            var g = new GameObject("NukeDecal") { layer = Layer }; g.transform.SetParent(decalHost, false);     // under the bomb's renderer: its mesh space
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = g.AddComponent<MeshRenderer>();
            var mat = Glow(new Color32(255, 255, 255, 255), Color.white, NukeSignGlow);
            if (mat) { var tex = NukeDecalTexture(); mat.SetTexture("_BaseMap", tex); mat.SetTexture("_EmissionMap", tex); mat.SetFloat("_Smoothness", 0.25f); }
            mr.sharedMaterial = mat; mr.renderingLayerMask = LightMask; mr.shadowCastingMode = ShadowCastingMode.Off; mr.receiveShadows = true; mr.lightProbeUsage = LightProbeUsage.Off;
            Debug.Log($"[EvilZod] L10 tree: the radiation sign painted on the bomb's skin ({OzL10NukeDecal.T.Length / 3} triangles, a {decalR * 2f:F2} m disc at {(decalC.y - treeBase) / Mathf.Max(0.01f, treeH):F2} of the height, azimuth {Mathf.Atan2(decalC.z, decalC.x) * Mathf.Rad2Deg:F0} deg, lifted {NukeDecalLift * 1000f:F1} mm)");
            BuildDollyHazard();
        }

                                                                                                                                                        
        void BuildDollyHazard()
        {
            // the dolly's edge in black-and-yellow blocks (real geometry: the stage's hazard texture is switched off on EvilZod's side)
            var hzY = Lit(new Color32(232, 184, 30, 255), 0.35f, 0.1f); var hzK = Lit(new Color32(22, 22, 24, 255), 0.3f, 0.1f);
            const int blocks = 10; float e = 0.515f, yy = DollyTop - 0.06f, w = 1.06f / blocks;
            for (int i = 0; i < blocks; i++)
            {
                float o = -0.53f + (i + 0.5f) * w; var m = i % 2 == 0 ? hzY : hzK;
                Prim(PrimitiveType.Cube, "DollyHazard", treeRoot, new Vector3(o, yy, e), new Vector3(w, 0.12f, 0.03f), m, false);
                Prim(PrimitiveType.Cube, "DollyHazard", treeRoot, new Vector3(o, yy, -e), new Vector3(w, 0.12f, 0.03f), m, false);
                Prim(PrimitiveType.Cube, "DollyHazard", treeRoot, new Vector3(e, yy, o), new Vector3(0.03f, 0.12f, w), m, false);
                Prim(PrimitiveType.Cube, "DollyHazard", treeRoot, new Vector3(-e, yy, o), new Vector3(0.03f, 0.12f, w), m, false);
            }
        }

        static Mesh StarMesh(float r, float ri, float depth)
        {
            var v = new List<Vector3> { new Vector3(0f, 0f, depth), new Vector3(0f, 0f, -depth) };
            for (int i = 0; i < 10; i++) { float a = Mathf.PI * 0.5f + i * Mathf.PI / 5f, rr = i % 2 == 0 ? r : ri; v.Add(new Vector3(Mathf.Cos(a) * rr, Mathf.Sin(a) * rr, 0f)); }
            var t = new List<int>();
            for (int i = 0; i < 10; i++)
            {
                int a = 2 + i, b = 2 + (i + 1) % 10;
                t.Add(0); t.Add(b); t.Add(a);                                                             // the front (seen from +Z)
                t.Add(1); t.Add(a); t.Add(b);                                                             // the back
            }
            var m = new Mesh { name = "L10Star" }; m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        // ================================================================================================ beats
        bool L10SetBeat(OzBlueBeat b)
        {
            if (!L10TreeOn) return false;
            if (L10ScreenBeat(b)) return true;
            switch (b.beat)
            {
                case "lights_chase": chasePhase = -1; return true;
                case "jingle_start":
                {
                    var c = ClipOf(OzL10Briefing.JingleLoopRes); if (!c) { Debug.LogWarning("[EvilZod] L10: the jingle Resources/" + OzL10Briefing.JingleLoopRes + " is missing"); return true; }
                    if (!jingle) { jingle = NewSource(20); jingle.loop = true; }
                    jingle.clip = c; jingle.volume = Mathf.Clamp01(VoiceGain * Mathf.Pow(10f, (OzL10BlueNuke.On ? NukeIntroJingleDb : JingleDb) / 20f)); jingle.Play(); jingleOutAt = -1f;                                                                     
                    OzSoundLog.Add("EvilZod", "l10_jingle", c.name, "PLAY 2D music (the tree scene)", jingle.volume);
                    return true;
                }
                case "doors_slam":
                    l10DoorsAt = clock;
                    if (jingle && jingle.isPlaying) jingleOutAt = clock;                                          // the music stops dead on this beat ...
                    if (OzL10Briefing.Polish28Blue) { SlamSoundsP28(); Kick(0.8f); KickBaubles(14f); return true; }
                    Sfx("OpenZ/Audio/Sfx/sd_door_blast_open_a", -4f, 1f, "l10_doors_slam");
                    Sfx("OpenZ/Audio/Sfx/EvilZod/evilzod_dash_whoosh_1", -8f, 1f, "l10_whip_whoosh", sfxB);
                    Sfx(OzL10Briefing.JingleScratchRes, JingleDb + 1f, 1f, "l10_jingle_scratch");                // ... and the record scratch plays on the same frame
                    Kick(0.8f); KickBaubles(14f);
                    return true;
                case "jingle_tag":
                    if (OzL10Briefing.TagOn && !OzBlueCameo.L10Skipping)
                    {                                                                                                                                   
                        bool nk = OzL10BlueNuke.On;
                        OzBlueCameo.L10PlayTag(ClipOf(OzL10Briefing.JingleTagRes), Mathf.Clamp01(VoiceGain * Mathf.Pow(10f, (nk ? NukeTagDb : JingleDb) / 20f)), nk ? NukeTagSeconds : 0f);
                    }
                    return true;
            }
            return false;
        }

        bool L10EvilZodBeat(OzBlueBeat b)
        {
            if (!L10TreeOn || ez == null || !ez.Ok) return false;
            switch (b.beat)
            {
                case "storm_in":
                {   // out of the alcove to his mark on his own walk take, quick and leaning into it
                    stormTo = new Vector3(-0.55f, 0f, 0f);
                    if (!ez.Rig.HasWalk) ez.Rig.LoadWalk(Folder, "EvilZod");
                    Vector3 way = stormTo - ez.Root.localPosition; way.y = 0f; float dist = way.magnitude, secs = Mathf.Max(0.5f, b.a);
                    ez.Rig.WalkRate = Mathf.Clamp(dist / secs / Mathf.Max(0.2f, ez.Rig.WalkSpeed), 1f, 2.4f);
                    ez.Rig.StartWalkCut();
                    ezYaw = ezYawGoal = dist > 1e-3f ? Vector3.SignedAngle(Vector3.forward, way / dist, Vector3.up) : 0f; ApplyYaw(ez, ezYaw);
                    ezLeanGoal = 8f; ezLook = LookMode.Cam; stormOn = true; stormParity = -1;
                    return true;
                }
                case "nuke_take":                                                                                                                                                                                                                               
                    ezYawGoal = b.a > 0f ? b.a : 50f; ezLook = LookMode.Board; ezLeanGoal = 5f; Servo();
                    return true;
                case "nuke_back":                                                                            // square to the lens again for BS-01's answer
                    ezYawGoal = 0f; ezLeanGoal = 0f; Servo();
                    return true;
                case "admire":                                                                                                                                                                                
                    ezLook = LookMode.Board; ezChestGoal = 4f * Mathf.Max(0.2f, b.a); ezLeanGoal = 0f;
                    return true;
            }
            return false;
        }

        bool L10SidekickBeat(OzBlueBeat b)
        {
            if (!L10TreeOn || sk == null || !sk.Ok) return false;
            switch (b.beat)
            {
                case "hang_bauble":
                    hangAt = clock; hangContact = clock + Mathf.Max(0.3f, b.a); hangDone = false;
                    skYawGoal = -90f; SetSkHand(SkHand.Present, Mathf.Max(0.3f, b.a) + 0.35f); skLeanGoal = 7f; skLeanUntil = hangContact + 0.25f; skLook = SkLook.Away; SkServo();
                    return true;
                case "pull_dolly":
                {   // he turns to the wing (+X) and tows the dolly behind him by its handle: small slow steps, leaning into it
                    float secs = Mathf.Max(0.6f, b.a);
                    Vector3 at = sk.Root.localPosition - skDrawOff; at.y = 0f;
                    pushOffset = (treeRoot ? treeRoot.localPosition : TreePos) - at; pushOn = true; pushEnd = clock + secs + 0.35f; pushSqueakAt = clock + 0.35f; pushClinks = 0;
                    skWalkTo = at + Vector3.right * 0.6f; skWalkHasTarget = true; skWalkAt = clock; skWalkFor = secs; skWalkDir = Vector3.right; skAfterWalkYaw = 90f;
                    skYawGoal = 90f; skWalkRate = Mathf.Max(0.15f, 0.6f / secs / Mathf.Max(0.2f, sk.Rig.WalkSpeed));
                    skLeanGoal = 9f; skLeanUntil = clock + secs + 0.3f; SetSkHand(SkHand.Side, 0f); skLook = SkLook.Away; SkServo();
                    KickBaubles(6f);
                    return true;
                }
                case "freeze":                                                                                                                       
                    if (sk.Rig.Walking) sk.Rig.StopWalk(0.1f);
                    skWalkAt = -10f; skWalkHasTarget = false; pushOn = false; skLeanGoal = 0f; skLook = SkLook.Ez; skBlinkT = 0f;
                    KickBaubles(4f);
                    return true;
            }
            return false;
        }

        void KickBaubles(float amp) { foreach (var b in baubles) if (b.pivot && b.pivot.gameObject.activeSelf) { b.kickAt = clock - Random.Range(0f, 0.12f); b.amp = amp * Random.Range(0.7f, 1.2f); } }

        // ================================================================================================ frame
        /// <summary>TickEvilZod, in place of the rest pose: his walk out of the alcove this frame (false = not walking: the rest pose).</summary>
        bool TickL10StormTake(OzPoseRig rig, float dt)
        {
            if (!L10TreeOn || (!stormOn && !rig.Walking)) return false;
            bool fromTake = rig.TickWalk(dt);
            if (stormOn && dt > 0f)
            {
                Vector3 to = stormTo - ez.Root.localPosition; to.y = 0f;
                float step = rig.WalkSpeed * rig.WalkRate * dt;
                if (to.magnitude <= step + 0.02f)
                {   // on his mark: the skid, the lean back, the chest to the lens
                    ez.Root.localPosition = new Vector3(stormTo.x, ez.Root.localPosition.y, stormTo.z);
                    rig.StopWalk(0.15f); stormOn = false; stormSkidAt = clock;
                    Sfx("OpenZ/Audio/Sfx/EvilZod/evilzod_dash_skid_1", -9f, 1f, "l10_ez_skid", sfxB);
                    ezLeanGoal = -6f; ezYawGoal = 0f; Kick(0.35f);
                }
                else ez.Root.localPosition += to.normalized * step;
                int parity = rig.WalkPhase < 0.5f ? 0 : 1;
                if (parity != stormParity) { stormParity = parity; if (OzL10Briefing.Polish28Blue) SfxRandom(LightSteps, StormStepDb, 0.96f, 1.04f, "l10_ez_step", StepOwn()); else SfxRandom(LightSteps, -9f, 0.72f, 0.8f, "l10_ez_step", StepSource); }
            }
            return fromTake;
        }

        /// <summary>LateUpdate after both robots: the doors, the lights, the baubles, the dolly, the music's stop.</summary>
        void TickL10Tree(float dt)
        {
            if (!L10TreeOn) return;
            TickSlamP28(dt);
            if (jingle && jingle.isPlaying && OzBlueCameo.L10Skipping) { jingle.Stop(); jingleOutAt = -1f; OzSoundLog.Add("EvilZod", "l10_jingle", jingle.clip ? jingle.clip.name : null, "STOP (the briefing is skipped)"); }
            if (stormSkidAt >= 0f && clock - stormSkidAt > 0.25f) { ezLeanGoal = 0f; stormSkidAt = -10f; }
            // the doors bang open in 0.16 s (overshoot and settle), over the room's own slow slide
            if (l10DoorsAt >= 0f && doorL && doorR)
            {
                float u = Mathf.Clamp01((clock - l10DoorsAt) / 0.16f), c1 = 1.7f, c3 = c1 + 1f;
                float k = u >= 1f ? 1f : 1f + c3 * Mathf.Pow(u - 1f, 3f) + c1 * Mathf.Pow(u - 1f, 2f);
                doorL.localPosition = new Vector3(0.625f + 1.28f * k, 1.5f, -3.42f); doorR.localPosition = new Vector3(-0.625f - 1.28f * k, 1.5f, -3.42f);
            }
            if (jingle && jingleOutAt >= 0f)
            {   // one frame's fade, then silence
                jingle.volume = Mathf.MoveTowards(jingle.volume, 0f, Mathf.Max(dt, 0.001f) / 0.012f * 0.5f);
                if (jingle.volume <= 0.001f || clock - jingleOutAt > 0.03f) { jingle.Stop(); jingleOutAt = -1f; OzSoundLog.Add("EvilZod", "l10_jingle", jingle.clip ? jingle.clip.name : null, "STOP on the slam's beat"); }
            }
            if (!treeRoot) return;
            // the chase: three of every four bulbs lit, stepping ChaseHz times a second
            int phase = Mathf.FloorToInt(clock * ChaseHz);
            if (phase != chasePhase)
            {
                chasePhase = phase;
                for (int i = 0; i < bulbs.Count; i++) if (bulbs[i]) { int c = bulbColour[i]; bulbs[i].sharedMaterial = (i + phase) % 4 != 0 ? bulbOn[c] : bulbOff[c]; }
            }
            if (treeGlow) treeGlow.intensity = 1.5f + 0.35f * Mathf.Sin(clock * ChaseHz * Mathf.PI);       // round 4: brighter (1.1 + 0.25)
            // BS-01 hangs one more bauble: it appears in his mittens' reach on the contact, swings, clinks
            if (!hangDone && hangContact >= 0f && clock >= hangContact && lateBauble != null && lateBauble.pivot)
            {
                hangDone = true; lateBauble.pivot.gameObject.SetActive(true); lateBauble.kickAt = clock; lateBauble.amp = 22f;
                Sfx("OpenZ/Audio/Sfx/Foley/sd_can_clink_a", -14f, 1.9f, "l10_bauble_clink", sfxB);
            }
            if (hangDone && hangAt >= 0f && clock > hangContact + 0.45f) { skYawGoal = -25f; skLook = SkLook.Ez; hangAt = -10f; }
            foreach (var b in baubles)
            {
                if (!b.pivot) continue;
                float e = clock - b.kickAt, ang = e > 0f && e < 4f ? b.amp * Mathf.Exp(-e / 1.2f) * Mathf.Sin(e * 1.6f * Mathf.PI * 2f) : 0f;
                b.pivot.localRotation = Quaternion.AngleAxis(ang, b.axis);
            }
            // the tow: the dolly follows him by its handle; the casters squeak, the ornaments jingle
            if (pushOn && sk != null && sk.Ok)
            {
                Vector3 at = sk.Root.localPosition - skDrawOff; at.y = 0f;
                treeRoot.localPosition = at + pushOffset;
                if (clock >= pushSqueakAt)
                {
                    pushSqueakAt = clock + 0.7f;
                    var sq = ClipOf(OzL10Briefing.SqueakRes);
                    if (sq) Sfx(OzL10Briefing.SqueakRes, -16f, 1f, "l10_dolly_squeak", sfxB);
                    else Sfx("OpenZ/Audio/Sfx/SoundV3/s3_servo_tick_a", -18f, 1.9f, "l10_dolly_squeak_standin", sfxB);   // stand-in until the squeak exists (BRIEFING_L10.md 7.3)
                    if (pushClinks++ == 0 && ClipOf(OzL10Briefing.OrnamentRes)) Sfx(OzL10Briefing.OrnamentRes, -14f, 1f, "l10_ornament_jingle");
                    else if (!ClipOf(OzL10Briefing.OrnamentRes)) Sfx("OpenZ/Audio/Sfx/Foley/sd_can_clink_a", -19f, Random.Range(1.75f, 2.1f), "l10_ornament_clink_standin");
                    KickBaubles(5f);
                }
                if (clock > pushEnd) pushOn = false;
            }
        }

                                                                                                                                                       
                                                                                                                                             
                                                                                                                                       
                                                                                                                                           
                                                                                                                                       
                                                                                                                                        
                                                                                                                                            
                                                                                                                
        public static float ScratchStroke = 0.24f, DoorFrom = 1.40f, DoorDb = -5f, WhooshDb = -9f, StormStepDb = -12f;
        AudioSource l10DoorSrc, l10WhooshSrc, l10ScratchSrc, l10StepSrc;

        AudioSource StepOwn() { if (!l10StepSrc) l10StepSrc = NewSource(40); return l10StepSrc; }

        void PlayOwn(ref AudioSource src, string res, float db, float from, string key)
        {
            var c = ClipOf(res);
            if (!c) { OzSoundLog.Add("EvilZod", key, res, "missing clip"); return; }
            if (!src) src = NewSource(30);
            src.Stop(); src.clip = c; src.pitch = 1f; src.volume = Mathf.Clamp01(VoiceGain * Mathf.Pow(10f, db / 20f));
            src.timeSamples = Mathf.Clamp(Mathf.RoundToInt(from * c.frequency), 0, Mathf.Max(0, c.samples - 1));
            src.Play();
            OzSoundLog.Add("EvilZod", key, c.name, from > 0f ? $"played from {from:F2} s (own source)" : "played (own source)", src.volume);
        }

        void SlamSoundsP28()
        {
            PlayOwn(ref l10DoorSrc, "OpenZ/Audio/Sfx/sd_door_blast_open_a", DoorDb, DoorFrom, "l10_doors_slam");
            PlayOwn(ref l10WhooshSrc, "OpenZ/Audio/Sfx/EvilZod/evilzod_dash_whoosh_1", WhooshDb, 0f, "l10_whip_whoosh");
            PlayOwn(ref l10ScratchSrc, OzL10Briefing.JingleScratchRes, JingleDb + 1f, 0f, "l10_jingle_scratch");
        }

        void TickSlamP28(float dt)
        {
            if (!l10ScratchSrc || !l10ScratchSrc.isPlaying) return;
            if (OzBlueCameo.L10Skipping) { l10ScratchSrc.Stop(); return; }
            if (l10ScratchSrc.time < ScratchStroke) return;
            l10ScratchSrc.volume = Mathf.MoveTowards(l10ScratchSrc.volume, 0f, Mathf.Max(dt, 0.001f) / 0.025f);
            if (l10ScratchSrc.volume <= 0.001f) { l10ScratchSrc.Stop(); OzSoundLog.Add("EvilZod", "l10_jingle_scratch", l10ScratchSrc.clip ? l10ScratchSrc.clip.name : null, "STOP after its first stroke"); }
        }

                                                                                                                                         
        // the hand folded back over the forearm). point_sk aimed the arm straight at BS-01's head, who stands behind his right shoulder by
        // the tree (z -1.85 m, he at 0): a point BACKWARDS with the elbow pole up folds the forearm and turns the wrist past its limit.
        // Polish28Blue: the point stays in his front (out to his right side at least PointSideMin, forward at least PointFwdK of that,
        // between PointDownMax down and PointUpMax up), elbow down and out, palm down: a straight arm, the wrist in line with the forearm.
        public static float PointSideMin = 0.35f, PointFwdK = 0.55f, PointDownMax = 0.40f, PointUpMax = 0.08f, PointReachK = 0.90f;
        bool L10PointSk(bool right, Vector3 sh, Vector3 skHead, float reach, ref Vector3 pole, ref Vector3 palm, out Vector3 p)
        {
            p = default;
            if (!L10TreeOn || !OzL10Briefing.Polish28Blue || ez == null || !ez.Ok) return false;
            var rig = ez.Rig; Vector3 side = rig.Right * (right ? 1f : -1f), fwd = rig.Fwd; fwd.y = 0f; fwd = fwd.sqrMagnitude > 1e-6f ? fwd.normalized : Vector3.forward;
            Vector3 d = (skHead - sh).normalized;
            float o = Mathf.Max(Vector3.Dot(d, side), PointSideMin), f = Mathf.Max(Vector3.Dot(d, fwd), PointFwdK * o), u = Mathf.Clamp(d.y, -PointDownMax, PointUpMax);
            Vector3 dir = (side * o + fwd * f + Vector3.up * u).normalized;
            pole = Vector3.down * 0.7f + side * 0.5f - fwd * 0.1f; palm = Vector3.down;
            p = sh + dir * (reach * PointReachK);
            return true;
        }

        // ================================================================================================ framings
        static bool L10Known(string n) => n == "l10_tree" || n == "l10_two_tree" || n == "l10_ez_tree" || n == "l10_two";

                                                                                                                                        
                                                                                                                                           
                                                                                                                                           
                                                                                                                                            
                                                                                                                                             
                                                                                                          
        readonly List<Vector3> fitPts = new List<Vector3>(24);
        static void L10Box(List<Vector3> o, Vector3 c, float hw, float hd, float h)
        {
            for (int i = 0; i < 8; i++) o.Add(new Vector3(c.x + ((i & 1) == 0 ? -hw : hw), c.y + ((i & 2) == 0 ? 0f : h), c.z + ((i & 4) == 0 ? -hd : hd)));
        }
        /// <summary>The framing from heading `yaw` / elevation `elev` that holds every point with the shares `free` (left, right, top, bottom)
        /// of the picture kept empty: the aim and the distance are found by projecting the points through the lens (ten rounds).</summary>
        Framing L10Fit(List<Vector3> pts, float fov, float elev, float yaw, Vector4 free, int subject)
        {
            float el = elev * Mathf.Deg2Rad, yw = yaw * Mathf.Deg2Rad;
            Vector3 dir = new Vector3(Mathf.Sin(yw) * Mathf.Cos(el), Mathf.Sin(el), Mathf.Cos(yw) * Mathf.Cos(el)), fw = -dir;
            Vector3 rt = Vector3.Cross(Vector3.up, fw).normalized, up = Vector3.Cross(fw, rt);
            float tv = Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad), th = tv * FeedAspect;
            Vector3 look = Vector3.zero; for (int i = 0; i < pts.Count; i++) look += pts[i]; look /= Mathf.Max(1, pts.Count);
            float dist = 6f;
            for (int it = 0; it < 10; it++)
            {
                Vector3 c = look + dir * dist; float x0 = 1e9f, x1 = -1e9f, y0 = 1e9f, y1 = -1e9f, zs = 0f;
                for (int i = 0; i < pts.Count; i++)
                {
                    Vector3 v = pts[i] - c; float z = Mathf.Max(0.3f, Vector3.Dot(v, fw)), x = Vector3.Dot(v, rt) / z, y = Vector3.Dot(v, up) / z;
                    x0 = Mathf.Min(x0, x); x1 = Mathf.Max(x1, x); y0 = Mathf.Min(y0, y); y1 = Mathf.Max(y1, y); zs += z;
                }
                float zm = zs / Mathf.Max(1, pts.Count);
                float s = Mathf.Max((x1 - x0) / (2f * th * Mathf.Max(0.2f, 1f - free.x - free.y)), (y1 - y0) / (2f * tv * Mathf.Max(0.2f, 1f - free.z - free.w)));
                look += rt * (((x0 + x1) * 0.5f - th * (free.x - free.y)) * zm) + up * (((y0 + y1) * 0.5f - tv * (free.w - free.z)) * zm);
                dist = Mathf.Clamp(dist * s, 1.5f, 30f);
            }
            return new Framing { look = look, dist = dist, fov = fov, elev = elev, yaw = yaw, wide = true, subject = subject };
        }
        /// <summary>Round 4's framings (false = not one of them, or NukeReframe is off: round 3's below).</summary>
        bool L10FrameR4(string n, Vector3 tp, float top, out Framing f)
        {
            f = default;
            if (!NukeReframe || !OzL10BlueNuke.On || n == "l10_two_tree") return false;
            float H = EzHeight, h = SkHeight; Vector3 ep = EzPos, sp = SkPos;
            fitPts.Clear();
            L10Box(fitPts, new Vector3(tp.x, 0f, tp.z), 0.82f, 0.82f, top);                                 // the bomb on its dolly, lights, wings and star
            L10Box(fitPts, new Vector3(sp.x, 0f, sp.z), NukeBoxSk.x * h, 0.2f * h, NukeBoxSk.y * h);          // BS-01
            if (n == "l10_tree") { f = L10Fit(fitPts, NukeOpenFov, NukeOpenElev, NukeOpenYaw, NukeOpenFree, 0); return true; }   // the opening: the whole bomb, BS-01 whole beside it
            L10Box(fitPts, new Vector3(ep.x, 0f, ep.z), NukeBoxEz.x * H, 0.17f * H, NukeBoxEz.y * H);         // EvilZod, hat and arms
            if (n == "l10_ez_tree") { f = L10Fit(fitPts, 32f, -6f, -4f, NukeTwoFree, 1); return true; }                                                         
            f = L10Fit(fitPts, 32f, -5f, -6f, NukeTwoFree, 0); return true;                                                                                                           
        }

        bool L10Frame(string n, out Framing f)
        {
            f = default;
            if (!L10TreeOn || !treeRoot || !L10Known(n)) return false;
            Vector3 tp = treeRoot.localPosition, mid = tp + Vector3.up * (treeBase + treeH * 0.5f);
            float top = treeBase + treeH + 0.3f;
            EzPoints(out var eTop, out var eFace, out var eChest, out var eHips, out var eFeet);
            SkPoints(out var sTop, out var sEyes, out var sHips, out var sFeet);
            if (L10FrameR4(n, tp, top, out f)) return true;                                                  // round 4: fitted to the real boxes
            if (n == "l10_two") { f = ResolveHq("two"); return true; }                                                                          
            switch (n)
            {
                case "l10_tree": f = Single(mid, -0.05f, top + 0.05f, 1.5f, 30f, 5f, 12f, 0); f.wide = true; return true;   // the blinking tree, close
                case "l10_two_tree": f = Pair(mid, sEyes, Mathf.Min(sFeet.y, 0f) - 0.12f, Mathf.Max(top, sTop.y) + 0.12f, 1.0f, 32f, -2f, -6f); f.subject = 2; return true;
                default: f = Pair(eChest, mid, eFeet.y - 0.06f, Mathf.Max(eTop.y, top) + 0.2f, 1.1f, 32f, -6f, -4f); f.subject = 1; return true;   // l10_ez_tree
            }
        }
    }

    public sealed partial class OzBlueCameo
    {
        AudioSource l10Tag;
                                                                                                                                               
                                                                                                                                                 
                                                                                                   
        void L10ScreenDone(Show p)
        {
            if (p == null || p.kind != "briefing" || p.scene == null || p.scene.id != OzL10Briefing.BlueScene) return;
            if (stage) { stage.SetLive(false); UnloadStage(); }
            Debug.Log($"{Tag} L10 blue briefing (full screen) done: the game's camera back, the stage unloaded");
        }
        /// <summary>The scene on now is being skipped (its fade-out runs): the tree scene's music stops with the voices.</summary>
        public static bool L10Skipping => I && I.show != null && I.show.fadeSpeed > 0f;
                                                                                                                                                         
        public static void L10PlayTag(AudioClip c, float vol, float seconds = 0f)
        {
            if (!I || !c) return;
            if (!I.l10Tag) { I.l10Tag = I.gameObject.AddComponent<AudioSource>(); I.l10Tag.playOnAwake = false; I.l10Tag.spatialBlend = 0f; I.l10Tag.priority = 20; I.l10Tag.bypassReverbZones = true; I.l10Tag.ignoreListenerPause = false; }
            I.l10Tag.Stop(); I.l10Tag.clip = c; I.l10Tag.volume = vol; I.l10Tag.Play();
            OzSoundLog.Add("EvilZod", "l10_jingle_tag", c.name, seconds > 0f ? $"PLAY 2D music (the outro button, cut after {seconds:F2} s)" : "PLAY 2D music (the button after \"I like it.\")", vol);
            if (I.l10TagOut != null) I.StopCoroutine(I.l10TagOut);
            I.l10TagOut = seconds > 0f ? I.StartCoroutine(I.L10TagOut(seconds, vol)) : null;
        }
        Coroutine l10TagOut;
        /// <summary>Kit l10_brief_blue: the outro button plays `seconds`, then fades over 0.35 s and stops (the level's start line follows it).</summary>
        System.Collections.IEnumerator L10TagOut(float seconds, float vol)
        {
            var src = l10Tag; float t = 0f;
            while (src && src.isPlaying && t < seconds) { t += Mathf.Min(Step, 0.1f); yield return null; }
            for (float f = 0f; src && src.isPlaying && f < 0.35f; f += Mathf.Min(Step, 0.1f)) { src.volume = vol * (1f - Mathf.Clamp01(f / 0.35f)); yield return null; }
            if (src && src.isPlaying) { src.Stop(); OzSoundLog.Add("EvilZod", "l10_jingle_tag", src.clip ? src.clip.name : null, "STOP (faded out)"); }
            l10TagOut = null;
        }
    }
}
