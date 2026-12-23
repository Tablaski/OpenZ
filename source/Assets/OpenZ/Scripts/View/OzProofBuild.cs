// OpenZ (GPL-3.0) - version 1.6 batch (batch_1_6\proof16_switch): ONE switch for the hidden test arguments of the 1.6 kits.
// The lead's proof exes and the public exe are both OZ_RELEASE builds, so "#if !OZ_RELEASE" cannot tell them apart. The proof exes
// carry kit exelook16 (the in-exe look); the public exe never does (APPLY_ORDER_1_6.md, BEFORE THE FINAL EXE: exelook16 is reverted).
// So the test arguments are read only while that kit's class is in the build:
//   -ozl10water A|B|C|off, -ozl10watercycle <s>   (kit l10_water_colour, OzL10WaterColour.ReadArgs)
//   -ozsnowcaps 0|1, -ozsnowcapsamount 0..1        (kit snow16_caps, OzSnowCaps.Boot)
// In the editor (Play) the arguments are never read (Unity's own command line is not a player's).
// Off = each kit's static default (OzL10WaterColour.Preset 1 = A, CycleSeconds 0; OzSnowCaps.On true, ForceAmount -1): the public exe's path.
namespace OpenZ
{
    public static class OzProofBuild
    {
        /// <summary>Hard off for every build, whatever is in it (set false here by hand if the lead ever wants it; default true =
        /// follow kit exelook16). Read once at boot by the two kits above.</summary>
        public static bool Allow = true;

        /// <summary>True only in a player build that also carries kit exelook16 (OpenZ.OzLook): the lead's proof exes.</summary>
        public static bool On => Allow && !UnityEngine.Application.isEditor && LookKitIn;

        static readonly bool LookKitIn = typeof(OzProofBuild).Assembly.GetType("OpenZ.OzLook", false) != null;
    }
}
