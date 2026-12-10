// OpenZ (GPL-3.0) - version 1.6, kit menu16_winter_flybys: a level whose first clip (<id>_preview) is its CARD's own clip.
// Level 10 joined the main menu's flyby rotation with its three winter flybys (<id>_preview_2 .. _4, with sound). Its card clip
// (L10_preview: the silent 20 s card flyby of 2 Dec, owner N32 "those cards are supposed played without sound") stays the card's: the
// level select's L10 card plays only it, the main menu never does. One player per level as before; the player takes the clip of the
// place it is shown in (the menu's SwitchBg calls ForCard before a play), so the same frame texture, the queue of first prepares, the
// light / Linux copies and the stall guard all stay as they are. A level not on CardOnlyLevels, or one with a single clip: unchanged.
using UnityEngine;
using UnityEngine.Video;

namespace OpenZ
{
    public sealed partial class OzLevelPreview
    {
        /// <summary>Levels whose &lt;id&gt;_preview clip plays on the level card only (the main menu plays their &lt;id&gt;_preview_2 .. _9).</summary>
        public static readonly string[] CardOnlyLevels = { OzWinterFlybys.Level };
        VideoClip cardClip, cardClipWas;                                                                // cardClipWas: the full card clip after a switch to its light twin (it may still be on screen)
        /// <summary>This level keeps a card-only clip out of its menu flybys.</summary>
        public bool HasCardClip => cardClip != null;
        /// <summary>The level has a flyby for the main menu: a card-only level only when its card clip was split off (at least one
        /// &lt;id&gt;_preview_2 .. _9 besides it; with only the card clip left, its list would hand the menu the silent card clip).</summary>
        public bool HasMenuFlybys => clips.Count > 0 && (System.Array.IndexOf(CardOnlyLevels, Level) < 0 || cardClip != null);
        bool IsCard(VideoClip c) => c != null && (c == cardClip || c == cardClipWas);
        /// <summary>The name of the flyby this level plays in the main menu now (its current menu clip; "" = none).</summary>
        public string MenuClipName => clips.Count > 0 ? clips[Mathf.Clamp(clipIx, 0, clips.Count - 1)].name : "";
        /// <summary>The player holds the card's own clip now (the main menu must not play it).</summary>
        public bool OnCardClip => cardClip != null && Player != null && IsCard(Player.clip);
        /// <summary>The player already holds a clip for this place: the card in the level select (card) or the main menu (!card).</summary>
        public bool Holds(bool card) => cardClip == null || !VideoOk || clips.Count == 0 || IsCard(Player.clip) == card;

        /// <summary>Called by the main menu before it plays this level: the card clip for the level select's card, the level's current menu
        /// flyby for the main menu. A switch stops the player, takes the clip and prepares it (the menu shows the still until its first
        /// frame, as at any first start); t &gt;= 0 is applied once the clip is prepared (the card starts at its poster time).</summary>
        public void ForCard(bool card, double t)
        {
            if (Holds(card)) return;
            var want = card ? cardClip : clips[Mathf.Clamp(clipIx, 0, clips.Count - 1)];
            if (queued) { Player.clip = want; SizeFrame(want); ApplyAudio(); return; }                      // its first prepare has not started: it prepares this clip at its turn
            Player.Stop(); Player.clip = want; SizeFrame(want); ApplyAudio();
            if (t >= 0)
            {
                VideoPlayer.EventHandler seek = null;
                seek = v => { v.prepareCompleted -= seek; if (v.clip == want && v.canSetTime) v.time = v.length > 0 ? System.Math.Min(t, System.Math.Max(0, v.length - 0.5)) : t; };
                Player.prepareCompleted += seek;
            }
            StartPrepare();
            Debug.Log($"[OpenZ Menu] preview {Level}: {(card ? "the card's own clip" : "the main menu's flyby")} {want.name} ({want.width}x{want.height}, {want.frameRate:0.##} fps)");
        }

        /// <summary>Main view, every menu frame (UI/OpenZMainMenu.WinterFlybys.cs): a hidden player still holding the card clip (the card was
        /// looked at in the level select) takes its menu flyby back and prepares it, so its next turn in the rotation is a clean cut.
        /// Never within 1 s of a play or a pause (its picture may still fade out).</summary>
        public void MenuClipBackIfHidden()
        {
            if (!OnCardClip || !VideoOk || Player.isPlaying) return;
            if (Time.unscaledTime - pausedAt < 1f || Time.unscaledTime - playCalledAt < 1f) return;
            ForCard(false, -1);
        }

        /// <summary>Takes the card clip out of the menu list at Create (only when the level has menu flybys besides it).</summary>
        void SplitCardClip()
        {
            if (System.Array.IndexOf(CardOnlyLevels, Level) < 0 || clips.Count < 2) return;
            cardClip = clips[0]; clips.RemoveAt(0);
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
