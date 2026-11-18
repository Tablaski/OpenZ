#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Text;
using OpenZ.Sim;
using UnityEngine;

namespace OpenZ
{
    /// <summary>
    /// 1.6 kit ue16_arctic_backdrop: the Play check (editor only; menu OpenZ/V1.6/Unit Editor: Arctic Check, the Unit editor open in Play).
    /// Rows, at the normal RTS camera (zoom 62, panels hidden), dense frames (every 2nd rendered frame) per row into folder/&lt;row&gt;/:
    ///   S  the counted lines on paper (OzUeArctic.SelfCheck: thirteen names, saved style kept, Arctic is light, the dust answers, the
    ///      settings, the assets);
    ///   A  Arctic chosen: the snow floor stands (level 10's shader), the code-drawn floor is not drawn, the trail picture lies over the field;
    ///   T  a Bizon drives 10 tiles, turns and drives back: trench strips written into the picture, TrackMarks' ribbons hidden, snow dust
    ///      in level 10's colour; then a grunt walks 6 tiles: footprints written;
    ///   B  a blast on the floor (the levels' event + the scorch): a hollow pressed, a snow mark laid in the place of the burn decal;
    ///      scorches that are not blasts: the mark only, no hollow (kit ue16_arctic_backdrop_fix1);
    ///   C  SNOW COVER packed, then off (flat snow, the ribbons drawn, the trail picture kept), then deep again with every trail still there
    ///      (kit ue16_arctic_backdrop_fix1); the choice is in the settings store;
    ///   V  SNOW ON VEHICLES full: the parked Bizon wears its cap; off: none;
    ///   F  SNOWFALL on: level 10's flakes shown; off again;
    ///   N  NIGHT and back to DAY (frames: the snow under the moon, the lamps on it; kit ue16_arctic_backdrop_fix1: the moon and the ambient
    ///      as on level 10, their numbers in the row, the sun and the ambient exactly back by day);
    ///   R  kit ue16_arctic_floor_relief: the floor's roads, packed patches and drifts; every view AFTER (relief on) then BEFORE (switch
    ///      OzUeArctic.Relief off = the floor as before): day zoom 62, day widest zoom, day zoom 30 with a Bizon's trail from the deep
    ///      snow over a patch and the road, night zoom 62 (folders R_*_after_relief_on / R_*_before_relief_off);
    ///   L  FLOOR LINES on this floor: off by default, on = the grid layer, the other floors' own choice untouched;
    ///   W  another floor: the snow floor gone, the code-drawn floor back, the trail picture gone and level 10's rectangle put back.
    /// Every setting, the floor in use and DAY are put back at the end. Report: folder/play_report.md.
    /// </summary>
    public class OzUeArcticCheck : MonoBehaviour
    {
        public const string Tag = "[OpenZ V1.6 UE Arctic]";
        public static string Folder = "";
        public static bool Running { get; private set; }

        ZGame G; ZWorld W; RtsCamera rts; PlayerInput input;
        readonly StringBuilder md = new StringBuilder();
        int pass, fail; int capUntilFrame = -1; string capDir;

        public static void Begin(string folder)
        {
            if (Running || !ZGame.I || ZGame.I.World == null || !OzUnitEditor.Active) { Debug.LogWarning(Tag + " open the Unit editor in Play first"); return; }
            Running = true; Folder = folder; ZGame.I.gameObject.AddComponent<OzUeArcticCheck>();
        }

        void Start() { StartCoroutine(Run()); StartCoroutine(Capture()); }
        void OnDestroy() { Running = false; }

        IEnumerator Capture()
        {
            var eof = new WaitForEndOfFrame();
            while (true)
            {
                yield return eof;
                if (capDir == null || Time.frameCount > capUntilFrame) { capDir = null; continue; }
                if (Time.frameCount % 2 != 0) continue;
                var tex = ScreenCapture.CaptureScreenshotAsTexture(); if (!tex) continue;
                var raw = tex.GetRawTextureData(); int w = tex.width, h = tex.height; var fmt = tex.graphicsFormat;
                string path = Path.Combine(capDir, $"f{Time.frameCount:000000}_{Time.time:0000.000}s.jpg");
                Destroy(tex);
                System.Threading.Tasks.Task.Run(() => { File.WriteAllBytes(path, ImageConversion.EncodeArrayToJPG(raw, fmt, (uint)w, (uint)h, 0, 92)); });
            }
        }

