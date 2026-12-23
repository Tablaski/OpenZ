using System.Collections.Generic;
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                             
                                                                                                                                       
                                                                                                                                          
                                                                                                                                        
                                                                                                                                      
                                                                  
                  
    public static class OzNeutralArt
    {
        public const string Dir = "OpenZ/UI/Neutral/";
        static readonly Dictionary<string, Texture2D> loaded = new Dictionary<string, Texture2D>();
        static readonly HashSet<Texture> mine = new HashSet<Texture>();
        static readonly HashSet<string> missing = new HashSet<string>();

                                                                                                                                           
        public static Texture2D ForTile(string tile)
        {
            if (string.IsNullOrEmpty(tile)) return null;
            int v = OzHeavyTank.TileVersion(tile);
            if (v != 0) return Load(OzHeavyTank.Type, v);
            foreach (var u in OzV2Units.All) { v = u.TileVersion(tile); if (v != 0) return Load(u.Type, v); }
            return Load(tile, Drawn(tile));
        }

        /// <summary>A unit type as the game draws it now (the switch's model of a two-model unit): its picture, or null.</summary>
        public static Texture2D ForUnit(string type) => string.IsNullOrEmpty(type) ? null : Load(type, Drawn(type));

        /// <summary>True for a picture of this set (drawn as it is: no grey tint).</summary>
        public static bool Is(Texture t) => t != null && mine.Contains(t);

        static int Drawn(string type)
        {
            if (type == OzHeavyTank.Type) return OzHeavyTank.Drawn;
            var u = OzV2Units.Of(type);
            return u != null ? u.Drawn : 1;
        }

        // two models with their own pictures: the heavy tank and every two-model unit whose v2 is its own model (the medium tank has one)
        static bool TwoModels(string type)
        {
            if (type == OzHeavyTank.Type) return true;
            var u = OzV2Units.Of(type);
            return u != null && u.V1Key != u.V2Key;
        }

        static Texture2D Load(string type, int version)
        {
            string name = "neutral_" + type + (TwoModels(type) ? (version == 3 ? "_v3" : version == 2 ? "_v2" : "_v1") : "");
            if (loaded.TryGetValue(name, out var t) && (t || missing.Contains(name))) return t ? t : null;   // a picture unloaded meanwhile is loaded again
            t = version == 3 && type == OzLightTank.Type ? OzLightTank.PreviewArt(Team.Neutral) : Resources.Load<Texture2D>(Dir + name);
            loaded[name] = t;
            if (t) { mine.Add(t); missing.Remove(name); } else { missing.Add(name); t = null; }
            return t;
        }
    }
}
