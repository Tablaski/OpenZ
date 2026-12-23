// OpenZ, GPL-3.0
// L04 Blue's departure reuses the L01 arrivals cast at the outbound gate. It is never
// part of the shuffle. A duration query prepares only the audio and cues.
using System;
using UnityEngine;

namespace OpenZ
{
    public sealed partial class OzBlueCameo
    {
        internal const string DepartureId = "L04BE";
        ResultPair departurePlan;

        ResultPair PlanDeparture()
        {
            if (departurePlan != null) return departurePlan.finished ? null : departurePlan;
            const string path = DesertPath + DepartureId;
            try
            {
                var clip = Resources.Load<AudioClip>(path);
                var sheet = Resources.Load<TextAsset>(path + "_Cues");
                var data = sheet ? JsonUtility.FromJson<DesertSheet>(sheet.text) : null;
                if (!clip || data?.captions == null || data.captions.Length != 3 ||
                    Mathf.Abs(clip.length - data.duration) > .10f)
                    throw new InvalidOperationException("Missing departure audio or cues");
                var lines = new OzBlueLine[data.captions.Length];
                float previous = 0f;
                for (int i=0; i<lines.Length; i++)
                {
                    var c = data.captions[i];
                    string actor = i!=1 ? "Officer" : "Evil Zod";
                    if (c == null || string.IsNullOrEmpty(c.line) || c.role != actor ||
                        c.start < previous - .001f || c.end <= c.start || c.end > clip.length + .10f)
                        throw new InvalidOperationException("Invalid departure cue " + i);
                    lines[i] = new OzBlueLine
                    {
                        text = c.line, start = c.start, end = c.end,
                        who = i != 1 ? OzPassport01.Officer : OzBlueScenes.EvilZod
                    };
                    previous = c.end;
                }
                if (clip.loadState == AudioDataLoadState.Unloaded) clip.LoadAudioData();
                if (clip.loadState == AudioDataLoadState.Failed)
                    throw new InvalidOperationException("Cannot decode departure voice");
                var track = new DesertTrack
                {
                    clip = clip,
                    scene = new OzBlueScene
                    {
                        id = DepartureId, voice = path, length = data.duration, preroll = 1.743f, tail = 9.93f - data.duration,
                        lines = lines, beats = Array.Empty<OzBlueBeat>(), words = Array.Empty<OzBlueWord>()
                    }
                };
                track.Analyze();
                departurePlan = new ResultPair { level="L04", id="Departures", outro=track };
                return departurePlan;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"{Tag} Blue L04 using standard ending. {e.Message}");
                return null;
            }
        }

        bool TryDeparture(ref ZodLayout lay)
        {
            bool gift = departurePlan?.outro?.scene?.id == GiftId;
            OzEvilStage airport = null;
            try
            {
                airport = OzEvilStage.CreateCustoms(transform, game, gift);
                airport.SetLive(false);
                if (!gift) airport.PrepareGate();
            }
            catch (Exception e)
            {
                if (airport)
                {
                    airport.gameObject.SetActive(false);
                    Destroy(airport.gameObject);
                }
                Debug.LogWarning($"{Tag} Cannot open departures. Keeping HQ. {e.Message}");
                return false;
            }
            if (stage)
            {
                stage.SetLive(false);
                stage.gameObject.SetActive(false);
                UnloadStage();
            }
            stage = airport;
            lay.eyebrow = gift ? "TERMINAL GIFTS" : "PASSPORT CONTROL";
            lay.channel = gift ? "GATE Z · 08" : "DEPARTURES · 01";
            return true;
        }
    }
}
