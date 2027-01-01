using System.Collections.Generic;
using OpenZ.Sim;
using UnityEngine;
using UnityEngine.Rendering;

namespace OpenZ
{

    /// <summary>
    /// Three cues, every value tunable live on this component in Play mode:
    /// <list type="number">
    /// <item>TeamLit globals (_OZTeamLook, _OZTeamRim): vivid team accents, a team panel on turret tops / roofs
    /// (TeamPaint.PanelRules), a light livery tint on owned paint, flat grey paint and dark unlit accents on neutral (empty)
    /// objects, a thin team rim by day on vehicles / cannons / buildings and a stronger team rim at night (robots too).</item>
    /// <item>Ground team discs under every owned vehicle, cannon and robot: a soft fill and a ring, drawn on the ground under
    /// the unit (depth tested, the unit covers its middle). The Team Rings option uses a soft underglow at night.</item>
    /// <item>The empty marker: a dashed grey ring under every neutral (empty) vehicle and cannon, the ones any robot can take, and
    /// (fainter, just outside the footprint) around every neutral factory, radar and repair station (never forts or bridges).</item>
    /// </list>
    /// The globals are 0 until set, so TeamLit renders exactly the old look without this class. Nothing here touches the sim.
    /// Drawn with Graphics.DrawMesh (no renderer inside the unit, so TeamPaint, UnitView bounds and BuildingBreaker never see
    /// the discs), OpenZ/Overlay material (queue 3049: under the selection rings, 3050).
    /// </summary>
    [DefaultExecutionOrder(80)]
    public partial class TeamReadability : MonoBehaviour
    {
        [Header("TeamLit: vehicles, cannons, buildings")]
        [Range(0, 1), Tooltip("Accents (lenses, stripes, bands) in the vivid team colour; neutral: dark unlit grey")] public float accentVivid = 1f;
        [Range(0, 0.6f), Tooltip("Team tint on the owned paint (0 = khaki like v1)")] public float livery = 0.18f;
        [Range(0, 1), Tooltip("Team panels on turret tops / roofs (TeamPaint.PanelRules)")] public float panels = 1f;
        [Range(0, 1), Tooltip("Neutral (empty) objects: flat grey paint")] public float neutralGrey = 1f;
        [Header("Team rim (thin outline)")]
        [Range(0, 1)] public float rimDay = 0.4f;
        [Range(0, 1)] public float rimNight = 0.15f;
        [Range(0, 2)] public float rimGain = 0.45f;
        [Range(0, 0.3f), Tooltip("Team panels glow faintly at night")] public float nightPanelLift = 0.10f;
        [Header("Ground discs")]
        public bool discs = false;
        public bool robotDiscs = false;
        [Tooltip("Dashed grey ring under neutral (empty) vehicles and cannons")] public bool emptyMarkers = true;
        [Tooltip("Dashed grey ring around neutral factories, radars and repair stations")] public bool emptyBuildings = true;
        [Range(0, 1)] public float fillCentre = 0.10f, fillEdge = 0.20f, ringAlpha = 0.80f, emptyAlpha = 0.8f, robotAlpha = 0.9f;
        [Range(0, 1), Tooltip("Neutral building ring alpha x emptyAlpha")] public float buildingEmptyAlpha = 0.7f;
        [Tooltip("Neutral building ring radius x the building's half footprint (clamped 3..8 m)")] public float buildingRadiusScale = 1.05f;
        [Range(0.5f, 2f), Tooltip("Disc radius x the vehicle footprint (adjusted for bikes and oversized hulls)")] public float radiusScale = 1.12f;

        // half 2.0 m -> ring 1.4-1.8 m, base half 1.7 m) and the depth test hid almost all of it, the empty marker included
        [Range(0.5f, 2f), Tooltip("Cannons: disc radius x the half footprint (clamped 2.2..4.2 m), so the ring clears the base / sandbags")] public float cannonRadiusScale = 1.25f;
        public float robotRadius = 0.76f, toughRadius = 0.85f;
        public float dayGain = 0.95f, nightGainRed = 0.85f, nightGainBlue = 0.45f, nightGainEmpty = 0.4f;
        [Tooltip("Height above the walk surface (m); the selection ring sits at 0.25")] public float lift = 0.18f;

