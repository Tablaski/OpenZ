using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                           
                                                                                                                                   
                                                                                                                                        
                                                                                                                                       
                                                                                                                                           
                                                                                                                                         
                                                                                                    
                  
    public partial class VehicleMotion
    {
        /// <summary>GearNodes: a track or a wheel node that belongs to the running gear: under the suspension node, or under the vehicle beside
        /// it (not one of the suspension's own parents).</summary>
        bool GearUnder(Transform t) => t && body && (t.IsChildOf(body) || (t.IsChildOf(transform) && !body.IsChildOf(t)));
    }
}
