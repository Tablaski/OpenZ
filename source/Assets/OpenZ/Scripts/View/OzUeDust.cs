using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                                
                                                                                                                                                 
                                                                                                                                                  
                                                                     
                            
                                                                                                                                               
                                                                                                                                             
                                                                                                                                             
                         
                                                                                                                                 
                                                                                                                                                            
                                                                                                                                
               
                                                                                                                                            
                                                                                                                                            
                                                                      
                  
    public static class OzUeDust
    {
        /// <summary>Master switch (false = the Unit editor as before: no prints, no dust).</summary>
        public static bool On = true;
        /// <summary>The floor styles that look like ground (OzUeBackdrop.Names): 11 Desert dunes, 10 Snow field.</summary>
        public const int DunesStyle = 11, SnowStyle = 10;
        /// <summary>1.6 kit ue16_arctic_backdrop: the floor kind of 13 Arctic (level 10's snow with its trail picture: View/OzUeArctic.cs). Its own kind, so
        /// going to or from Snow field wipes the prints (the two draw them differently).</summary>
        public const int ArcticKind = 3;
        public const float SandPrint = 1f, SandDust = 1f, SnowPrint = 0.85f, SnowDust = 0.6f;
        /// <summary>Ground higher than this (m) is a platform deck or an obstacle, not the floor.</summary>
        public const float DeckM = 0.25f;
        /// <summary>Counters for the Play check.</summary>
        public static int Clears, Queries;

        /// <summary>TrackSurface's queries are the Unit editor's (only while the editor is open).</summary>
        public static bool Here => On && OzUnitEditor.Active;
        /// <summary>TrackMarks.Ensure: the playground hosts the prints and the dust (the scene is the playground).</summary>
        public static bool HostsTracks => On && OzUeHooks.NoGroundDressing;

        /// <summary>0 none (a dark floor), 1 sand, 2 snow.</summary>
        public static int Kind(int style) => style == DunesStyle ? 1 : style == SnowStyle ? 2 : OzUeArctic.On && style == OzUeArctic.Style ? ArcticKind : 0;   // 1.6 kit ue16_arctic_backdrop: 3 = Arctic
        public static int KindNow => Kind(OzUeBackdrop.Style);

        static bool Deck(float x, float z) { var g = ZGame.I; return g && g.GroundY(x, z) > DeckM; }

        /// <summary>TrackSurface.MarkStrength in the Unit editor.</summary>
        public static float Mark(float x, float z)
        {
            int k = KindNow; Queries++;
            if (k == 0 || Deck(x, z)) return 0f;
            return k == 1 ? SandPrint : k == ArcticKind ? OzUeArctic.PrintStrength : SnowPrint;   // 1.6 kit ue16_arctic_backdrop: Arctic = level 10's snow (print 1)
        }

        /// <summary>TrackSurface.DustStrength in the Unit editor.</summary>
        public static float Dust(float x, float z)
        {
            int k = KindNow; Queries++;
            if (k == 0) return 0f;
            float s = k == 1 ? SandDust : k == ArcticKind ? OzUeArctic.DustStrength : SnowDust;     // 1.6 kit ue16_arctic_backdrop: Arctic = level 10's snow (dust 1)
            return Deck(x, z) ? s * (TrackMarks.I ? TrackMarks.I.deckDust : 0.3f) : s;
        }

        /// <summary>TrackSurface.DustColor in the Unit editor (sRGB): the floor's own colour.</summary>
        public static Color Colour { get { if (KindNow == ArcticKind) return OzUeArctic.DustColour;   /* 1.6 kit ue16_arctic_backdrop: level 10's snow dust colour, as its TrackSurface gives it */ var c = OzUeBackdrop.Current.floor; float k = FloorLitK; return new Color(k * c.r / 255f, k * c.g / 255f, k * c.b / 255f, 1f); } }
        /// <summary>1.5 closing pass 14k (R11 rest): the floor's colour as the floor renders it. The dust puffs are lit (sun + sky) and drew ~6 %
        /// brighter than the Desert dunes floor (frame: floor 187 / 168 / 131, lone puffs 197 / 179 / 144), so each lone puff showed as a pale
        /// disc; in the levels the colour is read off the rendered ground already.</summary>
        public static float FloorLitK = 0.91f;   // 187 / 205 (the rendered Desert dunes floor / its colour value)

        /// <summary>View/TrackMarks.cs Ensure in the playground: one TrackMarks (+ DustTrails), as every level gets (the same options).</summary>
        public static TrackMarks EnsureTracks()
        {
            if (PlayerPrefs.GetInt("oz_tracks", 1) == 0) return null;
            if (TrackMarks.I) return TrackMarks.I;
            var g = ZGame.I; if (!g || g.World == null || g.World.Map == null) return null;
            var found = Object.FindFirstObjectByType<TrackMarks>(); if (found) return found;
            var go = new GameObject("OpenZTrackMarks");
            var tm = go.AddComponent<TrackMarks>();
            if (PlayerPrefs.GetInt("oz_dusttrails", 1) != 0 && !Object.FindFirstObjectByType<DustTrails>()) go.AddComponent<DustTrails>();
            Debug.Log($"{OzUnitEditor.Tag} track prints + dust on the ground-like floors (Desert dunes, Snow field; ue_dust_night)");
            return tm;
        }

        /// <summary>Every print off the floor and every puff out of the air (another kind of floor, CLEAR FIELD).</summary>
        public static void Wipe(string why)
        {
            bool any = OzUeArctic.Wipe();                                                           // 1.6 kit ue16_arctic_backdrop: the Arctic floor's trail picture and snow marks too
            if (TrackMarks.I) { TrackMarks.I.Clear(); any = true; }
            if (DustTrails.I) { DustTrails.I.Clear(); any = true; }
            if (any) { Clears++; Debug.Log($"{OzUnitEditor.Tag} track prints and dust wiped ({why})"); }
        }

        /// <summary>Counted check lines (the Play check): the floors' answers.</summary>
        public static int SelfCheck(System.Text.StringBuilder log)
        {
            int f = 0;
            f += OzUnitEditor.Line(log, OzUeBackdrop.Names[DunesStyle] == "Desert dunes" && OzUeBackdrop.Names[SnowStyle] == "Snow field",
                                   $"ue_dust_night: style {DunesStyle + 1} is Desert dunes, style {SnowStyle + 1} is Snow field");
            int dark = 0; for (int i = 0; i < OzUeBackdrop.StyleCount; i++) if (Kind(i) == 0) dark++;
            f += OzUnitEditor.Line(log, dark == OzUeBackdrop.FirstLight, $"ue_dust_night: {dark} floors without dust (the dark studio floors)");
            return f;
        }
    }
}
