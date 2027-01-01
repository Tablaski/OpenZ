using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using OpenZ.Sim;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace OpenZ
{
    /// <summary>
    /// Match statistics for the end screen (guide 9.13): units built per team (a grunt squad of 3 = 3), kills and losses
    /// (robots, vehicles, cannons; buildings excluded), zones owned and the peak per team, forces sampled every 10 s of game
    /// time, and every zone capture (the chart's markers). Fed by OpenZHud from the sim event list.
    /// </summary>
    public sealed class OpenZMatchStats
    {
        public readonly Dictionary<Team, int> Built = new Dictionary<Team, int>(), Kills = new Dictionary<Team, int>(), Losses = new Dictionary<Team, int>(), PeakZones = new Dictionary<Team, int>();
        public const int TeamCount = (int)Team.Black;
        public readonly List<(float t, int[] forces)> Samples = new List<(float, int[])>();

        public static int[] Forces(ZWorld world)
        {
            var counts = new int[TeamCount];
            world.CountMatchForces(counts);
            return counts;
        }
        public readonly List<(float t, Team team)> Captures = new List<(float, Team)>();
        public readonly HashSet<Team> FortLost = new HashSet<Team>();
        double nextSample;

        public static int Get(Dictionary<Team, int> d, Team t) => d.TryGetValue(t, out var n) ? n : 0;
        static void Add(Dictionary<Team, int> d, Team t, int n = 1) => d[t] = Get(d, t) + n;

        public void Begin(ZWorld w, ZGame g) { if (w == null) return; nextSample = 0; Tick(w); UpdatePeaks(w); }

        public void Tick(ZWorld w)
        {
            if (w == null || w.GameOver) return;
            while (w.Time >= nextSample) { Samples.Add(((float)nextSample, Forces(w))); nextSample += 10.0; }
        }

        void UpdatePeaks(ZWorld w)
        {
            var counts = new int[TeamCount];
            foreach (var zone in w.Zones)
                if (zone.Owner != Team.Neutral) counts[(int)zone.Owner - 1]++;
            for (int i = 0; i < counts.Length; i++)
            {
                var team = (Team)(i + 1);
                if (counts[i] > Get(PeakZones, team)) PeakZones[team] = counts[i];
            }
        }

        public void OnEvent(ZWorld w, ZEvent e)
        {
            switch (e.type)
            {
                case ZEventType.UnitBuilt: { var u = w.GetAny(e.objId); if (u != null) Add(Built, u.Owner, 1 + u.Minions.Count); break; }
                case ZEventType.CannonStored: { var b = w.GetAny(e.objId); if (b != null) Add(Built, b.Owner); break; }
                case ZEventType.Death:
                {
                    var d = w.GetAny(e.objId); if (d == null || !d.IsUnit || d.Owner == Team.Neutral) break;
                    Add(Losses, d.Owner);
                    var a = w.GetAny(e.otherId);
                    if (a != null && a.Owner != d.Owner && a.Owner != Team.Neutral) Add(Kills, a.Owner);
                    break;
                }
                case ZEventType.FlagCaptured: Captures.Add(((float)w.Time, (Team)(int)e.value)); UpdatePeaks(w); break;
                case ZEventType.TeamEliminated: FortLost.Add((Team)(int)e.value); break;
            }
            Tick(w);
        }
    }

    /// <summary>
    /// VICTORY / DEFEAT / DRAW end screen (guide 9.13 + kit README 4 refinements; mock-ups kit_victory / kit_defeat). Zod has
    /// none (zserver.cpp:325-367 just ends the game): this replaces RulesView's plain banner. Listens to the sim's game over
    /// (ZWorld.GameOver / Winner), fades the world through a post volume, then reveals the band, the stencil wordmark stamp
    /// with its glow and sheen, the subtitle, four stat plates with ticking numbers, the forces chart and the buttons, on
    /// unscaled time. Any click / Enter / Esc during the reveal jumps to the final state. Enter = CONTINUE (next level) or
    /// RETRY, R = REPLAY (restart this level), Esc = MAIN MENU.
    /// </summary>
    [DefaultExecutionOrder(-43)]
    public partial class OpenZEndScreen : MonoBehaviour
    {
        public bool IsShown { get; private set; }
        /// <summary>bundle_ending_bugs (10): any end screen shown right now (OzEndingVignette eases out when it takes over).</summary>
        public static bool AnyShown { get; private set; }
        OpenZHud hud; ZGame game; Canvas canvas; RectTransform root, maskBox, bandRoot;
        OzPost post; float t0 = -100f; string kind; bool win; bool skipped;
        RawImage hazardTop, hazardBottom;
        Image wmGlow, wmFace, wmFlash, sheen, eyebrowBg; OzText eyebrow, subtitle, hint;
        OzText subtitleBotLevels;
        RectTransform eyebrowRt, wmRoot, chartRt, flankL, flankR;
        RectTransform resultBody, zodArtRect;
        CanvasGroup zodResultArt;
        RectTransform sharingPanel;
        int menuButtonIndex;
        float zodArtExtraWidth, resultTop;
        readonly List<RectTransform> plates = new List<RectTransform>(); readonly List<OzText> plateValues = new List<OzText>(); readonly List<Image> plateFlash = new List<Image>();
        readonly List<System.Func<float, string>> plateFormat = new List<System.Func<float, string>>(); readonly List<float> plateTarget = new List<float>(), plateShown = new List<float>();
        readonly List<HudButton> buttons = new List<HudButton>(); Image focusRing; int focus;
        OzRect chartHome;
        RectTransform matchTable;
        OzText lobbyCountdown;
        int lastCountdownSecond = -1;
        OzChartGraphic chart; readonly List<OzText> chartTicks = new List<OzText>();
        /// <summary>task_endings_fix_v3 (13): the defeat / draw dim image eases in with the grade (was one frame at alpha 0.8).</summary>
        Image dimImage; float dimTarget;
        public static float DimEase = 0.5f;
        /// <summary>Play proof: the chart's y scale, its tick step (s) and the flank label widths vs the plate.</summary>
        public string LayoutStatus { get; private set; } = "";
        RulesView rulesView; FieldInfo bannerField; bool shakeDone; float skipAt = -100f;

        public void Build(OpenZHud h)
        {
            hud = h; game = h.game;
            var go = new GameObject("OpenZ_EndScreen", typeof(RectTransform)) { layer = 5 };
            go.transform.SetParent(h.transform, false);
            canvas = go.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = h.sortingOrder + 10;
            var cs = go.AddComponent<CanvasScaler>(); cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            cs.referenceResolution = new Vector2(1920, 1080); cs.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight; cs.matchWidthOrHeight = 1f;
            root = Hud.Node("Root", go.transform); root.Fill();
            h.AddModalBlocker(root);
            go.SetActive(false);
            rulesView = game ? game.GetComponent<RulesView>() : null;
            if (!rulesView) rulesView = FindFirstObjectByType<RulesView>();
            bannerField = typeof(RulesView).GetField("banner", BindingFlags.NonPublic | BindingFlags.Instance);   // its OnGUI banner is replaced by this screen
        }

        void Update()
        {
            if (OpenZ.Multiplayer.DuelRuntime.Active && game && game.World != null && game.World.GameOver)
            {
                var duel = OpenZ.Multiplayer.DuelRuntime.I;
                if (!OpenZVictory.HoldEndScreen) duel.PublishFinalStats(hud.Stats);
                if (!duel.FinalStatsReady) return;
            }
            if (hud == null || game == null || game.World == null) return;
            var W = game.World;
            if (!IsShown && W.GameOver && !OpenZVictory.HoldEndScreen) Show(W.Winner);   // fx_v2: after the nuke + celebration
            if (!IsShown) return;
            Animate();
            if (lobbyCountdown != null && Revealed && lastCountdownSecond != 0)
            {
                var duel = OpenZ.Multiplayer.DuelRuntime.I;
                if (lastCountdownSecond < 0) duel.StartEndLobbyCountdown();
                int seconds = duel.EndLobbySeconds;
                if (seconds != lastCountdownSecond)
                {
                    lastCountdownSecond = seconds;
                    lobbyCountdown.Set($"AUTO RETURN IN  00:{seconds:00}");
                }
            }
            if (!OpenZ.Multiplayer.DuelRuntime.CapturesInput && !OzConfirm.Blocks) HandleKeys();
        }

        /// <summary>RulesView's plain OnGUI banner stays off: cleared after every Update (RulesView sets it in its own Update,
        /// which may run after this component in the game-over frame; OnGUI comes after LateUpdate, so it never flashes).</summary>
        void LateUpdate()
        {
            if (bannerField == null || !rulesView || game == null || game.World == null || !(IsShown || game.World.GameOver)) return;
            if (bannerField.GetValue(rulesView) != null) bannerField.SetValue(rulesView, null);
        }

        /// <summary>bundle_ending_bugs_rest (12): the defeat backdrop's upper rule sits at y 212-214 (victory 201): the OPERATION chip
        /// (216) touched it, so on a defeat the chip moves down 6 and the wordmark 1 (every gap >= 8 px at 1080p, ~12 px at 2560x1600).</summary>
        float ChipY => kind == "defeat" ? OzLayout.EndChipY + 6f : OzLayout.EndChipY;
        float WordmarkMid => kind == "defeat" ? OzLayout.EndWordmarkMid + 1f : OzLayout.EndWordmarkMid;

        // ------------------------------------------------------------------ build on demand (the level may end with any winner)
        bool portfolioScoreRecorded;
        void Show(Team winner)
        {
            // critic L02 #5a: a second Show (a new game-over state, or a staged one) must not stack on the first
            if (root) for (int i = root.childCount - 1; i >= 0; i--) Destroy(root.GetChild(i).gameObject);
            plates.Clear(); plateValues.Clear(); plateFlash.Clear(); plateFormat.Clear(); plateTarget.Clear(); plateShown.Clear(); buttons.Clear(); chartTicks.Clear();
            matchTable = scoreRt = null;
            lobbyCountdown = null;
            lastCountdownSecond = -1;
            IsShown = true; AnyShown = true; t0 = OzMotion.Now; skipped = false; shakeDone = false;
            OzEndingVignette.Release();
            if (hud) hud.SetVisible(false);                                                              // critic: the HUD stayed drawn over the end screen
            var W = game.World; var me = hud.Player;
            kind = W.LocalSkirmishDefeat ? "defeat" : winner == Team.Neutral ? "draw" : W.AreAllied(winner, me) ? "victory" : "defeat";
            win = kind == "victory";
            bool humanSolo = !OpenZ.Multiplayer.DuelRuntime.Active && me != Team.Neutral && !W.Bots.Any(bot => bot.Team == me);
            Team defeatedZod = humanSolo && win ? W.LastDirectlyEliminatedZod(me) : Team.Neutral;
            bool zodVictory = defeatedZod != Team.Neutral;
            bool zodDefeat = humanSolo && kind == "defeat" && W.EliminatedByZodAlliance(me);
            string zodQuote = zodVictory ? "These stupid robots !!! Alright, good game ! I'll be back"
                : zodDefeat && W.DirectlyEliminatedByZod(me) ? "General Zod kicked your ass" : null;
            var portfolioMap = OzPortfolioLibrary.Find(game.level);
            if (portfolioMap != null && !portfolioScoreRecorded)
            {
                portfolioScoreRecorded = true;
                int kills = OpenZMatchStats.Get(hud.Stats.Kills, me), losses = OpenZMatchStats.Get(hud.Stats.Losses, me);
                var result = OzHighScores.Score(win, W.Time, kills, losses, W.Zones.Count(z => z.Owner == me), W.Zones.Count);
                int difficulty = W.Bots.FirstOrDefault(b => !W.AreAllied(b.Team, me))?.Difficulty switch
                {
                    ZBotDifficulty.Easy or ZBotDifficulty.Noob => 0,
                    ZBotDifficulty.Hard or ZBotDifficulty.Skilled or ZBotDifficulty.Zod => 2,
                    _ => 1
                };
                OzPortfolioLibrary.RecordMatch(portfolioMap.id, difficulty, result.total);
            }
            canvas.gameObject.SetActive(true);
            if (winner != Team.Neutral) OzRecordControls.ResultsVisible();
            post = kind == "victory" ? new OzPost("OZ_EndScreen", -45f, -0.9f, 0.35f) : kind == "defeat" ? new OzPost("OZ_EndScreen", -70f, -1.1f, 0.45f) : new OzPost("OZ_EndScreen", -60f, -1f, 0.4f);
            Color accent = win ? OzUi.Amber : kind == "defeat" ? (Color)OzUi.Alert : (Color)OzUi.Ink2;
            float cx = OzLayout.RefW * 0.5f;
            string level = OzAiMapCatalog.Find(game.level) is OzAiMap converted ? converted.Name.ToUpperInvariant() : game.level == "L19" ? "MAYHEM" : game.level == "L17" ? "THE CAR PARK" : OzCity.IsBridgeGame(game.level) ? OzCity.BridgeGameEndName : game.level == "L16" ? "THE JUNGLE" : OzVolcanic.Is(game.level) ? OzVolcanic.EndName : "THE DESERT";
            if (OzWinter.Is(game.level)) level = OzWinter.EndName;
            if (portfolioMap != null) level = portfolioMap.title.ToUpperInvariant();
            string lvlCode = game.level;
            Team enemy = W.Map.skirmish
                ? W.Objects.Where(o => o.IsFort && o.Owner != Team.Neutral && !W.AreAllied(o.Owner, me))
                    .Select(o => o.Owner).OrderByDescending(owner => owner == winner).FirstOrDefault()
                : me == Team.Red ? Team.Blue : Team.Red;

            dimImage = null;
            if (kind != "victory")
            {   // task_endings_fix_v3 (13): starts at 0, Animate eases it to its alpha with the OzPost grade (one 0.5 s ease, no step)
                dimTarget = kind == "defeat" ? 0.8f : 0.5f;
                var v = Hud.Kit(root, "Vignette", "Backdrops/bd_vignette", new OzRect(OzAnchor.C, 0, 0, OzLayout.RefW, OzLayout.RefH), OzUi.A(Color.white, 0f), Image.Type.Simple); v.enabled = OzKit.Available;
                dimImage = v;
            }
            // band + backdrop (baked band, glow, rays / scanlines, hairlines), revealed from the band's centre line
            maskBox = Hud.Node("BandReveal", root).Place(new OzRect(OzAnchor.C, -1000, OzLayout.EndBandY + OzLayout.EndBandH * 0.5f, OzLayout.RefW + 2000, 0));
            maskBox.pivot = new Vector2(0.5f, 0.5f); maskBox.anchoredPosition = new Vector2(0, OzLayout.RefH * 0.5f - (OzLayout.EndBandY + OzLayout.EndBandH * 0.5f));
            maskBox.gameObject.AddComponent<RectMask2D>();
            bandRoot = Hud.Node("Backdrop", maskBox); bandRoot.anchorMin = bandRoot.anchorMax = new Vector2(0.5f, 0.5f); bandRoot.pivot = new Vector2(0.5f, 0.5f);
            bandRoot.sizeDelta = new Vector2(OzLayout.RefW, OzLayout.RefH); bandRoot.anchoredPosition = new Vector2(0, -(OzLayout.RefH * 0.5f - (OzLayout.EndBandY + OzLayout.EndBandH * 0.5f)));
            var bd = Hud.Kit(bandRoot, "Band", "Backdrops/bd_" + kind, new OzRect(0, 0, OzLayout.RefW, OzLayout.RefH), null, Image.Type.Simple);
            if (!OzKit.Available) { bd.color = OzUi.A(new Color32(10, 12, 11, 255), 0.75f); bd.rectTransform.Place(new OzRect(0, OzLayout.EndBandY, OzLayout.RefW, OzLayout.EndBandH)); }
            if (kind == "defeat")
            {
                hazardTop = Hud.Tiled(root, "HazardTop", "Backdrops/bd_hazard_band_alert", new OzRect(OzAnchor.TC, 0, OzLayout.EndHazardY0, OzLayout.RefW, OzLayout.EndHazardH), Color.white);
                hazardBottom = Hud.Tiled(root, "HazardBottom", "Backdrops/bd_hazard_band_alert", new OzRect(OzAnchor.TC, 0, OzLayout.EndHazardY1, OzLayout.RefW, OzLayout.EndHazardH), Color.white);
                foreach (var hz in new[] { hazardTop, hazardBottom }) { hz.rectTransform.anchorMin = new Vector2(0, 1); hz.rectTransform.anchorMax = new Vector2(1, 1); hz.rectTransform.offsetMin = new Vector2(0, hz.rectTransform.offsetMin.y); hz.rectTransform.offsetMax = new Vector2(0, hz.rectTransform.offsetMax.y); }
            }

            // flanking plates: Zod's end-of-game face (left) and the winner's emblem (right)
            flankL = Flank(new OzRect(OzAnchor.TC, cx - OzLayout.EndFlankDX, OzLayout.EndFlankY, OzLayout.EndFlankW, OzLayout.EndFlankH));
            string face = FaceType(me, win);
            var well = Hud.Kit(flankL, "Well", "Panels/well_6", new OzRect(8, 8, OzLayout.EndFlankWell, OzLayout.EndFlankWell), OzKit.Available ? (Color?)null : OzUi.GM950);
            var pm = Hud.Kit(flankL, "PortraitMask", "Portrait/portrait_mask", new OzRect(8, 8, OzLayout.EndFlankWell, OzLayout.EndFlankWell), null, Image.Type.Simple);
            if (OzKit.GetSprite("Portrait/portrait_mask") != null) pm.gameObject.AddComponent<Mask>().showMaskGraphic = false; else pm.color = OzUi.GM950;
            Hud.Kit(pm.transform, "Bg", "Portrait/portrait_bg_" + OzVolcanic.PortraitBg(game.level), new OzRect(0, 0, OzLayout.EndFlankWell, OzLayout.EndFlankWell), null, Image.Type.Simple);
            var art = Hud.Node("Art", pm.transform); art.Fill(); var ri = art.gameObject.AddComponent<RawImage>(); ri.raycastTarget = false;
            ri.texture = OzHeroSquadView.FacePortrait(face, me); ri.enabled = ri.texture != null;   // DV108: the hero squad's picture (else UnitArt.Portrait)
            Hud.Kit(flankL, "Frame", "Portrait/portrait_frame", new OzRect(8, 8, OzLayout.EndFlankWell, OzLayout.EndFlankWell), null, Image.Type.Simple).enabled = OzKit.Available;
            Hud.Label(flankL, "Name", OzHeroSquadView.FaceName(face), 11, OzUi.Ink, 0.16f).At(OzLayout.EndFlankW * 0.5f, 116, OzH.C, false, OzLayout.EndFlankW - 16f);   // task_endings_fix_v3 (13): 8 px inner padding
            Hud.Label(flankL, "Comms", "COMMS · " + TeamColors.Name(me), 8, OzUi.Muted, 0.24f, OzStyle.Plain).At(OzLayout.EndFlankW * 0.5f, 133, OzH.C, false, OzLayout.EndFlankW - 16f);   // task_endings_fix_v3 (13): 8 px inner padding
            flankR = Flank(new OzRect(OzAnchor.TC, cx + OzLayout.EndFlankDX - OzLayout.EndFlankW, OzLayout.EndFlankY, OzLayout.EndFlankW, OzLayout.EndFlankH));
            if (winner != Team.Neutral) Hud.Kit(flankR, "Emblem", "Bits/emblem_" + TeamColors.Key(winner) + "_lg", new OzRect(8, 8, 96, 96), null, Image.Type.Simple);
            else Hud.Kit(flankR, "Emblem", "Bits/emblem_neutral", new OzRect(20, 20, 72, 72), null, Image.Type.Simple);
            Hud.Label(flankR, "Force", winner == Team.Neutral ? "NO FORCE" : TeamColors.Name(winner) + " FORCE", 11, winner == Team.Neutral ? (Color)OzUi.Ink2 : OzUi.TeamText(winner), 0.16f).At(OzLayout.EndFlankW * 0.5f, 116, OzH.C, false, OzLayout.EndFlankW - 16f);   // task_endings_fix_v3 (13): 8 px inner padding
            var holds = Hud.Label(flankR, "Holds", "HOLDS THE FIELD", 8, OzUi.Muted, 0.12f, OzStyle.Plain).At(OzLayout.EndFlankW * 0.5f, 133, OzH.C, false, OzLayout.EndFlankW - 16f);   // task_endings_fix_v3 (13): tracking .24 -> .12, 8 px inner padding each side

            // eyebrow chip, wordmark (glow > face > flash), subtitle
            eyebrowRt = Hud.Node("Eyebrow", root).Place(new OzRect(OzAnchor.TC, cx - OzLayout.EndChipW * 0.5f, ChipY, OzLayout.EndChipW, OzLayout.EndChipH));
            var chip = Hud.Chip(eyebrowRt, "Chip", new OzRect(0, 0, OzLayout.EndChipW, OzLayout.EndChipH), "OPERATION " + lvlCode, OzUi.GM950, accent, 11, 0.24f, accent);
            eyebrowBg = chip.bg; eyebrow = chip.text;
            var face0 = OzKit.GetSprite("Wordmarks/wm_" + kind + "_face");
            Vector2 wmSize = face0 != null ? new Vector2(face0.rect.width, face0.rect.height) * 0.5f : new Vector2(700, 160);
            wmRoot = Hud.Node("Wordmark", root);
            wmRoot.anchorMin = wmRoot.anchorMax = new Vector2(0.5f, 1); wmRoot.pivot = new Vector2(0.5f, 0.5f);
            wmRoot.anchoredPosition = new Vector2(0, -WordmarkMid); wmRoot.sizeDelta = wmSize;
            wmGlow = Hud.Kit(wmRoot, "Glow", "Wordmarks/wm_" + kind + "_glow", new OzRect(0, 0, wmSize.x, wmSize.y), null, Image.Type.Simple);
            wmFace = Hud.Kit(wmRoot, "Face", "Wordmarks/wm_" + kind + "_face", new OzRect(0, 0, wmSize.x, wmSize.y), null, Image.Type.Simple);
            var sheenMask = Hud.Kit(wmRoot, "SheenMask", "Wordmarks/wm_" + kind + "_mask", new OzRect(0, 0, wmSize.x, wmSize.y), null, Image.Type.Simple);
            if (OzKit.GetSprite("Wordmarks/wm_" + kind + "_mask") != null) sheenMask.gameObject.AddComponent<Mask>().showMaskGraphic = false; else sheenMask.enabled = false;
            sheen = Hud.Kit(sheenMask.transform, "Sheen", "Bits/glass_sheen", new OzRect(0, 0, 180, wmSize.y), OzUi.A(Color.white, 0.55f), Image.Type.Simple);
            sheen.rectTransform.localRotation = Quaternion.Euler(0, 0, -18f); sheen.enabled = false;
            wmFlash = Hud.Kit(wmRoot, "Flash", "Wordmarks/wm_" + kind + "_mask", new OzRect(0, 0, wmSize.x, wmSize.y), OzUi.A(Color.white, 0f), Image.Type.Simple);
            if (face0 == null)
            {
                wmFace.enabled = wmGlow.enabled = wmFlash.enabled = false;
                Hud.Label(wmRoot, "Text", kind.ToUpperInvariant(), 118, win ? (Color)OzUi.AmberHi : (Color)OzUi.Ink, -0.015f, OzStyle.Glow).FillParent(OzH.C);
            }
            string defeat = hud.Stats.FortLost.Contains(me) ? "YOUR FORT HAS FALLEN" : "YOUR FORCES ARE GONE";
            string sub = win ? $"{TeamColors.Name(me)} FORCES HOLD {level}"
                       : kind == "defeat" ? (winner == Team.Neutral ? defeat : $"{defeat} · {TeamColors.Name(enemy)} HOLDS {level}")
                       : "STALEMATE · NO FORCES LEFT";
            var runtime = OpenZ.Multiplayer.DuelRuntime.I;
            var participants = OpenZ.Multiplayer.DuelRuntime.Active && runtime.SkirmishRoom
                ? runtime.EndMatchParticipants()
                : W.LocalSkirmishPlayer != Team.Neutral
                    ? W.Bots.Select(bot => (team: bot.Team, name: "AI", difficulty: (ZBotDifficulty?)bot.Difficulty))
                        .Append((team: W.LocalSkirmishPlayer, name: "Player", difficulty: null)).OrderBy(person => person.team).ToArray()
                    : System.Array.Empty<(Team team, string name, ZBotDifficulty? difficulty)>();
            bool showMatchTable = participants.Length >= 3;
            subtitleBotLevels = null;
            if (!showMatchTable)
            {
                string botLevels = string.Join(" · ", participants.Where(person => person.difficulty.HasValue)
                    .Select(person => $"{TeamColors.Name(person.team)} {BotLabel(person.difficulty.Value)}"));
                if (botLevels.Length > 0)
                {
                    if (zodQuote != null)
                        subtitleBotLevels = ResultSubtitle("AI levels", botLevels, 12, OzUi.Ink2, .14f, OzLayout.EndSubtitleMid + 23);
                    else
                        sub += " · " + botLevels;
                }
            }
            Color subtitleColor = win ? (Color)OzUi.Ink : kind == "defeat" ? (Color)OzUi.AlertText : (Color)OzUi.Ink2;
            subtitle = ResultSubtitle("Subtitle", zodQuote ?? sub, OzLayout.EndSubtitleSize, subtitleColor, .22f, OzLayout.EndSubtitleMid);

            bool largeMatchTable = participants.Length > 4;
            BuildResultBody(defeatedZod, zodDefeat, showMatchTable);
            if (showMatchTable)
            {
                flankL.gameObject.SetActive(false);
                flankR.gameObject.SetActive(false);
            }
            var st = hud.Stats;
            float sx0 = cx - (4 * OzLayout.EndStatW + 3 * OzLayout.EndStatGap) * 0.5f;
            int zonesTotal = W.Zones.Count, zonesMine = 0; foreach (var z in W.Zones) if (z.Owner == me) zonesMine++;
            float speed = game.gameSpeed;
            if (showMatchTable)
                BuildMatchTable(sx0, participants, me, winner, accent, largeMatchTable);
            else
            {
                Stat(0, sx0, "clock", "MISSION TIME", (float)W.Time, v => UnitInfo.Duration(v), $"GAME TIME · SPEED {speed:0.##}×", accent);
                Stat(1, sx0, "factory", "UNITS BUILT", OpenZMatchStats.Get(st.Built, me), v => Mathf.RoundToInt(v).ToString(), $"{TeamColors.Name(enemy)} BUILT {OpenZMatchStats.Get(st.Built, enemy)}", accent);
                Stat(2, sx0, "flag", "TERRITORIES", zonesMine, v => $"{Mathf.RoundToInt(v)}/{zonesTotal}", $"PEAK {OpenZMatchStats.Get(st.PeakZones, me)} · {TeamColors.Name(enemy)} PEAK {OpenZMatchStats.Get(st.PeakZones, enemy)}", accent);
                Stat(3, sx0, "crosshair", "KILLS", OpenZMatchStats.Get(st.Kills, me), v => Mathf.RoundToInt(v).ToString(), $"LOSSES {OpenZMatchStats.Get(st.Losses, me)}", accent);
            }

            // forces chart
            chartHome = new OzRect(OzAnchor.TC, sx0, showMatchTable ? largeMatchTable ? OzLayout.EndMatchTableY : 677 : OzLayout.EndChartY,
                OzLayout.EndChartW, largeMatchTable ? 368 : OzLayout.EndChartH);
            chartRt = Hud.Node("Chart", resultBody).Place(chartHome);
            if (OzKit.Available) Hud.Shadow(chartRt, "Panels/panel_lg_mask");
            var cp = Hud.Kit(chartRt, "Plate", "EndScreen/chart_plate", new OzRect(0, 0, chartHome.w, chartHome.h), null);
            if (!OzKit.Available) cp.color = HudStyle.Slate;
            Hud.Label(chartRt, "Title", "FORCES OVER TIME", 11, OzUi.Ink2, 0.2f, OzStyle.Plain).At(16, 14);
            var chartTeams = participants.Length >= 2 ? participants.Select(person => person.team).ToArray() : new[] { Team.Blue, Team.Red };
            for (int i = 0; i < chartTeams.Length; i++)
            {
                var team = chartTeams[i];
                var paint = OzUi.TeamPaint(team);
                var linear = paint.linear;
                float luminance = 0.2126f * linear.r + 0.7152f * linear.g + 0.0722f * linear.b;
                var ink = luminance > 0.18f ? OzUi.HazardInk : OzUi.Ink;
                Hud.Chip(chartRt, team.ToString(), new OzRect(chartHome.w - 16 - (chartTeams.Length - i) * 76, 12, 70, 16),
                    TeamColors.Name(team), paint, ink, 9, 0.10f);
            }
            var gr = OzLayout.EndChartGraph;
            gr = new OzRect(gr.x, gr.y, gr.w, gr.h + chartHome.h - OzLayout.EndChartH);
            var cg = Hud.Node("Graph", chartRt).Place(gr);
            if (!cg.GetComponent<CanvasRenderer>()) cg.gameObject.AddComponent<CanvasRenderer>();          // gate re-check: the Graph had none, so the chart never drew
            chart = cg.gameObject.AddComponent<OzChartGraphic>(); chart.raycastTarget = false;
            st.Tick(W);
            int stride = Mathf.Max(1, (st.Samples.Count + 511) / 512);
            var samples = st.Samples.Where((sample, index) => index % stride == 0).ToList();
            samples.Add(((float)W.Time, OpenZMatchStats.Forces(W)));
            if (samples.Count < 2) samples.Insert(0, (0f, samples[0].forces));
            chart.Samples = samples; chart.Teams = chartTeams;
            chart.Duration = Mathf.Max(1f, (float)W.Time); chart.Reveal = 0f;
            foreach (var c in st.Captures) if (c.team == winner && winner != Team.Neutral) chart.Marks.Add(c.t);

            // peak + 10 % rounded up to a nice 4-gridline step (was a fixed 70: a 6-unit fight drew two flat lines on the floor), the
            // gridlines get their counts, the time ticks sit on round times (10 s .. 30 min steps) at their true x, plus the end time
            int peak = Mathf.Max(1, samples.Max(sample => chartTeams.Max(team => sample.forces[(int)team - 1])));
            int ystep = NiceStep(peak * 1.1f / 4f, new[] { 1, 2, 3, 5, 10, 15, 20, 25, 50, 100 });
            chart.YMax = ystep * 4;
            for (int gl = 1; gl <= 4; gl++)
                chartTicks.Add(Hud.Label(chartRt, "YTick" + gl, (ystep * gl).ToString(), 8, OzUi.Muted, 0.06f, OzStyle.Plain).At(gr.x + 4, gr.y + gr.h - gr.h * gl / 4f + 2f, OzH.L, false, 40));
            float dur = Mathf.Max(1f, (float)W.MatchTime);
            int tstep = NiceStep(dur / 4f, new[] { 10, 15, 20, 30, 60, 120, 180, 300, 600, 900, 1200, 1800 });
            int nt = 0;
            for (float tt = 0f; tt <= dur - tstep * 0.55f && nt < 12; tt += tstep, nt++)
                chartTicks.Add(Hud.Label(chartRt, "Tick" + nt, UnitInfo.Duration(tt), 9, OzUi.Muted, 0.06f, OzStyle.Plain)
                    .At(gr.x + gr.w * tt / dur, gr.y + gr.h + 8, nt == 0 ? OzH.L : OzH.C, false, 80));
            chartTicks.Add(Hud.Label(chartRt, "TickEnd", UnitInfo.Duration(dur), 9, OzUi.Muted, 0.06f, OzStyle.Plain).At(gr.x + gr.w, gr.y + gr.h + 8, OzH.R, false, 80));
            var holdsTmp = holds != null ? holds.graphic as TMPro.TMP_Text : null;
            float holdsW = holdsTmp ? holdsTmp.GetPreferredValues(holdsTmp.text, 99999f, 0f).x : -1f;
            LayoutStatus = $"chart y 0-{chart.YMax:0} (peak {peak}, step {ystep}), time ticks every {tstep} s x {nt} + end {UnitInfo.Duration(dur)}, HOLDS THE FIELD {holdsW:0.0} u wide in the {OzLayout.EndFlankW:0} u plate (padding {(OzLayout.EndFlankW - holdsW) * 0.5f:0.0} u each side)";
            Debug.Log("[OpenZ] end screen layout: " + LayoutStatus);

            // buttons + hint
            if (largeMatchTable) chartRt.gameObject.SetActive(false);
            if (!showMatchTable) BuildScore(accent, sx0);
            bool duelMatch = OpenZ.Multiplayer.DuelRuntime.Active;
            bool localSkirmish = !duelMatch && W.Map.skirmish;
            string primary = duelMatch ? "RETURN TO LOBBY" : localSkirmish ? "PLAY AGAIN" : win ? "CONTINUE" : "RETRY";
            if (duelMatch)
            {
                const string leave = "LEAVE GAME";
                var timer = Hud.Kit(root, "Auto return timer", "EndScreen/chart_plate",
                    new OzRect(OzAnchor.TC, cx - 48, OzLayout.EndButtonsY, 185, OzLayout.EndButtonH), null);
                timer.raycastTarget = false;
                timer.gameObject.AddComponent<CanvasGroup>();
                lobbyCountdown = Hud.Label(timer.transform, "Countdown", $"AUTO RETURN IN  00:{OpenZ.Multiplayer.DuelRuntime.EndLobbyDuration:00}", 14, OzUi.Amber, 0.06f, OzStyle.Plain).FillParent(OzH.C);
                Button(0, primary, cx - 370, 310, HudButtonStyle.Primary, runtime.ReadyForLobby, "RETURN TO LOBBY|Return to the lobby now.|ENTER");
                Button(1, leave, cx + 151, 220, HudButtonStyle.Normal, () => runtime.Menus.LeaveMatch(), leave + "|Disconnect and return to the main menu.|ESC");
            }
            else if (localSkirmish)
            {
                Button(0, primary, cx - 270, 310, HudButtonStyle.Primary, OzScenes.Restart, "PLAY AGAIN|Play this skirmish again.|ENTER");
                Button(1, "MAIN MENU", cx + 50, 220, HudButtonStyle.Normal, OzScenes.MainMenu, "MAIN MENU|Return to the main menu.|ESC");
            }
            else
            {

            System.Action again = kind == "defeat" ? (System.Action)OzScenes.RestartAfterLoss : OzScenes.Restart;   // 1.3 row 58 DV165: after a DEFEAT the level again with the retry flag (UI/OzUi.cs OzScenes)
            Button(0, "REPLAY", cx - 330, 220, HudButtonStyle.Normal, again, "REPLAY|Play this level again from the start.|R");
            Button(1, primary, cx - 100, 200, HudButtonStyle.Primary, win ? (System.Action)OzScenes.Next : again,
                   win ? "CONTINUE|The next operation.|ENTER" : "RETRY|Fight this battle again.|ENTER");
            Button(2, "MAIN MENU", cx + 110, 220, HudButtonStyle.Normal, OzScenes.MainMenu, OzScenes.HasMenu ? "MAIN MENU|Back to the front end.|ESC" : "MAIN MENU|The front end is not in the build yet: this loads the first level.|ESC");
            }
            menuButtonIndex = buttons.Count - 1;
            if (largeMatchTable) BuildChartToggle(sx0);
            sharingPanel = null;
            if (zodVictory && !game.Replay && !Replay.DebugReportDelivery.CanShareRecordings)
                StartCoroutine(BuildSharingPrompt(cx));
            focusRing = Hud.Kit(resultBody, "Focus", "Buttons/btn_l_focus", new OzRect(OzAnchor.TC, cx - 104, OzLayout.EndButtonsY - 4, 208, 58), OzUi.Amber);
            focusRing.enabled = OzKit.Available; focus = duelMatch || localSkirmish ? 0 : 1;
            hint = Hud.Label(resultBody, "Hint", duelMatch ? "ENTER  RETURN TO LOBBY     ESC  LEAVE GAME" : $"ENTER  {primary}     R  REPLAY     ESC  MAIN MENU", 9, OzUi.Muted, 0.2f, OzStyle.Plain);
            hint.At(0, OzLayout.EndHintY, OzH.C, false, 800);
            hint.rectTransform.anchorMin = hint.rectTransform.anchorMax = new Vector2(0.5f, 1); hint.rectTransform.pivot = new Vector2(0.5f, 1);
            hint.rectTransform.anchoredPosition = new Vector2(0, -(OzLayout.EndHintY + 0.3635f * 9 - 8.1f));
            Animate();
        }

        RectTransform Flank(OzRect r)
        {
            var p = Hud.Node("Flank", root).Place(r);
            Hud.Plate(p, "sm");
            p.gameObject.AddComponent<CanvasGroup>();
            return p;
        }

        static string FaceType(Team me, bool win)
        {
            var hud = OpenZHud.I;
            if (hud != null && hud.W != null)
            {
                var n = new Dictionary<string, int>();
                foreach (var o in hud.W.Objects) if (o.Kind == ZKind.Robot && o.Owner == me && !o.Destroyed) { var fk = OzHeroSquadView.FaceKey(o); n[fk] = n.TryGetValue(fk, out var c) ? c + 1 : 1; }   // DV108: Alan and Brad are their own kind here
                string best = null; int bn = 0; foreach (var kv in n) if (kv.Value > bn) { best = kv.Key; bn = kv.Value; }
                if (best != null) return best;
            }
            return win ? "grunt" : "psycho";
        }

        void Stat(int i, float sx0, string glyph, string label, float value, System.Func<float, string> fmt, string foot, Color accent)
        {
            var p = Hud.Node("Stat" + i, resultBody).Place(new OzRect(OzAnchor.TC, sx0 + i * (OzLayout.EndStatW + OzLayout.EndStatGap), OzLayout.EndStatY, OzLayout.EndStatW, OzLayout.EndStatH));
            if (OzKit.Available) Hud.Shadow(p, "Panels/panel_md_mask");
            var bg = Hud.Kit(p, "Plate", win ? "EndScreen/stat_plate" : "EndScreen/stat_plate_defeat", new OzRect(0, 0, OzLayout.EndStatW, OzLayout.EndStatH), null);
            if (!OzKit.Available) bg.color = HudStyle.Slate;
            Hud.Icon(p, "Glyph", glyph, 16, 16, 20, accent);
            Hud.Label(p, "Label", label, 11, OzUi.Muted, 0.22f, OzStyle.Plain).At(44, 21, OzH.L, false, 180);
            var v = Hud.Label(p, "Value", fmt(0), 48, OzUi.Ink, -0.01f).At(16, 48, OzH.L, false, 210);
            Hud.Label(p, "Foot", foot, 10, OzUi.Muted, 0.16f, OzStyle.Plain).At(16, 110, OzH.L, false, 210);
            var fl = Hud.Kit(p, "Flash", "Panels/panel_md_mask", new OzRect(0, 0, OzLayout.EndStatW, OzLayout.EndStatH), OzUi.A(win ? OzUi.AmberHi : OzUi.Alert, 0f));
            p.gameObject.AddComponent<CanvasGroup>();
            plates.Add(p); plateValues.Add(v); plateFlash.Add(fl); plateFormat.Add(fmt); plateTarget.Add(value); plateShown.Add(0f);
        }

        OzText ResultSubtitle(string name, string text, float size, Color tint, float tracking, float y)
        {
            var label = Hud.Label(root, name, text, size, tint, tracking);
            label.At(0, y, OzH.C, true, 1400);
            var rect = label.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, 1);
            rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = new Vector2(0, -y);
            return label;
        }

        void BuildResultBody(Team defeatedZod, bool zodDefeat, bool showMatchTable)
        {
            resultBody = root;
            zodArtRect = null;
            zodResultArt = null;
            bool zodVictory = defeatedZod != Team.Neutral;
            if (!zodVictory && !zodDefeat) return;
            const string ResourcesFolder = "OpenZ/Loading/";
            string artPath = zodVictory ? "ZodVictory/" + TeamColors.PortraitKey(defeatedZod) : "ZodDefeat4K";
            var texture = Resources.Load<Texture2D>(ResourcesFolder + artPath);
            if (!texture && zodVictory) texture = Resources.Load<Texture2D>(ResourcesFolder + "ZodVictory4K");
            if (!texture) return;

            const float ArtGap = 20f, MaxArtWidth = 416f;
            resultTop = showMatchTable ? OzLayout.EndMatchTableY : OzLayout.EndStatY;
            float aspect = (float)texture.width / texture.height;
            float artWidth = Mathf.Min(MaxArtWidth, (OzLayout.EndButtonsY + OzLayout.EndButtonH - resultTop) * aspect);
            zodArtExtraWidth = artWidth + ArtGap;
            resultBody = Hud.Node("Illustrated results", root).Anchor(new Vector2(.5f, 1), new Vector2(.5f, 1),
                Vector2.zero, new Vector2(OzLayout.RefW, OzLayout.RefH));
            float artX = (OzLayout.RefW - OzLayout.EndChartW) * .5f - zodArtExtraWidth;
            zodArtRect = Hud.Node("ZOD result art", resultBody).Place(
                new OzRect(OzAnchor.TC, artX, resultTop, artWidth, artWidth / aspect));
            var art = zodArtRect.gameObject.AddComponent<RawImage>();
            art.texture = texture;
            art.raycastTarget = false;
            zodResultArt = zodArtRect.gameObject.AddComponent<CanvasGroup>();
        }

        void LayoutZodResultBody()
        {
            float availableWidth = root.rect.width;
            if (availableWidth <= 0f) return;
            float scale = Mathf.Clamp01((availableWidth - 24f) / (OzLayout.EndChartW + zodArtExtraWidth));
            resultBody.localScale = Vector3.one * scale;
            resultBody.anchoredPosition = new Vector2(zodArtExtraWidth * scale * .5f, -resultTop * (1f - scale));
        }

        void RevealZodResultArt(float alpha, float top)
        {
            if (!zodResultArt) return;
            zodResultArt.alpha = alpha;
            var pos = zodArtRect.anchoredPosition;
            zodArtRect.anchoredPosition = new Vector2(pos.x, top);
        }

        static string BotLabel(ZBotDifficulty difficulty) => $"AI ({ZAiDifficulty.Label(difficulty).ToUpperInvariant()})";

        void BuildMatchTable(float x, (Team team, string name, ZBotDifficulty? difficulty)[] participants,
            Team local, Team winner, Color accent, bool large)
        {
            float width = OzLayout.EndChartW;
            float height = large ? 425 : 220;
            matchTable = Hud.Node("Match statistics", resultBody).Place(new OzRect(OzAnchor.TC, x, OzLayout.EndMatchTableY, width, height));
            Hud.Kit(matchTable, "Plate", "EndScreen/chart_plate", new OzRect(0, 0, width, height), null);
            Hud.Label(matchTable, "Title", "MATCH STATISTICS", 17, accent, 0.08f).At(26, 17);
            Hud.Label(matchTable, "Mission time", "MISSION TIME   " + UnitInfo.Duration((float)game.World.Time), 16, OzUi.Ink, 0.07f)
                .At(width - 26, 17, OzH.R, false, 240);

            var headers = new[] { "PLAYER", "UNITS BUILT", "TERRITORIES", "PEAK", "KILLS", "LOSSES" };
            var columns = new[] { 58f, 395f, 545f, 654f, 767f, 881f };
            for (int i = 0; i < headers.Length; i++)
                Hud.Label(matchTable, headers[i], headers[i], 14, OzUi.Muted, 0.05f, OzStyle.Plain)
                    .At(columns[i], 51, i == 0 ? OzH.L : OzH.C, false, 114);

            var world = game.World;
            var stats = hud.Stats;
            float rowHeight = large ? 34 : participants.Length == 4 ? 35 : 44;
            for (int i = 0; i < participants.Length; i++)
            {
                var (team, name, difficulty) = participants[i];
                var row = Hud.Node(team.ToString(), matchTable).Place(new OzRect(26, 69 + i * rowHeight, width - 52, rowHeight - 3));
                var fill = Hud.Img(row, "Background", i % 2 == 0 ? OzUi.GM950 : OzUi.GM900);
                fill.rectTransform.Fill(); fill.raycastTarget = false;
                var marker = Hud.Img(row, "Team color", OzUi.TeamText(team));
                marker.rectTransform.Place(new OzRect(12, (rowHeight - 3 - 13) * 0.5f, 10, 13));
                marker.raycastTarget = false;
                var safeName = name.Replace('<', '‹').Replace('>', '›');
                if (safeName.Length > 19) safeName = safeName.Substring(0, 18) + "…";
                float mid = (rowHeight - 3) * 0.5f;
                string label = difficulty.HasValue ? BotLabel(difficulty.Value) : safeName + (team == local ? " (YOU)" : "");
                Hud.Label(row, "Name", label, 17, OzUi.Ink, 0f)
                    .At(32, mid, OzH.L, true, 156);
                Hud.Label(row, "Team", TeamColors.Name(team), 13, OzUi.TeamText(team)).At(196, mid, OzH.L, true, 66);
                bool won = winner != Team.Neutral && world.AreAllied(winner, team);
                if (won) Hud.Label(row, "Winner", "WINNER", 13, accent).At(270, mid, OzH.L, true, 78);
                var values = new[] { OpenZMatchStats.Get(stats.Built, team).ToString(),
                    $"{world.Zones.Count(zone => zone.Owner == team)}/{world.Zones.Count}",
                    OpenZMatchStats.Get(stats.PeakZones, team).ToString(),
                    OpenZMatchStats.Get(stats.Kills, team).ToString(),
                    OpenZMatchStats.Get(stats.Losses, team).ToString() };
                for (int col = 0; col < values.Length; col++)
                    Hud.Label(row, headers[col + 1], values[col], 17, OzUi.Ink, 0f, OzStyle.Plain)
                        .At(columns[col + 1] - 26, mid, OzH.C, true, 100);
            }
        }

        System.Collections.IEnumerator BuildSharingPrompt(float cx)
        {
            var match = game.World;
            var archive = Replay.DebugSession.For(game)?.FinishedAnalysis(match);
            var body = resultBody;
            // Wait for compression and any in-game report before offering a one-time send.
            while (archive != null && !archive.IsCompleted) yield return null;
            if (!body || body != resultBody || !game || game.World != match || Replay.DebugReportDelivery.CanShareRecordings)
                yield break;

            System.IO.FileInfo recording = null;
            if (archive != null && archive.IsCompletedSuccessfully)
            {
                if (archive.Result == null) yield break; // Already shared with an in-game report.
                var candidate = new System.IO.FileInfo(archive.Result);
                if (Replay.DebugReportDelivery.CanSendVictory(candidate)) recording = candidate;
            }

            var violet = OzForkOptions.Accent;
            const float width = 1260, top = 978;
            float left = cx - (width + (zodResultArt ? zodArtExtraWidth : 0)) / 2;
            sharingPanel = Hud.Node("Game Analysis", body).Place(new OzRect(OzAnchor.TC, left, top, width, 86));
            Hud.Plate(sharingPanel, "sm");
            Hud.Img(sharingPanel, "Accent", violet).rectTransform.Place(new OzRect(0, 4, 5, 78));
            var title = Hud.Label(sharingPanel, "Title", "HELP MAKE ZOD STRONGER", 19, violet, .08f)
                .At(24, 18, OzH.L, true, 720);
            Hud.Label(sharingPanel, "Explanation", "Your match data helps me see how you beat Zod and improve his tactics.",
                17, OzUi.Ink).At(24, 43, OzH.L, true, 720);
            var message = Hud.Label(sharingPanel, "Scope", recording != null
                ? "Send only this match to Valkognito without changing your settings."
                : "No recording is available. Choose what to save and share next time.",
                16, OzUi.Ink).At(24, 66, OzH.L, true, 720);

            HudButton ActionButton(string label, float x, float w)
            {
                var button = HudButton.Make(body, label, label, new Vector2(w, 50),
                    HudButtonKind.Large, 15, .06f, HudButtonStyle.Normal, true);
                button.Rt.Place(new OzRect(OzAnchor.TC, left + x, top + 18, w, 50));
                button.Priority = 100;
                button.LabelColor = button.SelectedLabelColor = button.SelectedColor = violet;
                button.Refresh();
                buttons.Add(button);
                return button;
            }

            if (recording != null)
            {
                var send = ActionButton("SEND THIS MATCH", 764, 220);
                send.OnClick = _ =>
                {
                    if (!send.Interactable) return;
                    if (!Revealed || OzMotion.Now - skipAt <= 0.3f) { Skip(); return; }
                    bool queued = Replay.DebugReportDelivery.SendVictory(recording);
                    send.Interactable = false;
                    send.Label.Set(queued ? "QUEUED" : "UNAVAILABLE");
                    send.Refresh();
                    if (queued) title.Set("THANK YOU FOR HELPING IMPROVE ZOD");
                    message.Set(queued
                        ? "Only this match is queued for upload. Your settings have not changed."
                        : "This match could not be queued. Your settings have not changed.");
                    OzSfx.Ui(queued ? "ui_confirm" : "ui_cancel");
                };
            }
            var settings = ActionButton("REPORT SETTINGS", 1000, 240);
            settings.OnClick = _ =>
            {
                if (!Revealed || OzMotion.Now - skipAt <= 0.3f) { Skip(); return; }
                OzRecordControls.ResultsLeaving();
                OzSfx.Ui("ui_click");
                OpenZMainMenu.OpenReportSettings();
            };
        }

        void BuildChartToggle(float x)
        {
            var toggle = HudButton.Make(resultBody, "Toggle match statistics", "FORCES OVER TIME",
                new Vector2(242, 36), HudButtonKind.Large, 14, 0.08f, HudButtonStyle.Normal, true);
            toggle.Rt.Place(new OzRect(OzAnchor.TC, x + OzLayout.EndChartW - 268, 809, 242, 36));
            toggle.Priority = 100;
            toggle.OnClick = _ =>
            {
                if (!Revealed || OzMotion.Now - skipAt < 0.3f) { Skip(); return; }
                bool showChart = !chartRt.gameObject.activeSelf;
                matchTable.gameObject.SetActive(!showChart);
                chartRt.gameObject.SetActive(showChart);
                toggle.Label.Set(showChart ? "MATCH STATISTICS" : "FORCES OVER TIME");
                OzSfx.Ui("ui_confirm");
            };
            buttons.Add(toggle);
        }

        void Button(int i, string label, float x, float w, HudButtonStyle style, System.Action act, string tip)
        {
            var b = HudButton.Make(resultBody, "Btn" + label, label, new Vector2(w, OzLayout.EndButtonH), HudButtonKind.Large, style == HudButtonStyle.Primary ? 16 : 15, 0.16f, style, true);
            b.Rt.Place(new OzRect(OzAnchor.TC, x, OzLayout.EndButtonsY, w, OzLayout.EndButtonH));
            b.Priority = 100;                                                                           // the HUD tooltip draws under this canvas: keys are in the hint line
            b.OnClick = c =>
            {
                if (!Revealed || OzMotion.Now - skipAt <= 0.3f) { Skip(); return; }
                OzRecordControls.ResultsLeaving();
                OzSfx.Ui(i == 2 ? "ui_back" : "ui_confirm");
                act();
            };
            b.Rt.gameObject.AddComponent<CanvasGroup>();
            buttons.Add(b);
        }

        bool Revealed => skipped || OzMotion.Now - t0 > 3.45f;
        internal bool PvPReady => IsShown && Revealed;
        internal RectTransform PvPContent => root;
        void Skip() { if (!skipped) { skipAt = OzMotion.Now; OzSfx.Ui("ui_cancel"); } skipped = true; }   // sound_v3

        void HandleKeys()
        {
            var kb = Keyboard.current; var m = Mouse.current;
            if (!Revealed)
            {
                if ((kb != null && (kb.enterKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame)) || (m != null && m.leftButton.wasPressedThisFrame)) Skip();
                return;
            }
            if (kb == null) return;
            int v3f = focus;
            if (kb.leftArrowKey.wasPressedThisFrame) focus = Mathf.Max(0, focus - 1);
            if (kb.rightArrowKey.wasPressedThisFrame || kb.tabKey.wasPressedThisFrame) focus = (focus + 1) % buttons.Count;
            if (focus != v3f) OzSfx.Ui("ui_hover");                                                    // sound_v3
            if (OzMotion.Now - skipAt < 0.3f) return;
            if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) { OzSfx.Ui("ui_click"); buttons[focus].OnClick?.Invoke(default); }
            else if (!OpenZ.Multiplayer.DuelRuntime.Active && kb.rKey.wasPressedThisFrame) { OzSfx.Ui("ui_click"); buttons[0].OnClick?.Invoke(default); }
            else if (kb.escapeKey.wasPressedThisFrame)
            {
                OzSfx.Ui("ui_click");
                buttons[menuButtonIndex].OnClick?.Invoke(default);
            }
        }

        // ------------------------------------------------------------------ reveal timeline (guide 9.13), unscaled seconds from game over
        int endAtFrame;
        float RevealAge => Time.captureDeltaTime>0f ?
            (Time.frameCount-endAtFrame)*Time.captureDeltaTime : OzMotion.Now-t0;
        float T(float at, float dur) => skipped?1f:dur<=0?(RevealAge>=at?1f:0f):Mathf.Clamp01((RevealAge-at)/dur);

        void Animate()
        {
            float now = t0+RevealAge, e = skipped ? 99f : RevealAge;
            OzSoundV3.EndScreen(t0, now - t0, skipped, plates.Count);                                  // sound_v3: band, plates, chart, buttons
            float kdim = OzEase.InOutSine(T(0f, OzMotion.Dur(DimEase, true)));                           // task_endings_fix_v3 (13): ONE ease for the grade + the dim
            if (post != null) post.Weight = kdim;
            if (dimImage) SetA(dimImage, dimTarget * kdim);
            if (zodResultArt) LayoutZodResultBody();
            // 0.30 band opens from its centre line (240 ms); hazard bands slide in (300 ms) and scroll 20 u/s
            float kb = OzEase.OutCubic(T(0.3f, OzMotion.Dur(0.24f)));
            maskBox.sizeDelta = new Vector2(maskBox.sizeDelta.x, Mathf.Lerp(0f, OzLayout.RefH + 400f, kb * kb));
            if (hazardTop)
            {
                float kh = OzEase.OutCubic(T(0.3f, OzMotion.Dur(0.3f)));
                Hazard(hazardTop, 1f, kh, now); Hazard(hazardBottom, -1f, kh, now);                        // no tuple array per frame
            }
            // 0.45 eyebrow chip drops 8 u + fades
            float ke = OzEase.OutCubic(T(0.45f, OzMotion.Dur(OzMotion.Short)));
            eyebrowRt.Place(new OzRect(OzAnchor.TC, OzLayout.RefW * 0.5f - OzLayout.EndChipW * 0.5f, ChipY - 8f * (1f - ke), OzLayout.EndChipW, OzLayout.EndChipH));
            SetGroupAlpha(eyebrowRt, ke);
            // 0.55 stamp: scale 1.6 -> 1 + alpha (easeOutBack 1.4), white flash 90 ms, camera shake; defeat flickers
            float ks = T(0.55f, OzMotion.Dur(OzMotion.Stamp));
            float scale = ks <= 0f ? 1.6f : Mathf.Lerp(1.6f, 1f, OzEase.OutBack(ks, 1.4f));
            wmRoot.localScale = Vector3.one * scale;
            float faceA = Mathf.Clamp01(ks * 3f);
            if (kind == "defeat" && !skipped && !OzMotion.Reduced) { float f = e - 0.55f - 0.22f; if (f > 0f && f < 0.12f) faceA = f < 0.04f ? 1f : f < 0.08f ? 0.3f : 1f; }
            SetA(wmFace, faceA);
            float flash = skipped || ks < 1f ? 0f : 1f - Mathf.Clamp01((e - 0.55f - 0.22f) / 0.09f);
            SetA(wmFlash, ks >= 1f ? flash : 0f);
            if (!shakeDone && ks >= 1f && !skipped)
            {
                shakeDone = true;
                OzSfx.Ui("ui_stamp", 0.8f);
                var ss = PlayerPrefs.GetInt("oz_shake", 1) == 1 && !OzMotion.Reduced;
                if (ss && hud.rts) hud.rts.Shake(win ? 0.15f : 0.25f);
            }
            // 0.60-1.50 glow swells 0 -> 110 -> 60 (of 255); victory: a diagonal sheen sweeps across the word (900 ms)
            float kg = T(0.6f, OzMotion.Dur(0.9f, true));
            float glow = kg < 0.45f ? Mathf.Lerp(0f, 110f, kg / 0.45f) : Mathf.Lerp(110f, 60f, (kg - 0.45f) / 0.55f);
            if (kind == "defeat") glow = kg < 0.5f ? Mathf.Lerp(0f, 100f, kg / 0.5f) : Mathf.Lerp(100f, 60f, (kg - 0.5f) / 0.5f);
            SetA(wmGlow, glow / 255f * 2.2f);
            float ksh = T(0.6f, OzMotion.Dur(0.9f));
            sheen.enabled = win && ksh > 0f && ksh < 1f && sheen.sprite != null;
            if (sheen.enabled) { var w = wmRoot.sizeDelta.x; sheen.rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(-220f, w + 40f, OzEase.InOutSine(ksh)), 0f); }
            // 0.90 subtitle tracks in (+0.5 em -> +0.22 em, alpha)
            float kt = OzEase.OutCubic(T(0.9f, OzMotion.Dur(0.4f)));
            subtitle.Tracking = Mathf.Lerp(0.5f, 0.22f, kt); subtitle.Alpha = kt;
            if (subtitleBotLevels != null) subtitleBotLevels.Alpha = kt;
            // flanking plates with the band
            SetGroupAlpha(flankL, OzEase.OutCubic(T(0.55f, OzMotion.Dur(0.26f, true)))); SetGroupAlpha(flankR, OzEase.OutCubic(T(0.55f, OzMotion.Dur(0.26f, true))));
            // 1.30 stat plates rise 24 u + fade (260 ms, 110 ms stagger); values tick 0 -> final over 900 ms, flash when they land
            for (int i = 0; i < plates.Count; i++)
            {
                float at = 1.3f + 0.11f * i, kp = OzEase.OutCubic(T(at, OzMotion.Dur(0.26f)));
                var r = plates[i]; var home = new OzRect(OzAnchor.TC, OzLayout.RefW * 0.5f - (4 * OzLayout.EndStatW + 3 * OzLayout.EndStatGap) * 0.5f + i * (OzLayout.EndStatW + OzLayout.EndStatGap), OzLayout.EndStatY + 24f * (1f - kp), OzLayout.EndStatW, OzLayout.EndStatH);
                r.Place(home); SetGroupAlpha(r, kp);
                if (i == 0) RevealZodResultArt(kp, r.anchoredPosition.y);
                float kv = OzEase.OutQuart(T(at + 0.1f, OzMotion.Dur(0.9f)));
                float pv = plateTarget[i] * kv;                                                             // format only while the number ticks
                if (pv != plateShown[i]) { if (!skipped && plateFormat[i](pv) != plateFormat[i](plateShown[i])) OzSfx.Ui("ui_count_tick"); plateShown[i] = pv; plateValues[i].Set(OzText.Tab(plateFormat[i](pv))); }
                float kf = T(at + 1.0f, OzMotion.Dur(0.12f, true));
                SetA(plateFlash[i], kf > 0f && kf < 1f ? 0.35f * (1f - kf) : 0f);
            }
            // 2.20 chart plate rises; lines draw left -> right over 1.1 s
            float kc = OzEase.OutCubic(T(2.2f, OzMotion.Dur(0.26f)));
            chartRt.Place(new OzRect(OzAnchor.TC, chartHome.x, chartHome.y + 24f * (1f - kc), chartHome.w, chartHome.h));
            if (matchTable)
            {
                SetGroupAlpha(matchTable, kc);
                var leadingPanel = matchTable.gameObject.activeSelf ? matchTable : chartRt;
                RevealZodResultArt(kc, leadingPanel.anchoredPosition.y);
            }
            SetGroupAlpha(chartRt, kc);
            float reveal = T(2.3f, OzMotion.Dur(1.1f));
            if (!Mathf.Approximately(chart.Reveal, reveal)) { chart.Reveal = reveal; chart.SetVerticesDirty(); }
            // 3.20 buttons fade in (200 ms, 60 ms stagger); focus on CONTINUE / RETRY
            AnimateScore();                                                                              // 2.45 the score strip (OpenZEndScreen.Score.cs)
            for (int i = 0; i < buttons.Count; i++) SetGroupAlpha(buttons[i].Rt, T(3.2f + 0.06f * i, OzMotion.Dur(0.2f, true)));
            float kbtn = T(3.2f, OzMotion.Dur(0.2f, true));
            if (focusRing)
            {
                var fb = buttons[Mathf.Clamp(focus, 0, buttons.Count - 1)].Rt;
                focusRing.rectTransform.anchorMin = fb.anchorMin; focusRing.rectTransform.anchorMax = fb.anchorMax; focusRing.rectTransform.pivot = fb.pivot;
                focusRing.rectTransform.anchoredPosition = fb.anchoredPosition + new Vector2(-4, 4); focusRing.rectTransform.sizeDelta = fb.sizeDelta + new Vector2(8, 8);
                SetA(focusRing, kbtn * (0.75f + 0.25f * Mathf.Sin(now * 4f)));
            }
            hint.Alpha = kbtn;
            if (sharingPanel) SetGroupAlpha(sharingPanel, kbtn);
            if (lobbyCountdown != null) SetGroupAlpha((RectTransform)lobbyCountdown.rectTransform.parent, kbtn);
        }

        static void Hazard(RawImage hz, float dir, float kh, float now)
        {
            if (!hz) return;
            hz.color = OzUi.A(Color.white, kh);
            hz.rectTransform.anchoredPosition = new Vector2(dir * (1f - kh) * -600f, hz.rectTransform.anchoredPosition.y);
            if (hz.texture) { var uv = hz.uvRect; uv.x = (dir * now * 20f * 2f / hz.texture.width) % 1f; hz.uvRect = uv; }   // 20 u/s, opposite directions
        }

        static int NiceStep(float raw, int[] steps) { foreach (var st in steps) if (st >= raw) return st; return steps[steps.Length - 1]; }
        static void SetA(Graphic g, float a) { if (!g) return; var c = g.color; if (Mathf.Abs(c.a - a) > 0.003f) { c.a = a; g.color = c; } }
        static void SetGroupAlpha(RectTransform rt, float a) { var cg = rt ? rt.GetComponent<CanvasGroup>() : null; if (!cg && rt) cg = rt.gameObject.AddComponent<CanvasGroup>(); if (cg && Mathf.Abs(cg.alpha - a) > 0.003f) cg.alpha = a; }

        void OnDestroy()
        {
            if (IsShown) OzRecordControls.ResultsLeaving();
            post?.Destroy(); AnyShown = false;
        }
    }
}
