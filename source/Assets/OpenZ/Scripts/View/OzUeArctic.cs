// OpenZ (GPL-3.0) - version 1.6, kit ue16_arctic_backdrop (7 Dec 2026). The owner, word for word:
// Cover setting, maybe add "Arctic" as new background to unit editor so we can simulate same puffy snow like in
// (and, the same day:
// this floor is where he studies them on level 10's snow).
//
// THE 13TH BACKGROUND "Arctic" (View/OzUeBackdrop.cs: at the END of the list; the twelve keep their order, numbers, colours and saved
// choice). Its floor is LEVEL 10'S OWN SNOW, by reference, nothing copied:
//  - the ground: level 10's snow shader (Shaders/OzL10Snow.shader, map role) on a dense flat mesh over the field, through the material
//    Resources/OpenZ/UnitEditor/M_UeArcticSnow.mat (it holds the shader and level 10's 4 m snow detail picture by their asset ids, so
//    both are in every build and loaded with the Unit editor, also when it is opened from the main menu: no shader global is relied on);
//    the snow colour is level 10's ground paint median with its day tone (OzL10LandCut.SnowDayDim); lit by the playground's sun and
//    ambient, so the DAY / NIGHT switch (View/OzUeNight.cs) lights it as level 10's days and nights light the map;
//  - the trails: level 10's trail picture (View/OzL10Trails.cs, laid over the field instead of the map) fed by TrackMarks exactly as on
//    level 10 (track strips, tyre strips, robot and mech feet): the same stamps, depths, banks, blue shade, no fade;
//  - driving: TrackMarks / DustTrails answer as on level 10's snow (print 1, dust 1, the colour OzWinter.FallbackDust on the lit wake dust);
//  - blasts and shell hits: level 10's snow powder (OzWinter.RulesHere), its ragged hollow in the trail picture and its soft dark snow
//    mark in the place of the burn decal (OzL10LifeR3.DentDecal, OzL10Dents); never on a platform's deck;
//  - sound: the robots' snow steps (AudioDirector Winter: rob_step_snow), the wind bed of level 10 with the snowfall (amb_l10_wind_low);
//  - snow on parked vehicles (View/OzSnowCaps.cs, the puffy tops), falling snow (level 10's flake layers).
// Settings (the BACKGROUND popover, UI/OzUeBackdropMenu.cs, remembered): SNOW COVER deep / packed / off, SNOW ON VEHICLES grows / full /
// off, SNOWFALL on / off. View only: no rule reads this file; nothing in any level changes (every hook answers only while the Unit editor
// is open on this floor). Switch: OzUeArctic.On (false = the twelve backgrounds as before, nothing of this kit runs).
//
// Kit ue16_arctic_backdrop_fix1 (7 Dec 2026, after the first look in the editor and a code review; each point at its code below):
//  - NIGHT: the floor was a light bright blue at night (about twice level 10's night light): on this floor the night light is level
//    10's (NightLight) and the snow's albedo takes a night share (NightTint); day unchanged;
//  - SNOW COVER OFF and back keeps the trails (TrailsWanted / TrailsHidden);
//  - only blasts press a hollow, as on level 10 (ScorchOnSnow / ScorchIsBlast); every other scorch leaves the soft mark only;
//  - the popover fits above the bottom bar at every UI SCALE (UI/OzUeBackdropMenu.cs: five layouts).
// Kit ue16_arctic_backdrop_fix2 (7 Dec 2026, fix1 seen in the editor: the night 20 levels too dark): no night share on the snow's albedo
// (NightTint 1 1 1); level 10's northern lights' share of the night ambient instead (NightGlow).
// Kit ue16_arctic_floor_relief: packed roads,
// big packed patches, wind drifts and low banks on the floor (View/OzUeArcticFloor.cs: three baked pictures read through level 10's snow
// shader's own inputs on this floor's material copy; the shader and level 10 unchanged). Switch Relief.
using System.Text;
using UnityEngine;

