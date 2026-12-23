using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                           
                                                                                                                                             
                                                                                                                                           
                                                                                                                                      
                                   
                  
    public static class OzFogLookOption
    {
        public const string Pref = "oz_fog_look";
        public const string Label = "FOG LOOK";
        /// <summary>The value of a fresh install: CLOUD SEA.</summary>
        public const int Default = 0;
        public static readonly string[] Names = { "CLOUD SEA", "CLOUD BANKS", "MIST LAYERS" };
        public const string Tip = "FOG LOOK|How the fog of war looks. CLOUD SEA (default): a deep rolling sea of clouds. CLOUD BANKS: big soft cloud heaps that cast shadows. MIST LAYERS: low mist with clouds racing above. Every planet has its own colours: warm dust over the desert, damp mist in the jungle, storm clouds over the city, ash and fire light over the volcano.|";

        public static int Index
        {
            get { int v = PlayerPrefs.GetInt(Pref, Default); return v >= 0 && v < Names.Length ? v : Default; }
            set
            {
                int v = ((value % Names.Length) + Names.Length) % Names.Length;
                PlayerPrefs.SetInt(Pref, v); PlayerPrefs.Save();
                Debug.Log($"[OpenZ Options] fog look: {Names[v]} ({Pref} {v}, saved)");
            }
        }

        public static string Name => Names[Index];

        /// <summary>The next (dir &gt; 0) or previous style; a running match shows it at once.</summary>
        public static void Step(int dir)
        {
            Index = Index + (dir < 0 ? -1 : 1);
            OzFogOfWar.LookFromOptions(Index);                                                                                                                                        
        }
    }
}
