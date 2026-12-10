// OpenZ (GPL-3.0) - version 1.6, kit l10_start_shuttle (BATCH lane 2 Dec): the view side of level 10's SHUTTLE box ship
// (Sim/ZWorld.L10StartShuttle.cs). Called by the red intro's stage (OzL10BriefingStage): FilmHide as the stage is built (the film's own
// ship is the only one on screen; the approved film is not changed by a frame), HandBack at the stage's end (the box ship stands on its spot).
using System;
using UnityEngine;
using OpenZ.Sim;

namespace OpenZ
{
    public static class OzL10StartShuttle
    {
        public static string Last = "";

        /// <summary>Counted check: the world's box ship now (why, made, the shuttles of each team on the map, the playable one).</summary>
        public static string Now
        {
            get
            {
                var W = ZGame.I ? ZGame.I.World : null; if (W == null) return "no world";
                int red = 0, blue = 0; foreach (var o in W.Objects) if (o != null && o.IsShuttle && !o.Destroyed) { if (o.Owner == Team.Red) red++; else if (o.Owner == Team.Blue) blue++; }
                return $"box ship {(W.L10FortShuttle != null ? "#" + W.L10FortShuttle.Id : "none")} ({W.L10ShuttleWhy}), made {W.L10ShuttlesMade}, hidden {W.L10ShuttleHidden}, shuttles red {red} blue {blue}, playable {(W.PlayableShuttle != null ? "#" + W.PlayableShuttle.Id : "none")}";
            }
        }

        public static void FilmHide(ZGame game)
        {
            try
            {
                var W = game ? game.World : null; if (W == null) return;
                int id = W.L10FilmHide(); if (id < 0) return;
                var pi = UnityEngine.Object.FindFirstObjectByType<PlayerInput>(); if (pi) pi.Selection.RemoveAll(x => x != null && x.Id == id);
                if (game.Views.TryGetValue(id, out var uv)) { game.Views.Remove(id); if (uv) { uv.gameObject.SetActive(false); UnityEngine.Object.Destroy(uv.gameObject); } }
                Last = $"box ship #{id} left for the intro"; Debug.Log("[OpenZ L10 shuttle] " + Last);
            }
            catch (Exception e) { Debug.LogException(e); }
        }

        public static void HandBack(ZGame game)
        {
            try
            {
                var W = game ? game.World : null; if (W == null) return;
                var s = W.L10HandBack();
                if (s == null) { if (W.L10ShuttleWhy.StartsWith("no free")) Debug.LogWarning("[OpenZ L10 shuttle] hand-back: " + W.L10ShuttleWhy); return; }
                var v = OzPlayableShuttle.SpawnView(game, s);
                if (v) OzShuttleEmptyLook.Ensure(v);
                Last = $"hand-back: box ship #{s.Id} of {s.Owner} at {W.L10ShuttleWhy}, view {(v ? "made" : "MISSING")}"; Debug.Log("[OpenZ L10 shuttle] " + Last);
            }
            catch (Exception e) { Debug.LogException(e); }
        }
    }
}