namespace OpenZ
{
    public static class OzUeArctic
    {
        /// <summary>The kit's switch. False = the twelve backgrounds as before (the popover shows twelve, a saved Arctic choice opens as
        /// Snow field, no hook answers).</summary>
        public static bool On = true;
        /// <summary>The style's index in OzUeBackdrop's tables (the 13th background).</summary>
        public const int Style = 12;
        public const string Name = "Arctic";

        /// <summary>
        /// On: the floor shows level 10's kind of ground: one packed road west to east with a branch to the north, six big packed
        /// patches, the deep snow between them in soft wind drifts (a soft blue shade on their far sides), a low snow berm (8 cm) along
        /// every road and patch edge, everything else at y 0. SNOW COVER DEEP then presses the trails to level 10's full depth in the deep snow and
        /// shallow (x 0.15) on the roads and patches; PACKED and OFF as before. False = the floor exactly as before this kit (white,
        /// flat, one depth). Read every frame by View/OzUeArcticFloor.cs; no setting row (the popover is fitted to the screen).</summary>
        public static bool Relief = true;

        // ------------------------------------------------------------------------------------------------ the questions other code asks
        /// <summary>Arctic is the background chosen (the kit on).</summary>
        public static bool Chosen => On && OzUeBackdrop.Style == Style;
        /// <summary>THE FLOOR IS ARCTIC SNOW: the Unit editor is open on the Arctic background (for the test explosions: ask this, or
        /// OzUeBackdrop.ArcticSnow, which is the same). False in every level, in the menu and on the twelve other floors.</summary>
        public static bool Snow => On && OzUnitEditor.Active && OzUeBackdrop.Style == Style;

        // ------------------------------------------------------------------------------------------------ level 10's snow, in numbers
        /// <summary>The snow ground's colour (sRGB): level 10's ground paint median (M_L10_SnowMap _SnowColor, OzL10Dents.SnowAlbedo).</summary>
        public static readonly Color SnowGround = new Color(232f / 255f, 237f / 255f, 245f / 255f, 1f);
        /// <summary>Snow thrown up by day (sRGB): level 10's powder (OzWinter.DustSnow). For LIT particles use this by day and at night
        /// (the light does the night).</summary>
        public static Color PowderDay => OzWinter.DustSnow;
        /// <summary>The same powder under the Unit editor's moonlit night (x the light floors' night tone, OzUeNight.LightFloorNight).</summary>
        public static Color PowderNight { get { var m = OzUeNight.LightFloorNight.gamma; var c = OzWinter.DustSnow; return new Color(c.r * m.r, c.g * m.g, c.b * m.b, 1f); } }
        /// <summary>The powder for an UNLIT sprite right now (day .. night by NightGrade.NightK).</summary>
        public static Color PowderNow => Color.Lerp(PowderDay, PowderNight, NightGrade.NightK);
        /// <summary>Level 10's blast powder (OzL10LifeR3.BlastPuff) and its trench shade #9DB0D0 / packed snow #D8DEE6 (Shaders/OzL10Snow.shader).</summary>
        static readonly Color BlastPowder = new Color(0.86f, 0.90f, 0.96f), TrenchShade = new Color(157f / 255f, 176f / 255f, 208f / 255f), Packed = new Color(216f / 255f, 222f / 255f, 230f / 255f);
        /// <summary>The floor's dust under a test explosion (OzUeBlastFx.Dust): k 0 = light powder .. 1 = its blue shade.</summary>
        public static Color Powder(float k) => Color.Lerp(BlastPowder, TrenchShade, Mathf.Clamp01(k));
        /// <summary>The ground thrown up by a test explosion (OzUeBlastFx.Earth): packed snow clods, k 0 = light .. 1 = shaded.</summary>
        public static Color Clod(float k) => Color.Lerp(Packed, TrenchShade * 0.85f, Mathf.Clamp01(k));

        /// <summary>TrackSurface's answers on this floor: level 10's own on its open snow (its ground has no paint read-back, so the
        /// fallback softness 1: full prints, full dust, the colour OzWinter.FallbackDust).</summary>
        public const float PrintStrength = 1f, DustStrength = 1f;
        public static Color DustColour => OzWinter.FallbackDust;

