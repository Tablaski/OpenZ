// OpenZ (GPL-3.0). Mission cards own the base preview and faction cuts.
// Only the numbered menu edits can play in the home rotation.
using UnityEngine;
using UnityEngine.Video;

namespace OpenZ
{
    public sealed partial class OzLevelPreview
    {
        /// <summary>Levels whose &lt;id&gt;_preview clip plays on the level card only (the main menu plays their &lt;id&gt;_preview_2 .. _9).</summary>
        public static readonly string[] CardOnlyLevels = OpenZMainMenu.MenuFlybyLevels;
        VideoClip cardClip, cardClipWas;                                                                // cardClipWas: the full card clip after a switch to its light twin (it may still be on screen)
        /// <summary>This level keeps a card-only clip out of its menu flybys.</summary>
        public bool HasCardClip => cardClip != null || redCut || blueCut;
        public bool HasMenuFlybys => !selectionOnly && clips.Count>0 && System.Array.IndexOf(CardOnlyLevels,Level)>=0;
        // The silent campaign cuts are separate from the main menu shuffle
        // and from the mission intro. Load just the side and mission in use.
        VideoClip redCut,blueCut,selectedCut;
        Texture blueStill;
        bool triedRed,triedBlue,triedStill,selectionOnly,silentCards;

        Texture redStill;
        bool triedRedStill;
        bool VolcanoCard => Level=="L07" && !OzCaldera.UseOriginal;
        bool NewWall => Level=="L10" && !OzFrontier.UseOldWall;
        public string CardKey => VolcanoCard ? "L07_v2" : NewWall ? "L10_v2" : Level;
        internal bool HasMissionStill => VolcanoCard || OzVolcanic.IsCaldera(Level) || OzFrontier.Enabled(Level);
        public Texture LandingPoster
        {
            get
            {
                if (!triedRedStill)
                {
                    triedRedStill=true;
                    if (Level=="L01" || Level=="L02" || Level=="L03" || Level=="L04" ||
                        Level=="L16" || Level=="L17" || Level=="L18" || Level=="L20" || HasMissionStill)
                        redStill=Resources.Load<Texture2D>(MenuPath+CardKey+"_red_card");
                }
                return redStill ? redStill : legacyPoster;
            }
        }

        public Texture BluePoster
        {
            get
            {
                if (!triedStill)
                {
                    triedStill=true;
                    blueStill=Resources.Load<Texture2D>(MenuPath+CardKey+"_blue_card");
                    if (!blueStill) Debug.LogWarning("[OpenZ Menu] Missing Blue picture "+CardKey+"_blue_card");
                }
                // A missing faction image must never show the opposing force.
                return blueStill;
            }
        }

        bool IsCard(VideoClip c) => c && (c==cardClip || c==cardClipWas || c==blueCut || c==redCut);
        VideoClip OrderClip(bool blue)
        {
            if (blue)
            {
                if (!triedBlue)
                {
                    triedBlue=true;
                    blueCut=LoadClip(CardKey+"_blue_select", OzMenuVideo.UseLight);
                }
                return blueCut;
            }
            if (!triedRed)
            {
                triedRed=true;
                if (Level=="L01" || Level=="L02" || Level=="L03" || Level=="L04" ||
                        Level=="L16" || Level=="L17" || Level=="L18" || Level=="L20" || HasMissionStill)
                    redCut=LoadClip(CardKey+"_red_select", OzMenuVideo.UseLight);
            }
            return redCut;
        }

        public bool ChooseOrder(bool inSelect,bool blue)
        {
            selectedCut=inSelect ? OrderClip(blue) : null;
            return selectedCut;
        }

        public void SilentCards(bool on)
        {
            if (silentCards==on) return;
            silentCards=on;
            if (Player && Player.TryGetComponent<AudioSource>(out var s)) s.mute=on;
        }

        // L20 has no general menu rotation. Its player exists only on the
        // selection screen, never as a replacement in the menu's rotation.
        VideoClip SelectionBase()
        {
            if (Level!="L20" && !HasMissionStill) return null;
            var first=OrderClip(false);
            if(!first) first=OrderClip(true);
            if(first)
            {
                selectionOnly=true;
                clips.Add(first);
            }
            return first;
        }
        /// <summary>The name of the flyby this level plays in the main menu now (its current menu clip; "" = none).</summary>
        public string MenuClipName => clips.Count > 0 ? clips[Mathf.Clamp(clipIx, 0, clips.Count - 1)].name : "";
        /// <summary>The player holds the card's own clip now (the main menu must not play it).</summary>
        public bool OnCardClip => Player != null && IsCard(Player.clip);
        /// <summary>The player already holds a clip for this place: the card in the level select (card) or the main menu (!card).</summary>
        VideoClip Wanted(bool card)
        {
            if (card && selectedCut) return selectedCut;
            if (card && cardClip) return cardClip;
            return clips[Mathf.Clamp(clipIx,0,clips.Count-1)];
        }

        public bool Holds(bool card)
        {
            if (!VideoOk || clips.Count==0) return true;
            if (card && selectedCut) return Player.clip==selectedCut;
            if (card && cardClip) return Player.clip==cardClip || Player.clip==cardClipWas;
            return selectionOnly ? Player.clip==clips[0] : !IsCard(Player.clip);
        }

        /// <summary>Called by the main menu before it plays this level: the card clip for the level select's card, the level's current menu
        /// flyby for the main menu. A switch stops the player, takes the clip and prepares it (the menu shows the still until its first
        /// frame, as at any first start); t &gt;= 0 is applied once the clip is prepared (the card starts at its poster time).</summary>
        public void ForCard(bool card, double t)
        {
            if (Holds(card)) return;
            var want = Wanted(card);
            if (queued) { Player.clip = want; SizeFrame(want); ApplyAudio(); return; }                      // its first prepare has not started: it prepares this clip at its turn
            Player.Stop(); Player.clip = want; SizeFrame(want); ApplyAudio();
            // PlayFrom owns the seek after preparation. A hidden swap does not seek.
            StartPrepare();
            Debug.Log($"[OpenZ Menu] preview {Level}: {(card ? "the card's own clip" : "the main menu's flyby")} {want.name} ({want.width}x{want.height}, {want.frameRate:0.##} fps)");
        }

        /// <summary>Main view, every menu frame (UI/OpenZMainMenu.WinterFlybys.cs): a hidden player still holding the card clip (the card was
        /// looked at in the level select) takes its menu flyby back and prepares it, so its next turn in the rotation is a clean cut.
        /// Never within 1 s of a play or a pause (its picture may still fade out).</summary>
        public void MenuClipBackIfHidden()
        {
            if (!HasMenuFlybys || !OnCardClip || !VideoOk || Player.isPlaying) return;
            if (Time.unscaledTime - pausedAt < 1f || Time.unscaledTime - playCalledAt < 1f) return;
            ForCard(false, -1);
        }
        /// <summary>ToLight for the card clip: its light twin, loaded in the background; a missing twin keeps the full clip.</summary>
        void ToLightCard()
        {
            if (cardClip == null || cardClip.name.EndsWith(OzMenuVideo.Suffix) || cardClip.name.EndsWith(OzMenuVideo.LinuxSuffix)) return;
            var req = Resources.LoadAsync<VideoClip>(MenuPath + cardClip.name + OzMenuVideo.Suffix);
            req.completed += _ => { if (req.asset is VideoClip v && Player != null) { cardClipWas = cardClip; cardClip = v; } };
        }
    }
}
