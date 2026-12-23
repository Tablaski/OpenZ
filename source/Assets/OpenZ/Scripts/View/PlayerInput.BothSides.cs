using System.Collections.Generic;
using OpenZ.Sim;
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                               
                                                                                                                                  
                                                                                                                                     
                                                   
                                                                                                                  
                                                                                                                                       
                                                                                                                                       
                                                                                                   
                                                                                            
                                                                                                                                  
                                                                
                  
    public partial class PlayerInput
    {
        /// <summary>The playground runs: picking and orders for both teams.</summary>
        static bool BothSides => OzUeHooks.Active;

        bool Mine(Team t) => BothSides ? t != Team.Neutral : t == game.player;

        Team SideOf(ZObject u) => BothSides && u != null ? u.Owner : game.player;

        bool Pickable(ZObject o) => BothSides ? o.Owner != Team.Neutral && OwnPickable(o, o.Owner) : OwnPickable(o, game.player);

        /// <summary>The Unit editor picks units of either team as a click does: their heads (a member = its squad's leader), the selection
        /// time set (AudioDirector plays the selection cue and voice, AttackRangeRings shows the rings). add = keep the current pick.</summary>
        public void UePick(IEnumerable<ZObject> units, bool add)
        {
            if (game == null || game.World == null) return;
            if (!add) Selection.Clear();
            if (units != null)
                foreach (var u in units)
                {
                    var h = PickHead(u);
                    if (h != null && Pickable(h) && !Selection.Contains(h)) Selection.Add(h);
                }
            if (Selection.Count > 0) SelectTime = Time.unscaledTime;
        }
    }
}