        // ------------------------------------------------------------------------------------------------ the settings (remembered)
        public const int CoverDeep = 0, CoverPacked = 1, CoverOff = 2;
        public const int CapsGrow = 0, CapsFull = 1, CapsOff = 2;
        public static readonly string[] CoverWords = { "DEEP", "PACKED", "OFF" }, CapsWords = { "GROWS", "FULL", "OFF" };
        public static readonly string[] CoverNotes =
        {
            "Level 10's open snow: tracks and steps sink in to their full depth",
            "Level 10's packed snow and roads: shallow prints (15 % of the depth)",
            "Hard frozen ground: nothing sinks in, flat dark prints",
        };
        public static readonly string[] CapsNotes =
        {
            "As on level 10: a parked vehicle slowly gathers snow on its top (full after 150 s)",
            "Every vehicle wears its full snow cap at once",
            "No snow on the vehicles",
        };
        public const string FallNote = "Level 10's light snowfall, with its wind";
        const string KeyCover = "oz_ue_arctic_cover", KeyCaps = "oz_ue_arctic_caps", KeyFall = "oz_ue_arctic_snowfall";
        /// <summary>The defaults = level 10: deep snow, caps that grow, clear weather (its default between the snow spells).</summary>
        public const int CoverDefault = CoverDeep, CapsDefault = CapsGrow;
        public const bool FallDefault = false;
        static bool loaded; static int cover = CoverDefault, caps = CapsDefault; static bool fall = FallDefault;
        /// <summary>Counters for the checks: settings changed, trail wipes, hollows pressed, snow marks laid.</summary>
        public static int Changes, Wipes, Hollows, Marks;

        /// <summary>A saved number -> a setting 0..2 (anything else: the default).</summary>
        public static int FromSaved(int v, int def) => v >= 0 && v <= 2 ? v : def;
        static void Load()
        {
            if (loaded) return;
            loaded = true;
            cover = FromSaved(PlayerPrefs.GetInt(KeyCover, CoverDefault), CoverDefault);
            caps = FromSaved(PlayerPrefs.GetInt(KeyCaps, CapsDefault), CapsDefault);
            fall = PlayerPrefs.GetInt(KeyFall, FallDefault ? 1 : 0) == 1;
        }
        /// <summary>Tests: read the saved settings again.</summary>
        public static void Reload() { loaded = false; Load(); }

        /// <summary>SNOW COVER: 0 deep (level 10's open snow), 1 packed (its packed snow and roads), 2 off (no trench: flat prints).</summary>
        public static int Cover { get { Load(); return cover; } }
        public static void SetCover(int v)
        {
            Load(); v = FromSaved(v, CoverDefault); if (v == cover) return;
            cover = v; PlayerPrefs.SetInt(KeyCover, v); PlayerPrefs.Save(); Changes++;
            Debug.Log($"{OzUnitEditor.Tag} Arctic snow cover {CoverWords[v]}");
        }
        /// <summary>SNOW ON VEHICLES: 0 grows as on level 10, 1 held full, 2 off.</summary>
        public static int Caps { get { Load(); return caps; } }
        public static void SetCaps(int v)
        {
            Load(); v = FromSaved(v, CapsDefault); if (v == caps) return;
            caps = v; PlayerPrefs.SetInt(KeyCaps, v); PlayerPrefs.Save(); Changes++;
            Debug.Log($"{OzUnitEditor.Tag} Arctic snow on vehicles {CapsWords[v]}");
        }
        /// <summary>SNOWFALL: level 10's light snowfall (default off = its clear weather).</summary>
        public static bool Snowfall { get { Load(); return fall; } }
        public static void SetSnowfall(bool on)
        {
            Load(); if (on == fall) return;
            fall = on; PlayerPrefs.SetInt(KeyFall, on ? 1 : 0); PlayerPrefs.Save(); Changes++;
            Debug.Log($"{OzUnitEditor.Tag} Arctic snowfall {(on ? "on" : "off")}");
        }

