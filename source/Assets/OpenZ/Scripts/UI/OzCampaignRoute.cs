using System;
using UnityEngine;
using OpenZ.Sim;

namespace OpenZ
{
    // Stable mission numbers keep the four stops per world in their proper places even
    // while the list of shipped, playable levels is sparse.
    internal static class OzCampaignRoute
    {
        public const int Worlds=5, Stops=4, Count=Worlds*Stops, AllWins=(1<<Count)-1;

        public sealed class Planet
        {
            public readonly string Name, Surface, Risk, Dispatch, Opposition, Order, Spoils;
            public readonly int Resistance;
            public readonly Vector3 Glow;

            public Planet(string name, Vector3 glow, int c, string risk, string dispatch,
                          int resistance,string opposition,string order,string spoils)
            {
                Name=name; Glow=glow;
                Surface=c+"°C  /  "+(c*9m/5m+32m).ToString("0.#",System.Globalization.CultureInfo.InvariantCulture)+"°F";
                Risk=risk; Dispatch=dispatch;
                Resistance=resistance; Opposition=opposition; Order=order; Spoils=spoils;
            }
        }

        // Surface readings are for the field, not a reconstruction of orbital averages.
        public static readonly Planet[] Planets={
            new Planet("DESERT",new Vector3(1f,.62f,.31f),46,"Dust devils","Landing 100% successful. Ignore the crater.",
                1,"LOW","Confiscate the shade.","Charge rent on every oasis."),
            new Planet("VOLCANIC",new Vector3(1f,.30f,.09f),80,"Lava and fire dragons","Dante’s Burger Bar. Ask for extra charcoal.",
                2,"MODERATE","Recruit the fire dragons.","Give them the night shift at Dante’s."),
            new Planet("ARCTIC",new Vector3(.40f,.80f,1f),3,"Ice and snow haze","Hostile penguins? Keep off the eject button.",
                3,"STUBBORN","Monopolise the antifreeze.","Accept surrender in writing. Use a chisel."),
            new Planet("JUNGLE",new Vector3(.34f,.72f,.78f),34,"Crocodiles","Hot and sunny. Pack a spare coat of paint.",
                4,"HIGH","Put the crocodiles on payroll.","Pay them in trespassers."),
            new Planet("CITY",new Vector3(.48f,.58f,.90f),28,"Canal crossings","Tropical. Mind the building on the runway.",
                5,"EXTREME","Clear the tallest tower.","My statue needs a pedestal.")
        };
        static readonly string[] FutureNames={
            null,null,null,null,"HOT NUTS","SOOTY BOLTS",null,"MOLTEN KOMBAT",
            "SLIPPERY JIM",null,"CHILLY WILLY","HEAVY METAL","HOT N STEAMY","RESTORATION",
            "SWAMP FEVER",null,null,null,"MAYHEM",null
        };
        public static string FutureName(int slot) => FutureNames[slot] ?? "MISSION "+Number(slot);
        public static string Number(int slot) => (slot+1).ToString("00");
        public static int Slot(string id)
        {
            if (string.IsNullOrEmpty(id) || id[0]!='L' || !int.TryParse(id.Substring(1),out int n) || n<1 || n>Count) return -1;
            return n-1;
        }
        public static bool Won(int mask,int s) => s>=0 && s<Count && (mask & (1<<s))!=0;
        public static int WinsHere(int mask,int w) => (mask >> (w*Stops))&15;
        public static bool Held(int mask,int w) => WinsHere(mask,w)==15;
        public static int CountWins(int bits)
        {
            int k=0;
            for (int n=bits&AllWins; n!=0; n&=n-1) k++;
            return k;
        }

        // Progress gates stay off in the game. With gates on, any already-won
        // mission remains replayable. Planned slots never resolve to a scene.
        public static bool Open(int mask,int s,bool gates)
        {
            if (s<0 || s>=Count) return false;
            if (!gates || s==0 || Won(mask,s)) return true;
            return (s%Stops)==0 ? Held(mask,s/Stops-1) : Won(mask,s-1);
        }

        // Retain a victory even if a faster score bumps it off the shared table.
        // Old saves only have top tens, so seed the per-side masks from those.
        static string WinKey(bool blue) => blue ? "oz_campaign_blue_wins" : "oz_campaign_red_wins";
        static readonly GameDifficulty[] Modes={
            GameDifficulty.Easy, GameDifficulty.Medium, GameDifficulty.Hard, GameDifficulty.Mayhem, GameDifficulty.Ai2026
        };
        public static void ReadWins(out int red, out int blue)
        {
            red=PlayerPrefs.GetInt(WinKey(false),0)&AllWins;
            blue=PlayerPrefs.GetInt(WinKey(true),0)&AllWins;
            foreach(var d in OzLevelDef.All)
            {
                int slot=Slot(d.Id); if(slot<0) continue;
                foreach(var mode in Modes)
                {
                    var top=OzHighScores.Top(d.Id,mode);
                    for(int i=0;i<top.Count;i++)
                    {
                        var e=top[i]; if(e==null || e.score<=0) continue;
                        if(OzScoreSides.Side(e)==OzScoreSides.Blue) blue|=1<<slot;
                        else red|=1<<slot;
                    }
                }
            }
        }
        public static void Victory(string level,Team side)
        {
#if !UNITY_EDITOR
            int s=Slot(level);
            if(s<0 || (side!=Team.Red && side!=Team.Blue))return;
            ReadWins(out int red, out int blue);
            if(side==Team.Blue)blue|=1<<s;else red|=1<<s;
            PlayerPrefs.SetInt(WinKey(false),red);
            PlayerPrefs.SetInt(WinKey(true),blue);
            PlayerPrefs.Save();
#endif
        }
    }
}