        void Frames(string row, float seconds) { capDir = Path.Combine(Folder, row); Directory.CreateDirectory(capDir); capUntilFrame = Time.frameCount + Mathf.CeilToInt(seconds * 60f); }

        IEnumerator Run()
        {
            G = ZGame.I; W = G.World; rts = FindFirstObjectByType<RtsCamera>(); input = OzUnitEditor.I.Input;
            Directory.CreateDirectory(Folder);
            int style0 = OzUeBackdrop.Style, cover0 = OzUeArctic.Cover, caps0 = OzUeArctic.Caps; bool fall0 = OzUeArctic.Snowfall;
            md.AppendLine($"# Unit editor Arctic floor Play check ({System.DateTime.Now:yyyy-MM-dd HH:mm}), Game view {Screen.width} x {Screen.height}").AppendLine();
            md.AppendLine($"kit switch {(OzUeArctic.On ? "on" : "OFF")}; tracks option {PlayerPrefs.GetInt("oz_tracks", 1)}, dust option {PlayerPrefs.GetInt("oz_dusttrails", 1)}; TrackMarks {(TrackMarks.I ? "made" : "MISSING")}, DustTrails {(DustTrails.I ? "made" : "MISSING")}").AppendLine();
            if (rts) rts.ZoomTo(62f);
            OzUnitEditor.SetPanelsHidden(true);
            var me = G.player;

            // ---- S
            var sl = new StringBuilder(); int sf = OzUeArctic.SelfCheck(sl);
            Row("S counted lines", sf == 0, sl.ToString().Replace("\n", " ").Replace("\r", "").Trim());

            // ---- A: the floor
            OzUeArctic.SetCover(OzUeArctic.CoverDeep); OzUeArctic.SetCaps(OzUeArctic.CapsGrow); OzUeArctic.SetSnowfall(false);
            OzUeBackdrop.SetStyle(OzUeArctic.Style);
            for (int i = 0; i < 6; i++) yield return null;
            var quad = GameObject.Find("UE_Floor"); var qr = quad ? quad.GetComponent<MeshRenderer>() : null;
            var floor = GameObject.Find("UE_ArcticFloor");
            var fr = floor ? floor.GetComponentInChildren<MeshRenderer>() : null;
            var frame = OzL10Trails.FrameNow;
            Row("A floor", OzUeArctic.Snow && OzUeBackdrop.ArcticSnow && OzUeArcticFloor.Shown && floor && floor.activeSelf && fr && fr.sharedMaterial && fr.sharedMaterial.shader.name == OzUeArcticFloor.SnowShader
                           && qr && !qr.enabled && OzUeBackdrop.LightFloor && OzUeHooks.DarkMarks && OzUeDust.KindNow == OzUeDust.ArcticKind,
                $"Arctic chosen: {OzUeArcticFloor.Status()}; floor shader {(fr && fr.sharedMaterial ? fr.sharedMaterial.shader.name : "none")}, pieces {(floor ? floor.transform.childCount : 0)}; code-drawn floor drawn {(qr ? qr.enabled.ToString() : "no quad")}; light floor {OzUeBackdrop.LightFloor}, dark marks {OzUeHooks.DarkMarks}, floor kind {OzUeDust.KindNow}");
            Row("A trail picture", OzL10Trails.Live && OzL10Trails.HideRibbons && frame == new Vector4(OzUeArcticFloor.X0, OzUeArcticFloor.Z0, OzUeArcticFloor.W, OzUeArcticFloor.D)
                                   && Shader.GetGlobalVector("_OzL10TrailTx").z > 0.5f,
                $"{OzL10Trails.Status()}; its rectangle {frame} (want {OzUeArcticFloor.X0:0}, {OzUeArcticFloor.Z0:0}, {OzUeArcticFloor.W:0}, {OzUeArcticFloor.D:0}); TrackMarks' ribbons hidden {OzL10Trails.HideRibbons}");
            Frames("A_arctic_day_empty", 1f); yield return new WaitForSeconds(1.2f);

            // ---- T: trails
            ZObject bizon = null;
            if (Area(out int ox, out int oy))
            {
                int sx = ox + 4 * 16, sy = oy + 5 * 16;
                bizon = Make("vehicle", OzBigTanks.Bizon, sx, sy, me); yield return new WaitForSeconds(1.5f);
                Fly(sx + 5 * 16, sy); Deselect(); yield return new WaitForSeconds(1f);
                int s0 = OzL10Trails.Strips, q0 = TrackMarks.I ? TrackMarks.I.QuadsWritten : 0, p0 = OzLevelDust.Puffs + OzLevelDust.BigTankPuffs, live = 0;
                Frames("T_bizon_drive", 6f);
                W.SendWaypoints(bizon.Owner, bizon, new[] { ZWaypoint.Move(sx + 10 * 16, sy) });
                float until = Time.time + 10f; while (Time.time < until && bizon.Waypoints.Count > 0) { if (DustTrails.I) live = Mathf.Max(live, DustTrails.I.Live); yield return null; }
                Frames("T_bizon_turn_back", 6f);
                W.SendWaypoints(bizon.Owner, bizon, new[] { ZWaypoint.Move(sx + 2 * 16, sy + 3 * 16) });
                until = Time.time + 12f; while (Time.time < until && bizon.Waypoints.Count > 0) { if (DustTrails.I) live = Mathf.Max(live, DustTrails.I.Live); yield return null; }
                int strips = OzL10Trails.Strips - s0, quads = (TrackMarks.I ? TrackMarks.I.QuadsWritten : 0) - q0, puffs = OzLevelDust.Puffs + OzLevelDust.BigTankPuffs - p0;
                Row("T Bizon trail", strips > 40 && quads > 40 && puffs >= 20 && ((Color32)OzUeDust.Colour).Equals((Color32)OzWinter.FallbackDust),
                    $"trench strips into the trail picture {strips} (want > 40), print quads {quads} (want > 40), snow dust puffs on the lit wake channel {puffs} (want >= 20; in the air at most {live}); dust colour {(Color32)OzUeDust.Colour} (level 10's {OzWinter.FallbackDust})");

                var grunt = Make("robot", "grunt", sx, sy + 6 * 16, me); yield return new WaitForSeconds(1.2f);
                int f0 = OzL10Trails.Feet;
                Frames("T_robot_walk", 6f);
                if (grunt != null) W.SendWaypoints(grunt.Owner, grunt, new[] { ZWaypoint.Move(sx + 6 * 16, sy + 6 * 16) });
                until = Time.time + 10f; while (Time.time < until && grunt != null && grunt.Waypoints.Count > 0) yield return null;
                Row("T robot steps", OzL10Trails.Feet - f0 >= 6, $"footprints into the trail picture {OzL10Trails.Feet - f0} (want >= 6); snow steps sound in the list {AudioDirector.Has(OzL10Life.StepSnow)}");
                Frames("T_trails_left", 1f); yield return new WaitForSeconds(1.2f);

                // ---- B: a blast on the floor
                var at = ZGame.PxToWorld(sx + 4 * 16, sy - 3 * 16); at.y = 0f;
                int h0 = OzUeArctic.Hollows, m0 = OzUeArctic.Marks, d0 = OzL10Dents.Count;
                Frames("B_blast", 3f);
                var fx = OpenZFxPlayer.I;
                FxManager.RaiseExploded(at, 1f);                                                              // a blast, as the levels raise it: level 10's hollow
                if (fx) { fx.Dust(at, 1f); fx.Scorch(at, 1f, 1); }                                             // its scorch: the mark, no second hollow
                yield return new WaitForSeconds(0.6f);
                // kit ue16_arctic_backdrop_fix1 (code review): a scorch that is NOT a blast (a burning hull's stain, a laser miss) leaves the
                // mark only, as on level 10: no hollow
                if (fx) { fx.Scorch(at + new Vector3(-6f, 0f, 0f), 0.28f, 1); fx.Scorch(at + new Vector3(-6f, 0f, 4f), 0.22f, 0); }
                int plainHollows = OzUeArctic.Hollows - h0, plainMarks = OzUeArctic.Marks - m0;
                yield return new WaitForSeconds(0.6f);
                // a test explosion's own blast scorch (OzUeBlastFx.ScorchL sets the flag): the mark and the hollow
                int hb = OzUeArctic.Hollows, mb = OzUeArctic.Marks;
                OzUeArctic.ScorchIsBlast = true;
                try { if (fx) fx.Scorch(at + new Vector3(0f, 0f, 6f), 3f, 2); } finally { OzUeArctic.ScorchIsBlast = false; }
                int testHollows = OzUeArctic.Hollows - hb, testMarks = OzUeArctic.Marks - mb;
                yield return new WaitForSeconds(0.6f);
                bool again = OzUeArctic.BlastOnSnow(at + new Vector3(6f, 0f, 0f), 1.5f);
                yield return new WaitForSeconds(2.5f);
                Row("B blast on snow", plainHollows == 1 && testHollows == testMarks && OzUeArctic.Hollows - h0 == 2 + testHollows && OzUeArctic.Marks - m0 >= 1 && OzL10Dents.Count > d0 && again && OzL10LifeR3.PuffLive && OzWinter.RulesHere,
                    $"a blast with its scorch and two scorches that are not blasts: hollows {plainHollows} (want 1: only the blast), marks {plainMarks}; a test explosion's blast scorch: hollows {testHollows}, marks {testMarks} (want the same number: 1 each, 0 each with scorch marks off in the options); the explosion API: {again}; hollows in all {OzUeArctic.Hollows - h0}, snow marks living {OzL10Dents.Count}, snow powder rules {OzWinter.RulesHere}, blast puff white {OzL10LifeR3.PuffLive}");

                // ---- C: SNOW COVER
                OzUeArctic.SetCover(OzUeArctic.CoverPacked); yield return null; yield return null;
                bool packed = OzL10Trails.Live && PlayerPrefs.GetInt("oz_ue_arctic_cover", -1) == OzUeArctic.CoverPacked;
                Frames("C_cover_packed", 5f);
                W.SendWaypoints(bizon.Owner, bizon, new[] { ZWaypoint.Move(sx + 9 * 16, sy + 3 * 16) });
                until = Time.time + 8f; while (Time.time < until && bizon.Waypoints.Count > 0) yield return null;
                int strips1 = OzL10Trails.Strips, hosts1 = OzUeArcticFloor.TrailHosts;                       // kit ue16_arctic_backdrop_fix1: the trail picture must outlive OFF
                OzUeArctic.SetCover(OzUeArctic.CoverOff); for (int i = 0; i < 4; i++) yield return null;
                bool off = OzL10Trails.Live && !OzL10Trails.HideRibbons && Shader.GetGlobalVector("_OzL10TrailTx").z < 0.5f
                           && OzL10Trails.FrameNow == new Vector4(OzUeArcticFloor.X0, OzUeArcticFloor.Z0, OzUeArcticFloor.W, OzUeArcticFloor.D) && PlayerPrefs.GetInt("oz_ue_arctic_cover", -1) == OzUeArctic.CoverOff;
                Frames("C_cover_off", 5f);
                W.SendWaypoints(bizon.Owner, bizon, new[] { ZWaypoint.Move(sx + 2 * 16, sy + 3 * 16) });
                until = Time.time + 8f; while (Time.time < until && bizon.Waypoints.Count > 0) yield return null;
                OzUeArctic.SetCover(OzUeArctic.CoverDeep); for (int i = 0; i < 4; i++) yield return null;
                OzUeArctic.Reload();
                bool kept = OzUeArcticFloor.TrailHosts == hosts1 && OzL10Trails.Strips >= strips1 && strips1 > 0 && OzL10Trails.HideRibbons && Shader.GetGlobalVector("_OzL10TrailTx").z > 0.5f;
                Row("C snow cover", packed && off && kept && OzL10Trails.Live && OzUeArctic.Cover == OzUeArctic.CoverDeep && PlayerPrefs.GetInt("oz_ue_arctic_cover", -1) == OzUeArctic.CoverDeep,
                    $"PACKED: trail picture live and remembered {packed}; OFF: the picture kept but not shown (flat snow), ribbons drawn, remembered {off}; DEEP again: the SAME picture with its trails {kept} (pictures made {OzUeArcticFloor.TrailHosts}, was {hosts1}; strips {OzL10Trails.Strips}, before OFF {strips1}): {OzL10Trails.Status()}, read back from the settings store {OzUeArctic.CoverWords[OzUeArctic.Cover]}");
                Frames("C_cover_deep_again_trails_kept", 1f); yield return new WaitForSeconds(1.2f);

                // ---- V: SNOW ON VEHICLES
                OzUeArctic.SetCaps(OzUeArctic.CapsFull); yield return new WaitForSeconds(1.5f);
                int snowed = OzSnowCaps.SnowedNow, drifts = OzSnowCaps.DriftsDrawn + OzSnowCaps.PuffsDrawn;
                Frames("V_caps_full", 1f); yield return new WaitForSeconds(1.2f);
                OzUeArctic.SetCaps(OzUeArctic.CapsOff); yield return new WaitForSeconds(1f);
                bool capsOff = !OzUeArctic.CapsHere && OzUeArctic.CapsHold < 0f;
                OzUeArctic.SetCaps(OzUeArctic.CapsGrow); yield return null;
                Row("V snow on vehicles", OzUeArctic.CapsHere && snowed >= 1 && capsOff, $"FULL: snowed vehicles {snowed} (want >= 1), cap pieces drawn {drifts}; OFF: caps not run {capsOff}; GROWS again: {OzSnowCaps.Report()}");

                // ---- F: SNOWFALL
                OzUeArctic.SetSnowfall(true); yield return new WaitForSeconds(OzUeArcticFloor.FallEase + 1f);
                var wx = Shader.GetGlobalVector("_OzL10Wx");
                Frames("F_snowfall", 2f); yield return new WaitForSeconds(2.2f);
                OzUeArctic.SetSnowfall(false); yield return new WaitForSeconds(OzUeArcticFloor.FallEase + 1f);
                var wx2 = Shader.GetGlobalVector("_OzL10Wx");
                Row("F snowfall", Mathf.Abs(wx.y - OzL10Weather.LightSnow) < 0.01f && wx.x == 0f && OzUeArcticFloor.FlakesFar > 0 && wx2.y < 0.003f,
                    $"on: flakes shown {wx.y:0.00} (level 10's light snowfall {OzL10Weather.LightSnow:0.00}), storm {wx.x:0.00}, far layer {OzUeArcticFloor.FlakesFar} flakes, near {OzUeArcticFloor.FlakesNear}; off: {wx2.y:0.000}");

                // ---- N: NIGHT (kit ue16_arctic_backdrop_fix1: level 10's night light on this floor; day exactly as before)
                var sunL = RenderSettings.sun; float dayInt = sunL ? sunL.intensity : 0f; Color daySky = RenderSettings.ambientSkyColor;
                int nl0 = OzUeArctic.NightLightFrames;
                OzUeNight.Set(true);
                Frames("N_night_ease", 2f); yield return new WaitForSeconds(3f);
                float moonNow = sunL ? sunL.intensity : 0f, moonUp = sunL ? -sunL.transform.forward.y : 0f, moonK = OzUeArctic.NightMoonK, ambK = OzUeArctic.NightAmbientK;
                Color moonCol = sunL ? sunL.color : Color.black, skyN = RenderSettings.ambientSkyColor, eqN = RenderSettings.ambientEquatorColor, grN = RenderSettings.ambientGroundColor, albK = OzUeArctic.NightAlbedoK;
                bool nightLight = !OzUeArctic.NightAsLevel10 || (OzUeArctic.NightLightFrames > nl0 && moonK < 0.75f && Mathf.Abs(ambK * NightGrade.AmbientScale - 1f) < 0.01f);
                Frames("N_night_still_z62", 1f); yield return new WaitForSeconds(1.2f);
                Frames("N_night_drive", 5f);
                W.SendWaypoints(bizon.Owner, bizon, new[] { ZWaypoint.Move(sx + 8 * 16, sy - 16) });
                until = Time.time + 8f; while (Time.time < until && bizon.Waypoints.Count > 0) yield return null;
                float nk = NightGrade.NightK;
                OzUeNight.Set(false); yield return new WaitForSeconds(2f);
                bool dayBack = !sunL || (Mathf.Abs(sunL.intensity - dayInt) < 1e-4f && RenderSettings.ambientSkyColor == daySky);
                Row("N night", nk > 0.99f && NightGrade.NightK < 0.001f && nightLight && dayBack,
                    $"NIGHT: NightK {nk:0.00}; the moon {moonCol} x {moonNow:0.000} (cure x {moonK:0.000}; a level's 0.42 x {NightGrade.MoonScale:0.00} = {0.42f * NightGrade.MoonScale:0.000}), its height sine {moonUp:0.000}, on the floor {moonNow * moonUp:0.000} (level 10: {0.42f * NightGrade.MoonScale * Mathf.Sin(OzUeArctic.Level10MoonDeg * Mathf.Deg2Rad):0.000}); ambient sky {skyN} equator {eqN} ground {grN} (cure x {ambK:0.000}); snow albedo x {albK.r:0.000} {albK.g:0.000} {albK.b:0.000}. DAY again: NightK {NightGrade.NightK:0.000}, sun {(sunL ? sunL.intensity : 0f):0.0000} (day {dayInt:0.0000}), ambient sky back {RenderSettings.ambientSkyColor == daySky}. MEASURE the still N_night_still_z62: snow in the ring 0.25 .. 0.5 round the centre against level 10's 105 133 167 (kit tools\\night_model.py --after R G B)");
            }
            else Row("T trails", false, "no free ground");

            // ---- R: kit ue16_arctic_floor_relief
            // (fix pass 8 Dec, review: the T row's Bizon and robot stay parked where R drives, so its trail was skipped) this check's
            // own units are taken off first; the owner's units are never touched (the R drive then says so if its path is not free)
            foreach (var mo in made) if (mo != null && !mo.Destroyed) OzUePlayground.Remove(mo);
            made.Clear(); bizon = null;
            yield return ReliefRow(me);

            // ---- L: FLOOR LINES on this floor
            bool lines0 = OzUeBackdrop.FloorLines;
            OzUeBackdrop.SetFloorLines(true); yield return null; yield return null;
            var lg = GameObject.Find("UE_ArcticFloor/FloorLines");
            bool linesOn = lg && lg.activeInHierarchy;
            Frames("L_floor_lines_on", 1f); yield return new WaitForSeconds(1.2f);
            OzUeBackdrop.SetFloorLines(false); yield return null; yield return null;
            var ft = floor ? floor.transform.Find("FloorLines") : null;
            bool linesOff = ft && !ft.gameObject.activeSelf;
            OzUeBackdrop.SetFloorLines(lines0);
            Row("L floor lines", linesOn && linesOff, $"FLOOR LINES on Arctic: on = the grid layer drawn {linesOn}, off = not drawn {linesOff}; this floor's own choice (default off), now {(lines0 ? "on" : "off")} as before");

            // ---- W: another floor
            int w0 = OzUeArctic.Wipes;
            OzUeBackdrop.SetStyle(0); for (int i = 0; i < 6; i++) yield return null;
            Row("W another floor", !OzUeArctic.Snow && !OzUeArcticFloor.Shown && (!floor || !floor.activeSelf) && qr && qr.enabled && !OzL10Trails.Live
                                   && OzL10Trails.FrameNow == new Vector4(0f, -220f, 180f, 220f) && OzL10Dents.Count == 0 && Shader.GetGlobalVector("_OzL10TrailTx").z < 0.5f && !OzWinter.RulesHere,
                $"Survey grid: snow floor shown {OzUeArcticFloor.Shown}, code-drawn floor drawn {(qr ? qr.enabled.ToString() : "no quad")}, trail picture live {OzL10Trails.Live}, its rectangle {OzL10Trails.FrameNow} (level 10's 0, -220, 180, 220), snow marks {OzL10Dents.Count}, wipes {OzUeArctic.Wipes - w0}, snow rules {OzWinter.RulesHere}");
            Frames("W_survey_grid_again", 1f); yield return new WaitForSeconds(1.2f);

            if (bizon != null) OzUePlayground.Remove(bizon);
            OzUeArctic.SetCover(cover0); OzUeArctic.SetCaps(caps0); OzUeArctic.SetSnowfall(fall0);
            OzUeBackdrop.SetStyle(style0); OzUeNight.Set(false);
            OzUnitEditor.SetPanelsHidden(false);
            md.AppendLine().AppendLine(OzUeArcticFloor.Status()).AppendLine().AppendLine(OzUeNight.Status()).AppendLine().AppendLine($"{pass} PASS, {fail} FAIL. Frames: {Folder}");
            File.WriteAllText(Path.Combine(Folder, "play_report.md"), md.ToString());
            Debug.Log(Tag + "\n" + md);
            yield return new WaitForSeconds(1f);
            Destroy(this);
        }