        // ------------------------------------------------------------------------------------------------ hook targets (one line each in the game files)
        /// <summary>The trail picture is wanted: the floor is Arctic snow (level 10's own switch OzL10Trails.On respected). Kit
        /// ue16_arctic_backdrop_fix1 (lane 7 Dec
        /// the picture now stays while the floor stands, whatever SNOW COVER says; with OFF it is only not shown (TrailsHidden).
        /// Only CLEAR FIELD and another background wipe it.</summary>
        public static bool TrailsWanted => Snow && OzL10Trails.On;
        /// <summary>View/OzL10Trails.cs HideRibbons and the floor: SNOW COVER OFF = the trail picture is kept but not shown (flat snow) and
        /// TrackMarks draws its dark ribbons. False in every level.</summary>
        public static bool TrailsHidden => Snow && Cover == CoverOff;
        /// <summary>View/OzSnowCaps.cs LateUpdate: the caps run on this floor too (level 10's rule: by the biome).</summary>
        public static bool CapsHere => Snow && Caps != CapsOff;
        /// <summary>View/OzSnowCaps.cs Step: every vehicle's cap held at this amount (FULL); under 0 = the live rule.</summary>
        public static float CapsHold => Snow && Caps == CapsFull ? 1f : -1f;

        /// <summary>View/OzL10LifeR3.cs DentDecal (OpenZFxPlayer.Scorch) on this floor: level 10's soft dark snow mark in the place of the
        /// burn decal, and its ragged hollow in the trail picture. False on a platform's deck or an obstacle (the burn decal as on any
        /// floor). The test explosions come this way (OzUeBlastFx ScorchL).</summary>
        public static bool ScorchOnSnow(Vector3 at, float radius)
        {
            if (!Snow || OnDeck(at)) return false;
            OzL10Dents.Add(at, radius); Marks++;
            // Kit ue16_arctic_backdrop_fix1 (code review 7 Dec, confirmed): level 10 presses a hollow only at a BLAST (OzL10Life.OnExplosion);
            // its other scorches (the oil / burn stain under a burning hull every 10 s, a strong laser miss, a prop's burn) leave only
            // the soft mark above. So here too: the hollow only for a scorch laid by a test explosion's own blast (ScorchIsBlast, set by
            // OzUeBlastFx.ScorchL for its impact / destruction scorches); real blasts get theirs from FxManager.Exploded as on level 10.
            if (ScorchIsBlast) OzUeArcticFloor.Hollow(at, Mathf.Clamp(radius, 0.8f, 3.4f));
            return true;
        }
        /// <summary>View/OzUeBlastFx.InGame.cs ScorchL: true only inside a test explosion's blast scorch (priority 1 or 2: impact,
        /// destruction; its small contact scorches of thrown pieces, priority 0, leave the mark only).</summary>
        internal static bool ScorchIsBlast;

