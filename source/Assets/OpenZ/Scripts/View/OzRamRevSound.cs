using OpenZ.Sim;
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                 
                                                                                                                                          
                                                                                                                                                 
                                                                                                                                                 
                                                                                                                                            
                                                                                                                                               
                                                                                                                                               
                                                                                                                                             
                                
                                                                                                                                      
                                                                                                                                             
                                                                                                                                                 
                                                                                  
                  
    public static class OzRamRevSound
    {
        /// <summary>The switch.</summary>
        public static bool On = true;
        /// <summary>The sound table rows: the Mammoth's ram, the Bizon's crush (the same three takes, the Bizon's a little deeper).</summary>
        public const string RamRow = "veh_ram_revup", CrushRow = "veh_crush_revup";
        /// <summary>The older rows the rules' START event fires (silent while On).</summary>
        public static readonly string[] Legacy = { "veh_mammoth_ram_rev", "veh_bizon_crush_rev" };
        /// <summary>The takes (Resources paths).</summary>
        public static readonly string[] Takes = { "OpenZ/Audio/Sfx/v15_ram_revup_1", "OpenZ/Audio/Sfx/v15_ram_revup_2", "OpenZ/Audio/Sfx/v15_ram_revup_3" };
                                                                                                                                                 
        public static int Starts, Asked;
        public static void ResetStats() { Starts = Asked = 0; }

        /// <summary>A ram / crush just started (the first frame its state is seen): the rev-up at the hull.</summary>
        internal static void Started(ZObject tank, Vector3 at)
        {
            Starts++;
            if (!On || tank == null) return;
            Asked++;
            AudioDirector.Fire(tank.Type == ZBigTanks.Bizon ? CrushRow : RamRow, at, tank.Id);
        }
    }

    public partial class UnitView
    {
        bool rrWas;

        /// <summary>UnitView.Sync (with R21's line in View/UnitView.cs): a Mammoth's / Bizon's ram state, edge by edge.</summary>
        void RamRevWatch()
        {
            if (Obj == null || Obj.Kind != ZKind.Vehicle || !ZBigTanks.Is(Obj.Type)) return;
            AudioDirector.RamRevLegacyQuiet(OzRamRevSound.On);
            bool r = Obj.Ramming;
            if (r && !rrWas) OzRamRevSound.Started(Obj, transform.position);
            rrWas = r;
        }
    }

    public partial class AudioDirector
    {
        static bool ramRevQuiet;

        /// <summary>R18: the older START revs silent while OzRamRevSound.On (put back when it is switched off). Changes the set only when the
        /// switch changed (called every frame by every big tank, before any ram can start: their clips were loaded at the boot).</summary>
        public static void RamRevLegacyQuiet(bool quiet)
        {
            if (quiet == ramRevQuiet) return;
            ramRevQuiet = quiet;
            foreach (var id in OzRamRevSound.Legacy) { if (quiet) Silent.Add(id); else Silent.Remove(id); }
        }
    }
}