        // ---- R (kit ue16_arctic_floor_relief): before / after frames by the switch, and what the lane measures on them (kit README)
        int pairs, pairsOk;
        readonly System.Collections.Generic.List<ZObject> made = new System.Collections.Generic.List<ZObject>();   // every unit this check made
        IEnumerator ReliefRow(Team me)
        {
            bool relief0 = OzUeArctic.Relief; OzUeArctic.Relief = true;
            OzUeArctic.SetCover(OzUeArctic.CoverDeep); OzUeNight.Set(false);
            var floorGo = GameObject.Find("UE_ArcticFloor");
            var mr = floorGo ? floorGo.GetComponentInChildren<MeshRenderer>() : null;
            if (rts) { rts.FlyTo(OzUeArcticFloor.ReliefLook); rts.ZoomTo(62f); }
            yield return new WaitForSeconds(3f);
            var mat = mr ? mr.sharedMaterial : null; var dep = mat ? mat.GetTexture("_SnowDepth") : null;
            float warpOn = mat ? mat.GetFloat("_WarpOn") : -1f;
            bool onState = OzUeArcticFloor.ReliefShown && warpOn == 1f && dep && dep.name == "T_UeArcticDepth";
            string onText = OzUeArcticFloor.ReliefState;
            yield return Pair("R_day_z62", 62f, mr);
            yield return Pair("R_day_widest", rts ? rts.maxHeight : 200f, mr);
            // a Bizon from the deep snow over the big patch and the road into the deep snow beyond: its trench full / shallow / full
            string trail = "no Bizon (its path is not free ground): R_day_z30 without a trail";
            ZObject bz = null;
            int ax = Mathf.RoundToInt(OzUeArcticFloor.ReliefDriveFrom.x * 8f), ay = Mathf.RoundToInt(-OzUeArcticFloor.ReliefDriveFrom.z * 8f);
            int bx = Mathf.RoundToInt(OzUeArcticFloor.ReliefDriveTo.x * 8f), by = Mathf.RoundToInt(-OzUeArcticFloor.ReliefDriveTo.z * 8f);
            if (Free((ax >> 4) - 3, (by >> 4) - 1, 7, ((ay - by) >> 4) + 3))
            {
                bz = Make("vehicle", OzBigTanks.Bizon, ax, ay, me); yield return new WaitForSeconds(1.5f);
                if (bz != null)
                {
                    int s0 = OzL10Trails.Strips;
                    W.SendWaypoints(bz.Owner, bz, new[] { ZWaypoint.Move(bx, by) });
                    float until = Time.time + 20f; while (Time.time < until && bz.Waypoints.Count > 0) yield return null;
                    trail = $"a Bizon drove z {OzUeArcticFloor.ReliefDriveFrom.z:0} to {OzUeArcticFloor.ReliefDriveTo.z:0} at x {OzUeArcticFloor.ReliefDriveFrom.x:0}: {OzL10Trails.Strips - s0} trench strips";
                }
            }
            if (rts) rts.FlyTo(new Vector3(OzUeArcticFloor.ReliefLook.x, 0f, OzUeArcticFloor.ReliefLook.z - 6f));
            yield return Pair("R_day_z30_trail_patch_road", 30f, mr);
            OzUeNight.Set(true); yield return new WaitForSeconds(3.5f);
            if (rts) rts.FlyTo(OzUeArcticFloor.ReliefLook);
            yield return Pair("R_night_z62", 62f, mr);
            OzUeNight.Set(false); yield return new WaitForSeconds(2.5f);
            if (bz != null) OzUePlayground.Remove(bz);
            OzUeArctic.Relief = relief0; yield return null; yield return null;
            Row("R floor relief", onState && pairs == 4 && pairsOk == pairs,
                $"relief on: {onText} (material _WarpOn {warpOn:0}, depth picture {(dep ? dep.name : "none")}); {pairsOk} of {pairs} before / after pairs right (off = the source material's frame, no relief, the white depth; on again = shown); {trail}; switch back {(relief0 ? "on" : "off")}; {OzUeArcticFloor.Status()}. "
                + "MEASURE (kit ue16_arctic_floor_relief README): R_day_z62 after: deep snow brightness swing 6 to 10 %, mean within 2.5 % of before; R_night_z62 after: ring 0.25 .. 0.5 within 5 of 105 133 167; "
                + "R_day_z30: the trench full in the deep snow, shallow on the patch and the road, the Bizon never floating; R_day_widest: no seam or step at the snow pieces' edge");
        }