        // ------------------------------------------------------------------------------------------------ the night (kit ue16_arctic_backdrop_fix1)
        /// <summary>Lane 7 Dec, seen in the editor: "At NIGHT the snow is a light, bright blue ... not the darker moonlit snow of level 10".
        /// Measured on the lane's frames (snow, ring round the frame centre, sRGB): level 10's night 105 133 167, the Arctic floor's night
        /// 184 199 221; by day both 223 to 225. WHY (read in the code, kit tools\night_model.py): the Unit editor's night (View/OzUeNight.cs)
        /// reads DayNight's moon and ambient on a probe, where NightGrade.Apply has already scaled them (NightLights: moon x 1.65, ambient
        /// x 1.6), puts them on the playground's sun and ambient and calls NightGrade.Apply again: the scales a SECOND time (moon 0.42 x
        /// 1.65 x 1.65 = 1.14 against a level's 0.69; ambient x 2.56 against x 1.6); and the playground's sun keeps its day height
        /// (53.6 deg; level 10's moon stands at 44 to 48). The old code-drawn floors never showed it (they are not lit: they take
        /// OzUeNight's own night tone); level 10's lit snow gets about twice level 10's night light.
        /// THE CURE, on this floor only (the twelve other backgrounds' nights are untouched; day is untouched: every factor is 1 at
        /// NightK 0): (1) the light: the second scale is taken off the moon and the ambient and the moon gets the strength of level
        /// 10's moon height (NightLight below, called by OzUeNight.Apply right after NightGrade.Apply): units, blast light and lamp pools
        /// then stand in level 10's own night light; (2) fix1 also took a share off the snow's albedo at night (NightTint) for a part of
        /// the brightness the model did not explain: seen in the editor that was wrong (20 levels too dark), so kit ue16_arctic_backdrop_fix2 sets
        /// NightTint to 1 1 1 and adds what level 10's night really has more: the northern lights' share of the ambient (NightGlow below).
        /// Switch: NightAsLevel10 (false = the first kit's night exactly).</summary>
        public static bool NightAsLevel10 = true;
        /// <summary>Level 10's moon height at night (DayNight's night keys: 48 deg at 0.56, 44 at 0.80).</summary>
        public const float Level10MoonDeg = 46f;
        /// <summary>The share of the snow's albedo kept at full night (linear, per channel; 1 by day). 1 1 1 since kit ue16_arctic_backdrop_fix2: the
        /// albedo is not touched; kept as a knob only.</summary>
        public static Color NightTint = new Color(1f, 1f, 1f, 1f);
        /// <summary>Kit ue16_arctic_backdrop_fix2 (lane 7 Dec, fix1 seen in the editor: the Arctic night measured 84 113 153 against level 10's 105 133
        /// 167, the moon on the floor 0.499 against 0.499). That frame is what fix1's model gave for "no unexplained light" (85 116 156): the
        /// model holds and the albedo share 0.794 0.886 0.886 was wrong, so NightTint is 1 1 1 (the snow's albedo is level 10's by day and at
        /// night; lamp pools and blast light on it at level 10's strength). With the tint off the floor would show 101 123 163: still short,
        /// most in the green. What level 10 has at night and the playground has not is the NORTHERN LIGHTS: OzL10Weather adds (0.10, 0.55,
        /// 0.32) x 0.06 to the ambient sky colour on a clear night and the snow shader adds their glow on the snow (OzL10AuroraGround, share
        /// 0.40). Here both come as ONE even term on the ambient sky colour at night (no drifting bands): NightGlow, sRGB, added x NightK
        /// after the scale was put right; sized so that the floor lands on level 10's 105 133 167 (kit tools\night_fix2.py: predicted 105
        /// 133 167, 104 to 106 / 132 to 136 / 166 to 168 over the ways the ambient may reach an up-facing floor). Not with level 10's own
        /// switch OzL10Weather.Aurora off. Re-tune: night_fix2.py --after R G B.</summary>
        public static Color NightGlow = new Color(0.036f, 0.106f, 0.040f, 0f);
        /// <summary>Checks: frames the night light was set on this floor; the last factors (moon, ambient) and the values left.</summary>
        public static int NightLightFrames; public static float NightMoonK = 1f, NightAmbientK = 1f, NightMoonNow; public static Color NightSkyNow;