        public static TeamReadability I { get; private set; }
        public static readonly Vector4 DefaultLook = new Vector4(1f, 0.18f, 1f, 1f), DefaultRim = new Vector4(0.4f, 0.15f, 0.45f, 0.10f);
        static readonly int LookId = Shader.PropertyToID("_OZTeamLook"), RimId = Shader.PropertyToID("_OZTeamRim"), ColorId = Shader.PropertyToID("_Color"),
                            ZTestId = Shader.PropertyToID("_ZTest");
        static bool globalsSet;

        /// <summary>Sets the TeamLit globals once per domain (TeamPaint.Apply calls it, so edit mode shows the v2 look too).</summary>
        public static void EnsureGlobals()
        {
            if (globalsSet) return;
            globalsSet = true;
            Shader.SetGlobalVector(LookId, I ? I.Look : DefaultLook);
            Shader.SetGlobalVector(RimId, I ? I.Rim : DefaultRim);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        internal static void Boot()
        {
            if (I) { I.enabled = true; return; }
            var go = new GameObject("TeamReadability");
            DontDestroyOnLoad(go);
            go.AddComponent<TeamReadability>();
        }

        Vector4 Look => new Vector4(accentVivid, livery, panels, neutralGrey);
        Vector4 Rim => new Vector4(rimDay, rimNight, rimGain, nightPanelLift);
        Vector4 shownLook = new Vector4(-1, 0, 0, 0), shownRim;
        Mesh discMesh, dashMesh; float meshKey = -1f;
        readonly Material[] unitDiscs = new Material[(int)Team.Black + 1];
        readonly Material[] robotTeamDiscs = new Material[(int)Team.Black + 1];
        readonly MaterialPropertyBlock[] pausedUnits = new MaterialPropertyBlock[(int)Team.Black + 1];
        readonly MaterialPropertyBlock[] pausedRobots = new MaterialPropertyBlock[(int)Team.Black + 1];
        Material emptyMat, emptyBuildingMat;
        float retryMaterialsAt;
        ZWorld ringWorld;
        readonly Dictionary<int, float> radii = new Dictionary<int, float>();
        readonly Dictionary<int, float> groundY = new Dictionary<int, float>();
        int groundCursor;
        // neutral buildings (rebuilt every 0.5 s: ownership flips with the zone flag): (sim object, ring position on the ground, radius)
        readonly List<(ZObject o, Vector3 p, float r)> neutralBuildings = new List<(ZObject, Vector3, float)>();
        readonly Dictionary<int, (Vector3 off, float r)> buildingRing = new Dictionary<int, (Vector3, float)>();
        float nextBuildingScan;

        void OnEnable() { if (!I) I = this; }
        void OnDisable() { if (I == this) I = null; }

        void PushGlobals()
        {
            var l = Look; var r = Rim;
            if (l == shownLook && r == shownRim) return;
            shownLook = l; shownRim = r; globalsSet = true;
            Shader.SetGlobalVector(LookId, l);
            Shader.SetGlobalVector(RimId, r);
        }

        // ------------------------------------------------------------------ meshes (radial alpha profiles, vertex colour alpha)
        static Mesh Radial(float[] radius, float[] alpha, int seg)
        {
            var v = new List<Vector3>(); var c = new List<Color>(); var t = new List<int>();
            int rings = radius.Length;
            for (int i = 0; i <= seg; i++)
            {
                float a = i * Mathf.PI * 2f / seg; var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                for (int k = 0; k < rings; k++) { v.Add(d * radius[k]); c.Add(new Color(1f, 1f, 1f, alpha[k])); }
                if (i < seg)
                    for (int k = 0; k < rings - 1; k++)
                    {
                        int a0 = i * rings + k, a1 = a0 + 1, b0 = a0 + rings, b1 = b0 + 1;
                        t.AddRange(new[] { a0, b0, b1, a0, b1, a1 });
                    }
            }
            var m = new Mesh { name = "TeamDisc" }; m.SetVertices(v); m.SetColors(c); m.SetTriangles(t, 0); m.RecalculateBounds();
            return m;
        }

        static Mesh Dashed(int dashes, float duty, int sub)
        {
            var v = new List<Vector3>(); var c = new List<Color>(); var t = new List<int>();
            float[] rr = { 0.79f, 0.82f, 0.97f, 1.0f }; float[] aa = { 0f, 1f, 1f, 0f };
            for (int s = 0; s < dashes; s++)
            {
                float a0 = s * Mathf.PI * 2f / dashes, a1 = a0 + Mathf.PI * 2f / dashes * duty;
                int start = v.Count;
                for (int i = 0; i <= sub; i++)
                {
                    float a = Mathf.Lerp(a0, a1, i / (float)sub); var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    for (int k = 0; k < rr.Length; k++) { v.Add(d * rr[k]); c.Add(new Color(1f, 1f, 1f, aa[k])); }
                    if (i < sub)
                        for (int k = 0; k < rr.Length - 1; k++)
                        {
                            int p0 = start + i * rr.Length + k, p1 = p0 + 1, q0 = p0 + rr.Length, q1 = q0 + 1;
                            t.AddRange(new[] { p0, q0, q1, p0, q1, p1 });
                        }
                }
            }
            var m = new Mesh { name = "TeamEmptyRing" }; m.SetVertices(v); m.SetColors(c); m.SetTriangles(t, 0); m.RecalculateBounds();
            return m;
        }

        void EnsureMeshes()
        {
            float key = fillCentre * 7.1f + fillEdge * 3.3f + ringAlpha * 1.7f;
            if (discMesh && Mathf.Approximately(key, meshKey)) return;
            meshKey = key;
            if (discMesh) Destroy(discMesh);
            discMesh = Radial(new[] { 0f, 0.2f, 0.82f, 0.84f, 0.98f, 1.04f }, new[] { fillCentre, fillCentre, fillEdge, ringAlpha, ringAlpha, 0f }, 48);
            if (!dashMesh) dashMesh = Dashed(14, 0.55f, 5);
        }

        bool EnsureMaterials()
        {
            if (emptyMat) return true;
            if (Time.unscaledTime < retryMaterialsAt) return false;
            var so = FindAnyObjectByType<SelectionOverlay>();
            Material baseMat = so && so.overlayMaterial ? so.overlayMaterial : null;
            if (!baseMat)
            {
                var sh = Shader.Find("OpenZ/Overlay");
                if (!sh)
                {
                    // A scene can load its selection material after the first frame, even while frozen.
                    retryMaterialsAt = Time.unscaledTime + .25f;
                    return false;
                }
                baseMat = new Material(sh);
            }
            Material Make(string n) { var m = new Material(baseMat) { name = n, renderQueue = 3049, hideFlags = HideFlags.DontSave }; m.SetFloat(ZTestId, 4f); return m; }
            for (int i = 1; i < unitDiscs.Length; i++)
            {
                unitDiscs[i] = Make($"TeamDisc{i}");
                robotTeamDiscs[i] = Make($"TeamDiscRobot{i}");
            }
            emptyMat = Make("TeamEmptyRing"); emptyBuildingMat = Make("TeamEmptyRingBuilding");
            return true;
        }

        /// <summary>HDR colour with the gain applied in LINEAR space (SetColor linearises; FxManager.Lin).</summary>
        static Color Lin(Color c, float gain, float a) { var g = (c.linear * gain).gamma; g.a = a; return g; }

        // ------------------------------------------------------------------ per frame
        void LateUpdate()
        {
            PushGlobals();
            var g = ZGame.I;
            // This host survives scene changes, but unit ids and ground heights do not.
            var world = g ? g.World : null;
            if (ringWorld != world)
            {
                ringWorld = world;
                groundCursor = 0;
                groundY.Clear();
                radii.Clear();
                glowFootprints?.Clear();
                buildingRing.Clear();
                neutralBuildings.Clear();
                nextBuildingScan = 0f;
            }
            if (world == null) return;
            float n = NightGrade.NightK;
            bool indicator = OzMapReadabilityOptions.TeamRingsVisible(n);
            bool underglow = indicator && n > 0f && BeginUnderglow(n);
            float ringWeight = indicator && !underglow ? 1f : 0f;
            if (underglow && OzMapReadabilityOptions.TeamRings == OzMapReadabilityOptions.TeamRingMode.Always)
                ringWeight = 1f - n;
            bool teamRings = ringWeight > 0f;
            bool drawRings = (discs || teamRings) && EnsureMaterials();
            if (!drawRings && !underglow) return;
            if (drawRings) PrepareRings(g, n, ringWeight);

            var views = g.LiveViewValues;
            // The walk surface under a unit: its own drawn y, or the render ground when that sits higher.
            for (int k = 0; k < 12 && views.Count > 0; k++)
            {
                var v = views[(groundCursor + k) % views.Count];
                if (v && v.Obj != null) { var p = v.transform.position; groundY[v.Obj.Id] = g.GroundY(p.x, p.z); }
            }
            groundCursor = views.Count > 0 ? (groundCursor + 12) % views.Count : 0;

            foreach (var v in views)
            {
                if (!v || !v.isActiveAndEnabled || !v.gameObject.activeInHierarchy || v.Dying || ZodBriefing.EndingHides(v)) continue;
                var o = v.Obj;
                if (o == null || o.Destroyed || o.KillAt >= 0 || OzFogOfWar.Covers(o)) continue;
                bool robot = o.Kind == ZKind.Robot;
                if (!robot && o.Kind != ZKind.Vehicle && o.Kind != ZKind.Cannon) continue;
                var pos = v.transform.position;
                if (robot && !BoardingView.FigureAt(o, ref pos)) continue;
                if (!v.OnTower && groundY.TryGetValue(o.Id, out var gy) && gy > pos.y && gy - pos.y < 1.5f) pos.y = gy;
                if (o.IsHovercraft && OzWaterLanding.OpenWaterAt(pos, out var water)) pos.y = Mathf.Max(pos.y, water);
                OzLavaWade.Lift(ref pos, 0f);
                if (underglow) QueueUnderglow(v, pos);
                if (drawRings) DrawUnitRing(v, pos, robot, teamRings);
            }
            if (underglow) FlushUnderglow();
        }

        bool compensateRingPause;

        void PrepareRings(ZGame g, float night, float ringWeight)
        {
            EnsureMeshes();
            // Team rings render before the tactical pause grade. Offset its exposure and
            // loss of colour contrast throughout the freeze and thaw, including at time scale zero.
            float pause = ringWeight > 0f ? Mathf.SmoothStep(0f, 1f, OzTacticalPause.Amount) : 0f;
            compensateRingPause = pause > 0f;
            float exposure = Mathf.Pow(2f, -pause * OzTacticalPause.VignetteExposure);
            float saturation = Mathf.Max(.5f, 1f + pause * OzTacticalPause.VignetteSaturation * .01f);
            float unitAlpha = discs ? 1f : ringWeight;
            float botAlpha = robotAlpha * (discs && robotDiscs ? 1f : ringWeight);
            for (int i = 1; i < unitDiscs.Length; i++)
            {
                var team = (Team)i;
                float nightGain = TeamColors.Shown(team) == Team.Blue ? nightGainBlue : nightGainRed;
                float gain = Mathf.Lerp(dayGain, nightGain, night) * exposure;
                var disc = TeamColors.Disc(team);
                if (pause <= 0f)
                {
                    unitDiscs[i].SetColor(ColorId, Lin(disc, gain, unitAlpha));
                    robotTeamDiscs[i].SetColor(ColorId, Lin(disc, gain, botAlpha));
                    continue;
                }
                // Invert saturation around luminance. A shader Color property clips
                // negative channels on assignment. Pass the signed correction directly instead.
                var color = disc.linear;
                float luma = color.r * .2126f + color.g * .7152f + color.b * .0722f;
                float grey = luma * (1f - 1f / saturation);
                var tint = new Vector4((color.r / saturation + grey) * gain,
                    (color.g / saturation + grey) * gain, (color.b / saturation + grey) * gain, unitAlpha);
                (pausedUnits[i] ??= new MaterialPropertyBlock()).SetVector(ColorId, tint);
                tint.w = botAlpha;
                (pausedRobots[i] ??= new MaterialPropertyBlock()).SetVector(ColorId, tint);
            }
            float neutralGain = Mathf.Lerp(dayGain, nightGainEmpty, night);
            emptyMat.SetColor(ColorId, Lin(TeamColors.DiscEmpty, neutralGain * exposure, emptyAlpha * (discs && emptyMarkers ? 1f : ringWeight)));
            emptyBuildingMat.SetColor(ColorId, Lin(TeamColors.DiscEmpty, neutralGain, emptyAlpha * buildingEmptyAlpha));
            if (discs && emptyMarkers && emptyBuildings) DrawNeutralBuildings(g);
        }

        void DrawUnitRing(UnitView view, Vector3 position, bool robot, bool teamRings)
        {
            var owner = view.Obj.Owner;
            Material material;
            Mesh mesh;
            if (owner == Team.Neutral)
            {
                if (!teamRings && (robot || !discs || !emptyMarkers)) return;
                material = emptyMat;
                mesh = dashMesh;
            }
            else
            {
                if (robot && !robotDiscs && !teamRings) return;
                material = (robot ? robotTeamDiscs : unitDiscs)[(int)owner];
                mesh = discMesh;
            }
            float radius = Radius(view);
            position.y += teamRings ? Mathf.Max(lift, .24f) : lift;
            var tint = compensateRingPause && owner != Team.Neutral ? (robot ? pausedRobots : pausedUnits)[(int)owner] : null;
            Graphics.DrawMesh(mesh, Matrix4x4.TRS(position, Quaternion.identity, new Vector3(radius, 1f, radius)),
                material, 0, null, 0, tint, ShadowCastingMode.Off, false, null, LightProbeUsage.Off);
        }

        /// <summary>The empty marker for buildings: a dashed ring just outside every neutral factory / radar / repair station
        /// (forts are never neutral, bridges are not buildings you take). Ring size from the building's renderer bounds, once.</summary>
        void DrawNeutralBuildings(ZGame g)
        {
            if (Time.unscaledTime >= nextBuildingScan)
            {
                nextBuildingScan = Time.unscaledTime + 0.5f;
                neutralBuildings.Clear();
                foreach (var o in g.World.Objects)
                {
                    if (o.Kind != ZKind.Building || o.Owner != Team.Neutral || o.Destroyed || o.IsFort || o.IsBridge) continue;
                    if (!g.StaticViews.TryGetValue(o.Id, out var go) || !go || !go.activeInHierarchy) continue;
                    if (!buildingRing.TryGetValue(o.Id, out var ring))
                    {
                        Bounds b = default; bool any = false;
                        foreach (var rr in go.GetComponentsInChildren<Renderer>())
                        {
                            if (rr is ParticleSystemRenderer || rr is TrailRenderer || rr is LineRenderer) continue;
                            if (!any) { b = rr.bounds; any = true; } else b.Encapsulate(rr.bounds);
                        }
                        if (!any) continue;
                        var off = new Vector3(b.center.x, 0f, b.center.z) - new Vector3(go.transform.position.x, 0f, go.transform.position.z);
                        ring = (off, Mathf.Clamp(Mathf.Max(b.extents.x, b.extents.z) * buildingRadiusScale, 3f, 8f));
                        buildingRing[o.Id] = ring;
                    }
                    var p = go.transform.position + ring.off;
                    p.y = g.GroundY(p.x, p.z) + lift;                                  // buildings never move: one ground sample per scan
                    neutralBuildings.Add((o, p, ring.r));
                }
            }
            foreach (var (o, p, r) in neutralBuildings)
            {
                if (o.Owner != Team.Neutral || o.Destroyed) continue;          // flipped since the last scan
                Graphics.DrawMesh(dashMesh, Matrix4x4.TRS(p, Quaternion.identity, new Vector3(r, 1f, r)), emptyBuildingMat, 0, null, 0, null,
                                  ShadowCastingMode.Off, false, null, LightProbeUsage.Off);
            }
        }

        float Radius(UnitView v)
        {
            var o = v.Obj;
            if (o.Kind == ZKind.Robot)
                return (o.Type == "tough" ? toughRadius : robotRadius) * Mathf.Max(1f, OzHeroSquadView.Tall(o));
            if (radii.TryGetValue(o.Id, out var r)) return r;
            Bounds b = default; bool any = false;
            foreach (var rr in v.GetComponentsInChildren<Renderer>())
            {
                if (rr is ParticleSystemRenderer || rr is TrailRenderer || rr is LineRenderer) continue;
                if (!any) { b = rr.bounds; any = true; } else b.Encapsulate(rr.bounds);
            }
            float half = any ? Mathf.Max(b.extents.x, b.extents.z) : 2f;
            r = o.Kind == ZKind.Cannon ? Mathf.Clamp(half * cannonRadiusScale, 2.2f, 4.2f)   // just outside the base (check fix)
                                       : Mathf.Clamp(half * radiusScale, o.IsGeneralBike ? 1f : 1.7f, OzBigTanks.Is(o.Type) || o.IsShuttle ? 6f : 3.3f);
            radii[o.Id] = r;
            return r;
        }

        void OnValidate() { meshKey = -1f; radii.Clear(); glowFootprints?.Clear(); buildingRing.Clear(); nextBuildingScan = 0f; }
    }
}
