using OpenZ.Sim;
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                        
                                                                                                                                            
                                                                                                                                        
                                                                                               
                  
    public static partial class OzUePlayground
    {
        static UeDrop NukeDrop(ZGame g, ZWorld w, Vector3 centre, bool sound, UeDrop d)
        {
            if (!OzUeNuke.Call(g, w, centre, out string why))
            {
                d.why = why; Refused++;
                if (sound) AudioDirector.UI("ui_error");
                Debug.Log($"{OzUnitEditor.Tag} NUKE refused: {why}");
                return d;
            }
            d.ok = true; d.groups = 0; d.why = OzUeNuke.InboundWords;
            if (sound) AudioDirector.UI("ui_confirm");
            Debug.Log($"{OzUnitEditor.Tag} NUKE called on ({centre.x:0.0}, {centre.z:0.0}), {OzUeNuke.KillRadiusM:0} m, next one in {OzUeNuke.CooldownSec:0} s");
            return d;
        }
    }
}