        /// <summary>View/OzUeNight.cs Apply, right after NightGrade.Apply(sun, t) (n = NightGrade.NightK): level 10's night light on
        /// the Arctic floor. OzUeNight sets the sun and the ambient afresh every frame it runs, so nothing accumulates; n 0 = nothing.</summary>
        public static void NightLight(Light sun, float n)
        {
            NightMoonK = NightAmbientK = 1f;
            if (!NightAsLevel10 || !Snow || n <= 0f) return;
            if (sun)
            {
                float up = Mathf.Max(0.05f, -sun.transform.forward.y);                                   // the sine of the playground sun's height (it keeps its day direction)
                float height = Mathf.Min(1f, Mathf.Sin(Level10MoonDeg * Mathf.Deg2Rad) / up);
                NightMoonK = Mathf.Lerp(1f, height, n) / Mathf.Max(0.01f, Mathf.Lerp(1f, NightGrade.MoonScale, n));
                sun.intensity *= NightMoonK; NightMoonNow = sun.intensity;
            }
            NightAmbientK = 1f / Mathf.Max(0.01f, Mathf.Lerp(1f, NightGrade.AmbientScale, n));
            RenderSettings.ambientSkyColor *= NightAmbientK; RenderSettings.ambientEquatorColor *= NightAmbientK; RenderSettings.ambientGroundColor *= NightAmbientK;
            if (OzL10Weather.Aurora) { var sky = RenderSettings.ambientSkyColor; RenderSettings.ambientSkyColor = new Color(sky.r + NightGlow.r * n, sky.g + NightGlow.g * n, sky.b + NightGlow.b * n, sky.a); }   // kit ue16_arctic_backdrop_fix2: level 10's northern lights' share of the night ambient
            NightSkyNow = RenderSettings.ambientSkyColor; NightLightFrames++;
        }
        /// <summary>The snow albedo's night factor now (linear): 1 by day .. NightTint at full night.</summary>
        public static Color NightAlbedoK
        {
            get
            {
                float n = NightAsLevel10 ? NightGrade.NightK : 0f;
                return new Color(Mathf.Lerp(1f, NightTint.r, n), Mathf.Lerp(1f, NightTint.g, n), Mathf.Lerp(1f, NightTint.b, n), 1f);
            }
        }
        /// <summary>FOR THE TEST EXPLOSIONS (an explosion that does not go through OpenZFxPlayer.Scorch or FxManager.Exploded): a ground
        /// blast of this strength (FxManager's scale: a tank shell about 1) leaves what level 10 leaves on snow: the ragged hollow
        /// (radius 0.8 + 1.5 x strength, 0.8 .. 3.4 m: OzL10Life.OnExplosion's rule) and the soft dark mark. True = on Arctic snow and
        /// done; false = not this floor, or a deck (do what the explosion does on any floor). Twice for one blast is safe (the second
        /// hollow within 0.3 s and 1 m is dropped; OzL10Dents merges marks).</summary>
        public static bool BlastOnSnow(Vector3 at, float strength)
        {
            if (!Snow || OnDeck(at)) return false;
            float r = Mathf.Clamp(0.8f + 1.5f * strength, 0.8f, 3.4f);
            OzL10Dents.Add(at, r); Marks++;
            OzUeArcticFloor.Hollow(at, r);
            return true;
        }
        /// <summary>A platform's deck or an obstacle (ground over OzUeDust.DeckM), or a burst high over the floor.</summary>
        static bool OnDeck(Vector3 at) { var g = ZGame.I; if (!g) return false; float y = g.GroundY(at.x, at.z); return y > OzUeDust.DeckM || at.y > y + 1.5f; }

        /// <summary>View/OzUeDust.cs Wipe (another kind of floor, CLEAR FIELD): the trail picture and the snow marks go too. True = something was wiped.</summary>
        public static bool Wipe()
        {
            bool any = OzUeArcticFloor.WipeTrails();
            if (OzL10Dents.Count > 0) { OzL10Dents.Clear(); any = true; }
            if (any) Wipes++;
            return any;
        }

        // ------------------------------------------------------------------------------------------------ counted check lines
        static float Lum(Color c) { var l = c.linear; return 0.2126f * l.r + 0.7152f * l.g + 0.0722f * l.b; }

