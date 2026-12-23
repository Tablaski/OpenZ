using System.Collections.Generic;

namespace OpenZ.Sim
{
                 
                                                                                                                                        
                                                                                                                                  
                                                                                   
                                                                                                                                            
                                                                                                                                          
                                                                                                                                          
                                                                                                                                       
                                                                                                                                              
                                                                                                                                        
                                                                                      
                                                                                                                                      
                                                                                                                                        
                                                                                                                                  
                                                                                               
                  
    public partial class ZObject
    {
                                                                                                                                       
                                                                                                                                      
                                                                                                                               
                                                                                                                                    
                                                                          
        bool PyroBurnsNow(ZObject o)
        {
            if (!PyroBurnUnit(o)) return false;
            foreach (var w in Waypoints) if (IsPyroBurnOrder(w, o)) return true;
            return false;
        }

                                                                                                                                      
                                                                                                                                     
                                                                                                    
        internal bool PyroBurnOrderOk(ZObject t, ZWaypoint wp) =>
            t != null && CanAttack() && !t.Destroyed && Owner != t.Owner && PyroBurnUnit(t) && IsPyroBurnOrder(wp, t);

        bool PyroBurnUnit(ZObject o) =>
            ZWorld.PyroForceBurnDeviation && PyroBurnShooter && o != null && World != null && (o.Kind == ZKind.Building || World.IceFordBurnTarget(o)) && World.IsHumanTeam(Owner);                                                                                             

                                                                                                                                            
                                                                                                                                          
                                                                                                                                                        
        public bool PyroBurnShooter => (IsRobot && Type == "pyro") || (ZWorld.ApcPyroBurnDeviation && IsApc && CrewWeaponType == "pyro");

        static bool IsPyroBurnOrder(ZWaypoint w, ZObject o) => w.mode == WpMode.Attack && w.refId == o.Id && w.forceFire && w.playerGiven;
    }

    public sealed partial class ZWorld
    {
        /// <summary>DV113 switch. Static like the other rule switches: on by default; View/ZGame.cs sets it at every start (off in
        /// 'Zod exact', oz_zod_exact = 1). The parity report's other rows never give the Ctrl mark, so they are the same either way.</summary>
        public static bool PyroForceBurnDeviation = true;

                                                                                                                                     
                                                                                                                                         
                                     
        public static bool PyroBurnCursor(ZObject h, IEnumerable<ZObject> selection, Team player, bool ctrl)
        {
            if (!PyroForceBurnDeviation || !ctrl || h == null || h.Destroyed || h.Kind != ZKind.Building || h.Owner == player || selection == null) return false;
            foreach (var u in selection)
                if (u != null && !u.Destroyed && u.Owner == player && u.PyroBurnShooter && u.CanAttack()) return true;   // 1.6 kit player16_reports: an APC with Pyros aboard too (switch off = Pyro robots only, as before)
            return false;
        }
    }
}
