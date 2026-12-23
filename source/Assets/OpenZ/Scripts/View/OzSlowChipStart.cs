                                                                                                             
                                                                                                                                    
                                                                                                                             
                                                             
                                                                                                                              
                                        
                                                                                                                                      
                                                                                                                                                
                                                                                                                           
                                                                                                             
                                                                                                                                      
                                                                                                                                      
                                                                                                                                     
                                                                                                                                     
                                                                                                                                  
                                                                                                                                   
                                                                                                                                  
                                                                                                                                 
                                                                                                                     
                                                                                                                              
                                                                                           
                                                                                                                           
                                                                                                                                     
                                                                                                                                  
                    
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

namespace OpenZ
{
    public static class OzSlowChipStart
    {
                                                                                                                                             
        public const string MarkKey = "oz_slow_chip_start_v1";
        /// <summary>The LIGHTEST FOR SLOW PCS rows that still hold the value this start gave them (bit i = RowKeys[i]); 0 / not there = none.</summary>
        public const string RowsKey = "oz_slow_chip_rows_v1";
        const string Tag = "[OpenZ Settings]";
        public const string Chosen = "GRAPHICS QUALITY LOW, LIGHTEST FOR SLOW PCS on, 3D PICTURE SOFTEST and FRAME RATE LIMIT 30";   // 1.5 kit issue8_slow_chip_picture: 3D PICTURE SOFTEST

        /// <summary>The seven saved settings (1.5 kit issue8_slow_chip_picture: + 3D PICTURE SOFTEST = 2, Keys[5]) of the choice and their values (LOW = 2; shadows off, ambient occlusion off, trees lightest,
        /// wrecks light = the four rows of LIGHTEST FOR SLOW PCS; frame rate limit 30).</summary>
        public static readonly string[] Keys = { OzQuality.Pref, OzLightRows.ShadowsPref, OzLightRows.AoPref, OzLightRows.TreesPref, OzLightRows.WrecksPref, OzLowPicture.Pref, OzFpsCap.CapPref };   // 1.5 kit issue8_slow_chip_picture: + 3D PICTURE (Keys[5])
        public static readonly int[] Pick = { 2, 1, 1, 2, 1, OzLowPicture.Softest, 30 };

                                                                                                                                                                                                           
                                                                                                                                 
        public static readonly string[] RowKeys = { OzLightRows.ShadowsPref, OzLightRows.AoPref, OzLightRows.TreesPref, OzLightRows.WrecksPref, OzLowPicture.Pref };   // 1.5 kit issue8_slow_chip_picture: + 3D PICTURE (bit 4 = 16, Keys[5])
        public static readonly string[] RowDefaults = { "SHADOWS on", "AMBIENT OCCLUSION on", "TREES AND PLANTS FULL", "WRECKS AND DEBRIS FULL", "3D PICTURE SHARP" };
        public const int AllRows = 31, LowLevel = 2;

        public enum Step { Nothing, Pick, TakeBack, PlayersOwn }

                                                                                                 
        public static bool IsSlowChip(string name)
        {
            string n = (name ?? "").ToLowerInvariant();
            if (n.Length == 0) return false;
            foreach (var s in new[] { "llvmpipe", "lavapipe", "softpipe", "swiftshader", "microsoft basic render" }) if (n.Contains(s)) return true;
            if (n.Contains("nvidia") || n.Contains("geforce")) return false;
            if (n.Contains("intel")) return !Regex.IsMatch(n, @"\barc\b");
            if (n.Contains("radeon"))
            {
                if (Regex.IsMatch(n, @"\brx\b|\bpro\b|firepro|\b[5-9]\d\dm\b")) return false;
                return n.Contains("vega") || Regex.IsMatch(n, @"radeon(\(tm\))?\s+(r[2-7]\s+)?graphics");
            }
            return false;
        }

                                                                                                                                       
                                                                             