        /// <summary>The counted lines of the kit (View/OzUnitEditor.cs SelfCheck; menu OpenZ/V1.6/Unit Editor: Arctic Check prints them
        /// too). On paper: nothing here writes a setting, makes an object or needs Play.</summary>
        public static int SelfCheck(StringBuilder log)
        {
            int f = 0;
            var N = OzUeBackdrop.Names;
            f += OzUnitEditor.Line(log, OzUeBackdrop.AllStyles == 13 && N.Length == 13 && OzUeBackdrop.Notes.Length == 13 && OzUeBackdrop.Looks.Length == 13 && N[Style] == Name
                                        && OzUeBackdrop.StyleCount == (On ? 13 : 12),
                                   $"ue16_arctic: thirteen backgrounds in the tables ({N.Length} names, {OzUeBackdrop.Notes.Length} notes, {OzUeBackdrop.Looks.Length} looks), the 13th is {N[Mathf.Min(Style, N.Length - 1)]}; offered {OzUeBackdrop.StyleCount} (switch {(On ? "on" : "off")})");
            f += OzUnitEditor.Line(log, N[0] == "Survey grid" && N[9] == "Carbon hatch" && N[10] == "Snow field" && N[11] == "Desert dunes" && OzUeBackdrop.FirstLight == 10
                                        && OzUeDust.SnowStyle == 10 && OzUeDust.DunesStyle == 11 && OzUeBackdrop.FromSaved(-1) == 0,
                                   "ue16_arctic: the twelve keep their places (1 Survey grid .. 10 Carbon hatch, 11 Snow field, 12 Desert dunes; first light style 11; no saved value = 1 Survey grid)");
            bool kept = true; for (int i = 0; i < 12; i++) kept &= OzUeBackdrop.FromSaved(i) == i;
            f += OzUnitEditor.Line(log, kept && OzUeBackdrop.FromSaved(Style) == (On ? Style : OzUeDust.SnowStyle) && OzUeBackdrop.FromSaved(99) == OzUeBackdrop.StyleCount - 1,
                                   $"ue16_arctic: a saved style 1..12 opens as itself; a saved 13 opens as {N[OzUeBackdrop.FromSaved(Style)]}");
            var L = OzUeBackdrop.Looks[Style];
            float floorY = Lum(L.floor), inkY = Lum(OzUeBackdrop.Ink(OzUi.Ink)), ratio = (floorY + 0.05f) / (inkY + 0.05f);
            f += OzUnitEditor.Line(log, L.light && !L.live && ratio >= 3f,
                                   $"ue16_arctic: Arctic is a light floor (dark marks as on Snow field): the field's ink stands {ratio:0.0} : 1 against the snow colour (3 or more)");
            int dark = 0; for (int i = 0; i < OzUeBackdrop.AllStyles; i++) if (OzUeDust.Kind(i) == 0) dark++;
            f += OzUnitEditor.Line(log, OzUeDust.Kind(Style) == (On ? OzUeDust.ArcticKind : 0) && OzUeDust.Kind(OzUeDust.SnowStyle) == 2 && OzUeDust.Kind(OzUeDust.DunesStyle) == 1 && dark == (On ? 10 : 11)
                                        && PrintStrength == 1f && DustStrength == 1f && ((Color32)DustColour).Equals((Color32)OzWinter.FallbackDust),
                                   $"ue16_arctic: prints and dust on Arctic as on level 10's snow (floor kind {OzUeDust.Kind(Style)}, print {PrintStrength:0.##}, dust {DustStrength:0.##}, colour {(Color32)DustColour}); {dark} floors without dust");
            f += OzUnitEditor.Line(log, CoverWords.Length == 3 && CapsWords.Length == 3 && CoverNotes.Length == 3 && CapsNotes.Length == 3
                                        && FromSaved(0, 1) == 0 && FromSaved(1, 0) == 1 && FromSaved(2, 0) == 2 && FromSaved(7, CoverDefault) == CoverDefault && FromSaved(-2, CapsDefault) == CapsDefault
                                        && CoverDefault == CoverDeep && CapsDefault == CapsGrow && !FallDefault,
                                   $"ue16_arctic: settings SNOW COVER {string.Join(" / ", CoverWords)} (default {CoverWords[CoverDefault]}), SNOW ON VEHICLES {string.Join(" / ", CapsWords)} (default {CapsWords[CapsDefault]}), SNOWFALL (default {(FallDefault ? "on" : "off")}); a saved value outside 0..2 reads as the default");
            f += OzUnitEditor.Line(log, Mathf.Abs(OzUeArcticFloor.ChunksX * OzUeArcticFloor.ChunkM - OzUeArcticFloor.W) < 0.001f && Mathf.Abs(OzUeArcticFloor.ChunksZ * OzUeArcticFloor.ChunkM - OzUeArcticFloor.D) < 0.001f
                                        && OzUeArcticFloor.X0 <= -5f && OzUeArcticFloor.X0 + OzUeArcticFloor.W >= 2f * OzUeFloor.HX + 5f && OzUeArcticFloor.Z0 <= -2f * OzUeFloor.HZ - 5f && OzUeArcticFloor.Z0 + OzUeArcticFloor.D >= 5f
                                        && OzUeArcticFloor.CellM <= 0.36f,
                                   $"ue16_arctic: the trail picture and the dense snow mesh cover the 320 x 200 m field + 5 m or more ({OzUeArcticFloor.W:0} x {OzUeArcticFloor.D:0} m from {OzUeArcticFloor.X0:0}, {OzUeArcticFloor.Z0:0}; {OzUeArcticFloor.ChunksX} x {OzUeArcticFloor.ChunksZ} pieces of {OzUeArcticFloor.ChunkM:0} m, one point every {OzUeArcticFloor.CellM * 100f:0} cm as level 10's ground)");
            // kit ue16_arctic_backdrop_fix1
            f += OzUnitEditor.Line(log, NightTint.r == 1f && NightTint.g == 1f && NightTint.b == 1f                        // kit ue16_arctic_backdrop_fix2: the albedo is level 10's at night too
                                        && NightGlow.r >= 0f && NightGlow.r <= 0.2f && NightGlow.g >= 0f && NightGlow.g <= 0.2f && NightGlow.b >= 0f && NightGlow.b <= 0.2f
                                        && Level10MoonDeg >= 44f && Level10MoonDeg <= 48f && !ScorchIsBlast,
                                   $"ue16_arctic fix1: the night on this floor as level 10's (switch {(NightAsLevel10 ? "on" : "off")}): the moon and the ambient scaled once (x {NightGrade.MoonScale:0.00}, x {NightGrade.AmbientScale:0.00}), the moon's strength of a {Level10MoonDeg:0} deg height, the snow's albedo untouched (x {NightTint.r:0.###} {NightTint.g:0.###} {NightTint.b:0.###}), the northern lights' share + {NightGlow.r:0.000} {NightGlow.g:0.000} {NightGlow.b:0.000} on the ambient sky colour at full night (fix2); a scorch presses a hollow only inside a test explosion's blast");
            f += OzUnitEditor.Line(log, TrailsWanted == (Snow && OzL10Trails.On) && (!TrailsHidden || Cover == CoverOff),
                                   "ue16_arctic fix1: the trail picture stays while the floor stands; SNOW COVER OFF only hides it (CLEAR FIELD and another background wipe it)");
            int cases = 0, clear = 0; float worst = -9999f; string worstAt = "";
            foreach (var sc in OzUeLayoutGrid.Screens)
                foreach (float s in OzText.ScalePresets)
                {
                    var cs = OzUnitEditor.CanvasFor(sc.w, sc.h, s); const float topY = 56f + 28f + 8f;      // under the gear (its default rect 17,56 28x28 + 8 u)
                    var lay = OzUeBackdropMenu.Lays[OzUeBackdropMenu.Pick(topY, cs.x, cs.y)];
                    float h = OzUeBackdropMenu.Height(lay), py = OzUeBackdropMenu.TopFor(topY, cs.y, h), over = py + h - (cs.y - OzUeBackdropMenu.BarTop);
                    cases++; if (over <= 0.01f && py >= 40f && lay.w <= cs.x - 2f * OzUeBottomLayout.Gap) clear++;
                    if (over > worst) { worst = over; worstAt = $"{sc.w} x {sc.h} at {Mathf.RoundToInt(s * 100f)} %: {lay.cols} columns, {lay.w:0} x {h:0.#} u at y {py:0.#}"; }
                }
            f += OzUnitEditor.Line(log, !On || clear == cases,
                                   $"ue16_arctic fix1: the BACKGROUND popover ends above the bottom bar (the play bar's top, {OzUeBackdropMenu.BarTop:0} u over the canvas's bottom) and under the top bar on {clear} of {cases} design sizes x UI SCALE steps; the nearest: {worstAt}, {-worst:0.#} u clear"
                                   + (On ? "" : " (switch off: the old two layouts, not judged)"));
            f += OzUeArcticFloor.SelfCheckAssets(log);
            return f;
        }
    }
}