        /// <summary>One view: AFTER (relief on), then BEFORE (switch off: the material back to the source's values), then on again.</summary>
        IEnumerator Pair(string name, float zoom, MeshRenderer mr)
        {
            if (rts) rts.ZoomTo(zoom);
            yield return new WaitForSeconds(1.5f);
            Frames(name + "_after_relief_on", 0.4f); yield return CapEnd();
            OzUeArctic.Relief = false; for (int i = 0; i < 3; i++) yield return null;
            var m = mr ? mr.sharedMaterial : null;
            bool off = !OzUeArcticFloor.ReliefShown && m && m.GetFloat("_WarpOn") == 0f && m.GetTexture("_SnowDepth") == Texture2D.whiteTexture
                       && m.GetVector("_EnvRect") != new Vector4(OzUeArcticFloor.RX0, OzUeArcticFloor.RZ0, 1f / OzUeArcticFloor.RW, 1f / OzUeArcticFloor.RD);
            Frames(name + "_before_relief_off", 0.4f); yield return CapEnd();
            OzUeArctic.Relief = true; for (int i = 0; i < 3; i++) yield return null;
            pairs++; if (off && OzUeArcticFloor.ReliefShown) pairsOk++;
        }

        /// <summary>(fix pass 8 Dec, review) waits until the frames asked by Frames() are all taken (it counts frames, not seconds), so
        /// an AFTER folder never holds a BEFORE frame below 40 fps.</summary>
        IEnumerator CapEnd() { while (Time.frameCount <= capUntilFrame) yield return null; yield return null; }

