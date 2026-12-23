using UnityEngine;

namespace OpenZ
{
    public partial class FlagView
    {
                                                                                                                                         
                                                                                                                                  
        public static void BuildingCaptureFlash(Vector3 at, Team team) => Fxm()?.AddLight(at, LightColor(team), 9f, 13f, 0.9f, 0.1f, true);

                                                                                                                                     
        public static Color CaptureLightColor(Team team) => LightColor(team);
    }
}