        public static Step Decide(int mark, bool slow, bool anySaved, bool asPicked)
        {
            if (mark <= 0) return !slow ? Step.Nothing : anySaved ? Step.PlayersOwn : Step.Pick;
            if (mark == 1) return !asPicked ? Step.PlayersOwn : slow ? Step.Nothing : Step.TakeBack;
            return Step.Nothing;
        }

                                                                                                                                             
        /// <summary>The rows of `rows` (bits) that still hold the value this start gave them; a row with another value is the player's.
        /// values: the four rows' saved values in RowKeys order.</summary>
        public static int StillChosen(int rows, int[] values)
        {
            int m = 0;
            for (int i = 0; i < RowKeys.Length; i++)
                if ((rows & (1 << i)) != 0 && values != null && i < values.Length && values[i] == Pick[i + 1]) m |= 1 << i;
            return m;
        }

                                                                                                                                          
        public static int GoBack(int rows, int quality) => Mathf.Clamp(quality, 0, 2) == LowLevel ? 0 : rows & AllRows;

                                                                                                                    
        public static string Names(int rows)
        {
            var l = new List<string>();
            for (int i = 0; i < RowKeys.Length; i++) if ((rows & (1 << i)) != 0) l.Add(RowDefaults[i]);
            return string.Join(", ", l);
        }

                                                                                                                                         
                                                                                                                                     
                                                                                                                                       
                                                                      
        public static int Settle(OzPrefsMirror.IStore s, out int left)
        {
            left = 0;
            int rows = s.GetInt(RowsKey, 0) & AllRows;
            if (rows == 0) return 0;
            var values = new int[RowKeys.Length];
            for (int i = 0; i < RowKeys.Length; i++) values[i] = s.GetInt(RowKeys[i], 0);
            rows = StillChosen(rows, values);
            int back = GoBack(rows, s.GetInt(OzQuality.Pref, 0));
            for (int i = 0; i < RowKeys.Length; i++) if ((back & (1 << i)) != 0) s.SetInt(RowKeys[i], 0);
            left = rows & ~back;
            if (s.GetInt(RowsKey, 0) != left) s.SetInt(RowsKey, left);
            return back;
        }

        sealed class Engine : OzPrefsMirror.IStore
        {
            public bool Has(string key) => PlayerPrefs.HasKey(key);
            public int GetInt(string key, int fallback) => PlayerPrefs.GetInt(key, fallback);
            public float GetFloat(string key, float fallback) => PlayerPrefs.GetFloat(key, fallback);
            public string GetString(string key, string fallback) => PlayerPrefs.GetString(key, fallback);
            public void SetInt(string key, int v) => PlayerPrefs.SetInt(key, v);
            public void SetFloat(string key, float v) => PlayerPrefs.SetFloat(key, v);
            public void SetString(string key, string v) => PlayerPrefs.SetString(key, v);
        }

        /// <summary>The one Player.log line when rows go back (live or at a start).</summary>
        public static string BackLine(int quality, int back) =>
            $"{Tag} GRAPHICS QUALITY {OzQuality.Names[Mathf.Clamp(quality, 0, 2)]}: the LIGHTEST FOR SLOW PCS rows the slow graphics chip start chose for LOW are back on their defaults ({Names(back)}); a row the player set himself keeps his value";

                                                                                       
                                                                                                                                        
        static int liveRows;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { liveRows = 0; }