        ZObject Make(string kind, string type, int cx, int cy, Team t)
        {
            var o = W.CreateObject(kind, type, cx - 16, cy - 16, t); W.Emit(ZEventType.Created, o);
            if (o != null) made.Add(o);                                                                // kit ue16_arctic_floor_relief (fix pass): the R row takes them off
            typeof(OzUePlayground).GetMethod("MarkChanged", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public)?.Invoke(null, null);
            return o;
        }

        void Fly(int px, int py) { if (rts) rts.FlyTo(ZGame.PxToWorld(px, py)); }
        void Deselect() { if (input) input.Selection.Clear(); }

        bool Area(out int ox, out int oy)
        {
            ox = oy = 0;
            var f = rts ? rts.focus : Vector3.zero;
            int cx = Mathf.RoundToInt(f.x * 8f) >> 4, cy = Mathf.RoundToInt(-f.z * 8f) >> 4;
            for (int r = 0; r < 50; r += 2)
                for (int dy = -r; dy <= r; dy += 2)
                    for (int dx = -r; dx <= r; dx += 2)
                    {
                        int tx = cx + dx - 14, ty = cy + dy - 6;
                        if (Free(tx, ty, 28, 15)) { ox = tx * 16; oy = ty * 16; return true; }
                    }
            return false;
        }

        bool Free(int tx, int ty, int w, int h)
        {
            for (int j = ty; j < ty + h; j++)
                for (int i = tx; i < tx + w; i++)
                {
                    if (!W.Path.TilePassableGrid(i, j, false, false)) return false;
                    var k = W.Map.ClassAt(i, j); if (k != ZClass.Ground && k != ZClass.Road) return false;
                }
            int x0 = tx * 16 - 32, y0 = ty * 16 - 32, x1 = (tx + w) * 16 + 32, y1 = (ty + h) * 16 + 32;
            foreach (var o in W.Objects) if (!o.Destroyed && o.CenterX > x0 && o.CenterX < x1 && o.CenterY > y0 && o.CenterY < y1 && (o.IsUnit || o.Kind == ZKind.Building)) return false;
            return true;
        }

        void Row(string row, bool ok, string what) { md.AppendLine($"- {(ok ? "PASS" : "FAIL")} {row}: {what}"); if (ok) pass++; else fail++; }
    }
}
#endif
