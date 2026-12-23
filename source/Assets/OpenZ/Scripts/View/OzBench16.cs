#if !OZ_RELEASE
                                                                                                                                         
                                                                                                                       
                                                                                                                                
                                                                                                                                 
                                                                                                                                      
                                                                                                                                       
                                                                                                                                      
                                                                                                                                    
                                                                                                                                      
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using OpenZ.Sim;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace OpenZ
{
    [DefaultExecutionOrder(-50)]
    public sealed class OzBench16 : MonoBehaviour
    {
        public static bool Running { get; private set; }
        public const float TodDay = 0.10f, TodNight = 0.65f;
        static OzBench16 I;
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        float warmMin = 10f, stationS = 20f, settleS = 4f, fast = 4f; string outPath, shotDir;
        readonly StringBuilder res = new StringBuilder(4096);
        RtsCamera rts; DayNight dn; Vector3 home, holdFocus; float holdTod = -1f; bool hold;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (I || Application.isEditor || !GameBoot.DevArg("-ozbench16")) return;
            var go = new GameObject("OZ_Bench16"); DontDestroyOnLoad(go); I = go.AddComponent<OzBench16>();
        }

        /// <summary>Editor Play only (the profile, Editor/OzBench16Profile.cs): the bench's war without its stations: forts kept standing and
        /// each team topped up to perTeam units. Start the level with both sides on the computer first (PlayerPrefs oz_botmatch 1).</summary>
        public static string EditorWar(int perTeam)
        {
            if (!Application.isEditor || !Application.isPlaying) return "editor Play only";
            if (I) return "already running";
            var go = new GameObject("OZ_Bench16"); DontDestroyOnLoad(go); editorWar = true; I = go.AddComponent<OzBench16>();
            I.armyPerTeam = perTeam; I.keepForts = true;
            return "editor war on: " + perTeam + " units a team, forts kept standing";
        }
        static bool editorWar;

        static string ArgVal(string a)
        {
            var v = Environment.GetCommandLineArgs();
            for (int i = 0; i < v.Length - 1; i++) if (v[i].Equals(a, StringComparison.OrdinalIgnoreCase)) return v[i + 1];
            return null;
        }
        static float ArgF(string a, float def, float lo, float hi)
        {
            var s = ArgVal(a);
            return s != null && float.TryParse(s, NumberStyles.Float, Inv, out var f) ? Mathf.Clamp(f, lo, hi) : def;
        }

        /// <summary>ZGame.Awake, test player only: -ozbench16diff EASY|MEDIUM|HARD gives the match of this run that difficulty (both
        /// computers), whatever the player saved. Nothing is saved. Without the argument, or without -ozbench16: the saved one as always.</summary>
        public static void StartDifficulty(ref GameDifficulty gd, ref ZBotDifficulty bot)
        {
            #if UNITY_EDITOR
            if (ProofDifficulty.HasValue)
            {
                gd=ProofDifficulty.Value;
                ProofDifficulty=null;
                bot=OpenZDifficulty.Bot(gd);
                return;
            }
#endif
            if (Application.isEditor || !GameBoot.DevArg("-ozbench16")) return;
            var s = ArgVal("-ozbench16diff"); if (string.IsNullOrEmpty(s)) return;
            GameDifficulty d;
            switch (s.ToUpperInvariant()) { case "EASY": d = GameDifficulty.Easy; break; case "MEDIUM": d = GameDifficulty.Medium; break; case "HARD": d = GameDifficulty.Hard; break; case "2026": case "2026AI": case "AI2026": d = GameDifficulty.Ai2026; break; default: return; }                                               
            gd = d; bot = OpenZDifficulty.Bot(d);
            Debug.Log("[OpenZ Bench16] -ozbench16diff: this match runs on " + s.ToUpperInvariant() + " (nothing saved)");
        }

        #if UNITY_EDITOR
        public static GameDifficulty? ProofDifficulty;
#endif
        void Awake()
        {
            warmMin = ArgF("-ozbench16", 10f, 0.5f, 60f);
            stationS = ArgF("-ozbench16station", 20f, 5f, 120f);
            fast = ArgF("-ozbench16fast", 4f, 1f, 4f);
            outPath = ArgVal("-ozbench16out");
            if (string.IsNullOrEmpty(outPath)) outPath = Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? ".", "ozbench16_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".txt");
            shotDir = Path.Combine(Path.GetDirectoryName(outPath) ?? ".", Path.GetFileNameWithoutExtension(outPath) + "_shots");
            if (!editorWar) try { Directory.CreateDirectory(Path.GetDirectoryName(outPath)); Directory.CreateDirectory(shotDir); } catch (Exception e) { Debug.LogWarning("[OpenZ Bench16] folder: " + e.Message); }
            Running = true; OzGrowth.ProveLists = true; OzFarUnits.BenchLog = true;
            keepForts = !GameBoot.DevArg("-ozbench16fortsfall");
            armyPerTeam = Mathf.RoundToInt(ArgF("-ozbench16army", 0f, 0f, 300f));
        }

        void OnDestroy() { if (I == this) { I = null; Running = false; } }

        void Line(string s) { res.AppendLine(s); Debug.Log("[OpenZ Bench16] " + s); try { File.WriteAllText(outPath, res.ToString()); } catch { } }
        static string F(double v, string f = "0.0") => v.ToString(f, Inv);

        // ------------------------------------------------------------------ per frame: the held view and the measure
        bool measuring; readonly List<float> dts = new List<float>(8192); double mainSum, gpuSum; int timed; bool cappedSeen;
        float holdHeight, holdYaw; bool holdCam;
        bool panning, pointerHold, cooling; Vector3 panCentre; float panT; long hovTicks0; int hovFrames0;
        /// <summary>A rest for the graphics card: the game paused (no rule tick, so the stations keep their game times) at 15 frames a
        /// second for s seconds, then the limit off again. On this laptop three uncapped stations in a row reach the probe's 83 C hold.</summary>
        IEnumerator Cool(ZGame g, float s)
        {
            bool was = g.paused; g.paused = true; cooling = true;
            float t = 0f; while (t < s) { t += Time.unscaledDeltaTime; yield return null; }
            cooling = false; Application.targetFrameRate = -1; g.paused = was;
        }
        public const float PanRadiusM = 15f, PanSpeed = 12f;
        // ------------------------------------------------------------------ the forts stay standing (the war goes on to the stations)
        // A computer-against-computer match on level 17 ends after 4 to 5 game minutes (EASY 228 s, HARD 316 s): too early for a late-match
        // measure. While the bench runs, every fort part is put back to full health after every rule tick (ZWorld.AfterTickHook, chained
        // behind the fingerprint hook), so no fort falls and both computers keep building and attacking. The same on the off and the on
        // side of a run (a fixed rule of the bench at every tick), so the two matches stay tick for tick the same. -ozbench16fortsfall = off.
        // A fort also falls when an enemy unit walks into it (the rules' ENTER FORT order): after every tick a unit that holds that order
        // gets, through the rules' own order calls (stop, then one waypoint), an attack-move to that fort instead. It fights at the fort
        // and never enters it.
        bool keepForts = true; Action<ZWorld> fortHook, prevHook; long fortHeals, fortOrders;
        readonly ZWaypoint[] oneWp = new ZWaypoint[1];
        void FortTick(ZWorld w)
        {
            prevHook?.Invoke(w);
            var os = w.Objects;
            for (int i = 0; i < os.Count; i++)
            {
                var o = os[i]; if (o == null || o.Destroyed) continue;
                if (o.IsFort) { if (o.Health < o.MaxHealth) { o.Health = o.MaxHealth; fortHeals++; } continue; }
                if (!o.IsUnit || o.Waypoints.Count == 0) continue;
                int at = -1;
                for (int k = 0; k < o.Waypoints.Count; k++) if (o.Waypoints[k].mode == WpMode.EnterFort) { at = k; break; }
                if (at < 0) continue;
                var wp = o.Waypoints[at]; var f = w.Get(wp.refId);
                oneWp[0] = new ZWaypoint { mode = WpMode.Move, refId = -1, x = f != null ? f.CenterX : wp.x, y = f != null ? f.CenterY : wp.y, attackTo = true };
                w.SendStop(o.Owner, o); w.SendWaypoints(o.Owner, o, oneWp); fortOrders++;
            }
            // and whoever still reaches an enemy fort (within FortDeathPx of a fort part's middle) dies there, by the rules' own death
            // path: nobody ever walks in. The rules' game-end check is off for the bench (ZWorld.NoGameEnd, the playground's flag).
            w.NoGameEnd = true;
            forts.Clear();
            for (int i = 0; i < os.Count; i++) { var o = os[i]; if (o != null && !o.Destroyed && o.IsFort) forts.Add(o); }
            for (int i = 0; i < os.Count; i++)
            {
                var o = os[i];
                if (o == null || o.Destroyed || o.KillAt >= 0 || o.Owner == Team.Neutral || (o.Kind != ZKind.Robot && o.Kind != ZKind.Vehicle)) continue;
                for (int k = 0; k < forts.Count; k++)
                {
                    var f = forts[k]; if (f.Owner == o.Owner) continue;
                    int dx = o.CenterX - f.CenterX, dy = o.CenterY - f.CenterY;
                    if (dx > -FortDeathPx && dx < FortDeathPx && dy > -FortDeathPx && dy < FortDeathPx) { o.DamageHealth(o.Health + 1); w.UpdateObjectHealth(o, -1); fortDeaths++; break; }
                }
            }
            ArmyTick(w);
        }
        // ------------------------------------------------------------------ the army mode (-ozbench16army N): the coming 4-player scale
        // Today a team holds 70 units at most; four seats will hold about 280. With -ozbench16army 140 each of the two teams is kept
        // topped up to 140 units: every half second of game time one robot squad or vehicle is made by the rules' own calls on a free
        // tile 12 tiles from its fort (the computer commands it like any other unit of its side). At fixed ticks, the same on the off
        // and the on side of a run. The views are made on the next frame (as the game's own unit drops do).
        int armyPerTeam; int armyTick, armyKind; long armySpawned;
        readonly List<ZObject> armyNew = new List<ZObject>(64);
        static readonly string[] ArmyRobots = { "grunt", "psycho", "tough", "pyro" }, ArmyVehicles = { "jeep", "light", "medium" };
        static readonly int[] ArmyDx = { 12, 9, 0, -9, -12, -9, 0, 9 }, ArmyDy = { 0, 9, 12, 9, 0, -9, -12, -9 };
        void ArmyTick(ZWorld w)
        {
            if (armyPerTeam <= 0 || (++armyTick % 50) != 0) return;
            for (int t = 0; t < 2; t++)
            {
                var team = t == 0 ? Team.Red : Team.Blue;
                if (w.UnitCount(team) >= armyPerTeam) continue;
                ZObject fort = null; for (int k = 0; k < forts.Count; k++) if (forts[k].Owner == team) { fort = forts[k]; break; }
                if (fort == null) continue;
                int n = armyKind++; bool robot = (n % 3) != 2;
                string type = robot ? ArmyRobots[(n / 3) % ArmyRobots.Length] : ArmyVehicles[(n / 3) % ArmyVehicles.Length];
                int dir = n % 8, cx = (fort.CenterX >> 4) + ArmyDx[dir], cy = (fort.CenterY >> 4) + ArmyDy[dir];
                if (!OzCheatSpawner.FreeTile(w, cx, cy, robot ? 1 : 2, robot, out int tx, out int ty)) continue;
                var o = robot ? w.CreateRobotGroup(type, tx * 16, ty * 16, team) : w.CreateObject("vehicle", type, tx * 16, ty * 16, team);
                if (o != null) { armyNew.Add(o); armySpawned++; }
            }
        }
        public const int FortDeathPx = 144;                                                             // 9 tiles
        readonly List<ZObject> forts = new List<ZObject>(8); long fortDeaths;

        void Update()
        {
            if (keepForts && ZGame.I && ZGame.I.World != null && (fortHook == null || !ReferenceEquals(ZWorld.AfterTickHook, fortHook)))
            {   // the level start sets the hook again (the fingerprint's or none): ours goes behind it once more
                if (fortHook == null) fortHook = FortTick;
                prevHook = ZWorld.AfterTickHook; ZWorld.AfterTickHook = fortHook;
            }
            if (armyNew.Count > 0 && ZGame.I)
            {
                for (int i = 0; i < armyNew.Count; i++) { var o = armyNew[i]; if (o == null || o.Destroyed) continue; ZGame.I.SpawnUnitView(o); for (int k = 0; k < o.Minions.Count; k++) ZGame.I.SpawnUnitView(o.Minions[k]); }
                armyNew.Clear();
            }
            if (panning)
            {   // the view scrolls round the fight (a circle, 12 m/s) with the pointer held at the middle of the window: the hover pass at work
                panT += Time.unscaledDeltaTime; float a = panT * PanSpeed / PanRadiusM;
                holdFocus = panCentre + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * PanRadiusM;
            }
            if (pointerHold) { var m = Mouse.current; if (m != null) InputState.Change(m.position, new Vector2(Screen.width * 0.5f, Screen.height * 0.5f)); }
            if (cooling) Application.targetFrameRate = 15;
            if (hold && rts) { rts.follow = null; rts.focus = holdFocus; if (holdCam) { rts.SetHeightImmediate(holdHeight); rts.yaw = holdYaw; } }   // height and turn too: a real mouse wheel or key must not change the view of a run
            if (holdTod >= 0f && dn) dn.timeOfDay = holdTod;
            if (!measuring) return;
            dts.Add(Time.unscaledDeltaTime * 1000f);
            OzFrameTimes.Sample();
            if (OzFrameTimes.Have) { mainSum += OzFrameTimes.Main; gpuSum += OzFrameTimes.Gpu; timed++; }
            if (Application.targetFrameRate > 0 || QualitySettings.vSyncCount > 0) cappedSeen = true;
        }

        static int Alive(ZWorld w)
        {
            int n = 0;
            foreach (var o in w.Objects) if (o != null && !o.Destroyed && (o.Kind == ZKind.Robot || o.Kind == ZKind.Vehicle || o.Kind == ZKind.Cannon)) n++;
            return n;
        }

        void MinuteLine(ZGame g, string label)
        {
            Line($"MINUTE {label} | game time {F(g.World.Time, "0")} s | units alive {Alive(g.World)} | unit views {g.Views.Count} | live views {g.LiveViewValues.Count} | heap {F(GC.GetTotalMemory(false) / 1048576.0, "0")} MB | {OzGrowth.Status(g)} | {OzFarUnits.Report()}");
        }

        /// <summary>The fight: the middle of the units that have a living target (at least 6), else the middle of all moving units.</summary>
        static Vector3 FightPoint(ZGame g, out int fighters)
        {
            Vector3 a = Vector3.zero, b = Vector3.zero; int na = 0, nb = 0;
            foreach (var o in g.World.Objects)
            {
                if (o == null || o.Destroyed || (o.Kind != ZKind.Robot && o.Kind != ZKind.Vehicle)) continue;
                var p = ZGame.PxToWorld(o.CenterX, o.CenterY);
                b += p; nb++;
                if (o.AttackObject != null && !o.AttackObject.Destroyed) { a += p; na++; }
            }
            fighters = na;
            return na >= 6 ? a / na : nb > 0 ? b / nb : Vector3.zero;
        }

        // ------------------------------------------------------------------ the run
        IEnumerator Start()
        {
            if (editorWar) yield break;                                                                 // the profile's war: no stations, no quit
            float w = 0f;
            while ((!ZGame.I || ZGame.I.World == null) && w < 180f) { w += Time.unscaledDeltaTime; yield return null; }
            var g = ZGame.I;
            if (!g || g.World == null) { Line("FAIL: no game after 180 s"); Application.Quit(); yield break; }
            if (!OzPerfProbe.I) OzPerfProbe.Begin("-ozbench16");                                          // lifts the frame cap, keeps the heat hold
            w = 0f;
            while (w < 90f)
            {
                var c = Camera.main; rts = c ? c.GetComponent<RtsCamera>() : null;
                if (rts && rts.isActiveAndEnabled && g.World.Time > 3.0) break;
                w += Time.unscaledDeltaTime; yield return null;
            }
            if (!rts) { Line("FAIL: no RTS camera after 90 s"); Application.Quit(); yield break; }
            home = rts.focus; dn = FindFirstObjectByType<DayNight>();
            holdHeight = rts.height; holdYaw = rts.yaw; holdCam = true;
            Line($"start: level {g.level}, seed {g.seed}, {Screen.width}x{Screen.height}, graphics {OzQuality.Name}, warm {F(warmMin)} game min at x{F(fast)}, stations {F(stationS, "0")} s, army {armyPerTeam} a team; " +
                 $"switches: growth {(OzGrowth.On ? "on" : "OFF")}, far units {(OzFarUnits.On ? "on" : "OFF")}, exp2 warm {(OzExp2Warm.On ? "on" : "OFF")}, hover {(PlayerInput.OzHoverThrottleOn ? "on" : "OFF")}, mirror skip {(OzWaterMirror.SkipUnseen ? "on" : "OFF")}, view loops {(OzViewLoops.SepGrid ? "on" : "OFF")}, belt and hose {(BS01KitCable.OzFast ? "on" : "OFF")}, unseen dress {(OzFarUnits.UnseenPose ? "on" : "OFF")}; exp2 built ahead {F(OzExp2Warm.LastMs)} ms at level frame {OzExp2Warm.LastFrame}; home {F(home.x, "0")},{F(home.z, "0")}");

            // the match up to game minute N, the view held at home
            holdFocus = home; hold = true;
            double until = warmMin * 60.0; int minute = 0;
            while (g && g.World != null && g.World.Time < until && !g.World.GameOver)
            {
                g.gameSpeed = g.World.Time < until - 5.0 ? fast : 1f;
                if (Application.targetFrameRate < 0 || Application.targetFrameRate > 60) Application.targetFrameRate = 60;   // the lead-in is not measured: 60 a second keeps the graphics card cool for the stations
                int m = (int)(g.World.Time / 60.0);
                if (m > minute) { minute = m; MinuteLine(g, m.ToString(Inv)); }
                yield return null;
            }
            if (!g || g.World == null) { Line("FAIL: the game went away"); Application.Quit(); yield break; }
            g.gameSpeed = 1f;
            if (Application.targetFrameRate == 60) Application.targetFrameRate = -1;                      // the stations run with the limit off (the probe's heat hold stays in charge)
            if (g.World.GameOver) { Line($"FAIL: the match ended at game time {F(g.World.Time, "0")} s, before the stations (choose a shorter warm time or another level)"); Application.Quit(); yield break; }
            MinuteLine(g, "at stations");

            var battle = FightPoint(g, out int fighters);
            Line($"fight point {F(battle.x, "0")},{F(battle.z, "0")} ({fighters} units with a target) at game time {F(g.World.Time)} s");
            pointerHold = true;
            yield return Cool(g, 40f);
            yield return Station(g, "HOME day", home, TodDay, false);
            yield return Station(g, "BATTLE day", battle, TodDay, true);
            panCentre = battle; panT = 0f; panning = true;
            yield return Station(g, "PAN day", battle, TodDay, false);
            panning = false;
            holdTod = TodNight;
            yield return Cool(g, 40f);
            yield return Station(g, "BATTLE night", battle, TodNight, false);
            yield return Station(g, "HOME night", home, TodNight, true);
            MinuteLine(g, "end");
            Line($"forts kept standing by the bench: {(keepForts ? "yes" : "no")}, fort parts put back to full health {fortHeals} times, ENTER FORT orders turned into an attack-move {fortOrders} times, units that reached an enemy fort and died there {fortDeaths}; army mode {(armyPerTeam > 0 ? armyPerTeam + " a team, squads and vehicles made " + armySpawned : "off")}");
            Line($"spacing grid frames {OzViewLoops.SepGridFrames}; belt and hose {(BS01KitCable.OzFast ? "on" : "OFF")}, rebuilds skipped {BS01KitCable.OzSkipped}; unseen dress {(OzFarUnits.UnseenPose ? "on" : "OFF")}, unseen now {OzFarUnits.UnseenNow}; unseen body {(OzFarUnits.UnseenBody ? "on" : "OFF")}, bodies resting now {OzFarUnits.BodyOffNow}, rests since the start {OzFarUnits.BodyOffs}");
            Line($"counters: hover picks skipped {PlayerInput.OzHoverSkipped}, buildings skipped {PlayerInput.HoverBuildingsSkipped}, outline hits {PlayerInput.OutlineHits} / misses {PlayerInput.OutlineMisses}; mirror pictures skipped {OzWaterMirror.Skips}; {OzGrowth.Status(g)}; {OzFarUnits.Report()}");
            Line("DONE");
            yield return null;
            Application.Quit();
        }

        IEnumerator Station(ZGame g, string name, Vector3 at, float tod, bool jump)
        {
            holdFocus = at; holdTod = tod; hold = true;
            if (rts) { rts.follow = null; rts.focus = at; }
            OzPerfProbe.Mark(name);
            if (jump) yield return JumpCheck(g, name);
            float t; double hovMs = 0.0;
            for (int attempt = 0; attempt < 3; attempt++)
            {
                if (Application.targetFrameRate > 0 || QualitySettings.vSyncCount > 0) yield return Cool(g, 30f);   // a heat hold is on: a rest with the game paused
                t = 0f; while (t < settleS) { t += Time.unscaledDeltaTime; yield return null; }
                dts.Clear(); mainSum = gpuSum = 0.0; timed = 0; cappedSeen = false; hovTicks0 = PlayerInput.OzHoverTicks; hovFrames0 = PlayerInput.OzHoverFrames; measuring = true;
                t = 0f; while (t < stationS) { t += Time.unscaledDeltaTime; yield return null; }
                measuring = false;
                hovMs = (PlayerInput.OzHoverTicks - hovTicks0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency / Math.Max(1, PlayerInput.OzHoverFrames - hovFrames0);
                if (!cappedSeen) break;
                Line(name + ": a frame cap was on in this window (heat hold): 30 s of rest with the game paused, then measured again");
                yield return Cool(g, 30f);
            }
            int n = dts.Count; if (n == 0) { Line("STATION " + name + " | no frames"); yield break; }
            double sum = 0.0; for (int i = 0; i < n; i++) sum += dts[i];
            dts.Sort();
            double avgMs = sum / n, p99 = dts[Mathf.Clamp(Mathf.CeilToInt(n * 0.99f) - 1, 0, n - 1)], worst = dts[n - 1];
            Line($"STATION {name} | fps {F(1000.0 / avgMs)} | 1 % low {F(1000.0 / p99)} | frame {F(avgMs)} ms | main {F(timed > 0 ? mainSum / timed : 0)} ms | gpu {F(timed > 0 ? gpuSum / timed : 0)} ms | hover {F(hovMs, "0.000")} ms | worst frame {F(worst, "0")} ms | frames {n} | " +
                 $"units alive {Alive(g.World)} | unit views {g.Views.Count} | live views {g.LiveViewValues.Count} | far {OzFarUnits.FarNow} of {OzFarUnits.ViewsNow} ({OzFarUnits.LastWhy}) | game time {F(g.World.Time, "0")} s{(cappedSeen ? " | CAPPED (not an uncapped number)" : "")}");
        }

        // ------------------------------------------------------------------ the jump: pictures and the pop count
        readonly Dictionary<int, Vector3> prev = new Dictionary<int, Vector3>(256);
        readonly Plane[] planes = new Plane[6];
        IEnumerator JumpCheck(ZGame g, string name)
        {
            prev.Clear();
            int pairs = 0, pops = 0, inPic = 0; float worstOver = 0f, lagMax = 0f; string worstWho = "";
            string tag = name.Replace(' ', '_');
            for (int f = 0; f < 8; f++)
            {
                yield return new WaitForEndOfFrame();
                var cam = Camera.main; if (!cam) continue;
                if (f < 4)
                {
                    var tex = ScreenCapture.CaptureScreenshotAsTexture();
                    try { File.WriteAllBytes(Path.Combine(shotDir, tag + "_f" + f + ".jpg"), tex.EncodeToJPG(92)); } catch { } finally { Destroy(tex); }
                }
                GeometryUtility.CalculateFrustumPlanes(cam, planes);
                float dt = Time.deltaTime; int seen = 0;
                foreach (var v in g.LiveViewValues)
                {
                    if (!v || v.Obj == null || v.Dying) continue;
                    var p = v.transform.position;
                    bool inside = GeometryUtility.TestPlanesAABB(planes, new Bounds(p + Vector3.up * 1.5f, new Vector3(4f, 3f, 4f)));
                    if (!inside) { prev.Remove(v.Obj.Id); continue; }
                    seen++;
                    var o = v.Obj;
                    if (f == 1) { var sp = ZGame.PxToWorld(o.CenterX, o.CenterY); float lag = new Vector2(p.x - sp.x, p.z - sp.z).magnitude; if (lag > lagMax) lagMax = lag; }
                    if (f >= 2 && prev.TryGetValue(o.Id, out var q))
                    {   // from the 2nd picture after the jump on: a unit that was placed late would step more than its speed allows
                        pairs++;
                        float sim = Mathf.Sqrt(o.Dx * o.Dx + o.Dy * o.Dy) / 8f;
                        float bound = (Mathf.Max(o.MoveSpeed / 8f, sim) * Mathf.Max(0.25f, g.gameSpeed) * 1.5f + 2.2f) * dt + 0.02f;
                        var d = p - q; d.y = 0f; float over = d.magnitude - bound;
                        if (over > 0f) { pops++; if (over > worstOver) { worstOver = over; worstWho = o.Type + " #" + o.Id + (v.ozFar ? " far" : ""); } }
                    }
                    prev[o.Id] = p;
                }
                if (f == 1) inPic = seen;
            }
            Line($"JUMP to {name} | units in the picture {inPic} | frame pairs checked {pairs} | pops {pops}{(pops > 0 ? " (worst " + F(worstOver, "0.00") + " m over, " + worstWho + ")" : "")} | largest view-to-rules distance on the first picture {F(lagMax, "0.00")} m | pictures {tag}_f0..f3.jpg");
        }
    }
}
#endif