        public static void Run()
        {
            if (Application.isEditor || Application.platform == RuntimePlatform.OSXPlayer) return;
            foreach (var a in Environment.GetCommandLineArgs())
            {
                if (a.Equals("-take", StringComparison.OrdinalIgnoreCase) || a.Equals("-batchmode", StringComparison.OrdinalIgnoreCase)) return;
                if (a.StartsWith("-oz", StringComparison.OrdinalIgnoreCase) && !a.Equals("-oz-api-restart", StringComparison.OrdinalIgnoreCase)) return;
            }
            string chip = SystemInfo.graphicsDeviceName ?? "";
            bool slow = IsSlowChip(chip), any = false, asPicked = true;
            for (int i = 0; i < Keys.Length; i++)
            {
                if (PlayerPrefs.HasKey(Keys[i])) any = true;
                if (PlayerPrefs.GetInt(Keys[i], int.MinValue) != Pick[i]) asPicked = false;
            }
            switch (Decide(PlayerPrefs.GetInt(MarkKey, 0), slow, any, asPicked))
            {
                case Step.Pick:
                    for (int i = 0; i < Keys.Length; i++) PlayerPrefs.SetInt(Keys[i], Pick[i]);
                    PlayerPrefs.SetInt(MarkKey, 1); PlayerPrefs.SetInt(RowsKey, AllRows); PlayerPrefs.Save();
                    Debug.Log($"{Tag} first start on a slow graphics chip ({chip}): {Chosen} chosen and saved; the LIGHTEST FOR SLOW PCS rows belong to LOW (a higher GRAPHICS QUALITY puts them back on their defaults); change them any time in OPTIONS > GRAPHICS");
                    break;
                case Step.TakeBack:
                    foreach (var k in Keys) PlayerPrefs.DeleteKey(k);
                    PlayerPrefs.DeleteKey(MarkKey); PlayerPrefs.DeleteKey(RowsKey); PlayerPrefs.Save();
                    Debug.Log($"{Tag} the game now runs on {chip}: the settings chosen for the slow graphics chip ({Chosen}) are back on their defaults");
                    break;
                case Step.PlayersOwn:
                    PlayerPrefs.SetInt(MarkKey, 2); PlayerPrefs.Save();
                    Debug.Log($"{Tag} slow graphics chip start: the player has his own graphics settings, nothing is chosen for him{(slow ? " (" + chip + ")" : "")}");
                    break;
            }
                                                                                                                                           
                                                                                                                                      
                               
            int had = PlayerPrefs.GetInt(RowsKey, 0);
            int back = Settle(new Engine(), out liveRows);
            if (back != 0 || had != PlayerPrefs.GetInt(RowsKey, 0)) PlayerPrefs.Save();
            if (back != 0) Debug.Log(BackLine(PlayerPrefs.GetInt(OzQuality.Pref, 0), back));
        }

                                                                                                                                                                 
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Host()
        {
            if (liveRows == 0 || Application.isEditor) return;
            var go = new GameObject("OzSlowChipWatch") { hideFlags = HideFlags.HideInHierarchy };
            UnityEngine.Object.DontDestroyOnLoad(go);
            go.AddComponent<OzSlowChipWatch>();
        }

        static readonly int[] live = new int[5];                                                                                          

                                                                                                                                           
                                                                                                                                          
                                                                      
        internal static bool Tick()
        {
            if (liveRows == 0) return false;
            live[0] = OzLightRows.ShadowsOn ? 0 : 1; live[1] = OzLightRows.AoOn ? 0 : 1; live[2] = OzLightRows.Trees; live[3] = OzLightRows.WrecksLight ? 1 : 0; live[4] = OzLowPicture.Value;   // 1.5 kit issue8_slow_chip_picture
            int now = StillChosen(liveRows, live);
            int q = OzQuality.Level, back = GoBack(now, q);
            if (now == liveRows && back == 0) return true;
            for (int i = 0; i < RowKeys.Length; i++) if ((back & (1 << i)) != 0) PlayerPrefs.SetInt(RowKeys[i], 0);
            liveRows = now & ~back;
            PlayerPrefs.SetInt(RowsKey, liveRows); PlayerPrefs.Save();
            if (back != 0) { OzLightRows.Reload(); OzLowPicture.Reload(); Debug.Log(BackLine(q, back)); }   // 1.5 kit issue8_slow_chip_picture: 3D PICTURE back to SHARP too (OzLowScale follows the next frame)
            return liveRows != 0;
        }
    }

    /// <summary>Follows OPTIONS while a LIGHTEST FOR SLOW PCS row still holds the value the slow graphics chip start chose for LOW (made by
    /// OzSlowChipStart; gone once no such row is left).</summary>
    public sealed class OzSlowChipWatch : MonoBehaviour
    {
        void Update() { if (!OzSlowChipStart.Tick()) Destroy(gameObject); }
    }
}
