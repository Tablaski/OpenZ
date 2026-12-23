using System;

namespace OpenZ.Sim
{
                 
                                                                                                                                      
                                                                                                                                       
                                                                                                                                       
                                                                                                                           
                                                                                                                                      
                                         
                            
                                                                                                                                        
                                                                                                                                       
                                                               
                                                                                                                                    
                                                                                                                                            
                                                                                                                        
               
                                                                                                                                       
                                                                                                                                    
                                                                                                          
                                                                                            
                  
    public partial class ZObject
    {
        /// <summary>K248d: its fight needs no more walking from where it stands (see the class summary).</summary>
        public bool SniperFightSettled()
        {
            if (World == null || Destroyed || KillAt >= 0) return true;
            if (!SettleOrderHere(this)) return false;
            if (IsMinion && !Leader.Destroyed && Leader.KillAt < 0 && !SettleOrderHere(Leader)) return false;   // the squad follows its leader's order
            var sq = IsMinion ? Leader : this;
            long reach = AttackRadius + World.S.agro_distance + Math.Max(0, ZWorld.SniperSettleMarginPx), r2 = reach * reach;
            foreach (var o in World.Objects)
            {
                if (!o.IsUnit || o.Destroyed || o.KillAt >= 0 || o.Owner == Team.Neutral || o.Owner == Owner) continue;
                long dx = o.CenterX - CenterX, dy = o.CenterY - CenterY;
                bool near = dx * dx + dy * dy <= r2;
                bool atSquad = o.AttackObject != null && (o.AttackObject == sq || o.AttackObject.Leader == sq);   // the help call would send it after that one
                if (!near && !atSquad) continue;
                if (!CanAttackObject(o) || WithinAttackRadius(o)) continue;                    // in its range: it fights it from here
                if (!CanSee(o) || PathUnreachable(o)) continue;                                // the agro and help rules chase only what they see and can reach
                return false;
            }
            return true;
        }

        /// <summary>K248d: u's order keeps this sniper where it stands: no waypoint, or an attack / chase whose target is in this
        /// sniper's range (the spacing layer's own small moves are passed over).</summary>
        bool SettleOrderHere(ZObject u)
        {
            foreach (var wp in u.Waypoints)
            {
                if (wp.mode == WpMode.Move && !wp.playerGiven && wp.refId < 0) continue;       // a nudge, a step aside, a back-off, a regroup, a waiting bay
                if (wp.mode == WpMode.Agro || wp.mode == WpMode.Attack)
                {
                    var t = World.Get(wp.refId);
                    return t != null && !t.Destroyed && t.KillAt < 0 && WithinAttackRadius(t);
                }
                return false;                                                                    // any other order walks it
            }
            return true;
        }

        double snSettleNext = double.NegativeInfinity;

                                                                                                                               
                                                                                                                                     
        internal bool SniperStanceSettled()
        {
            if (!ZWorld.SniperDownToStay || World == null) return true;
            if (World.Time < snSettleNext - 1e-9) return false;
            bool ok = SniperFightSettled();
            snSettleNext = ok ? double.NegativeInfinity : World.Time + ZWorld.SniperSettleLookSecs;
            if (!ok) ZWorld.SniperStoodToWalkOn++;
            return ok;
        }
    }

    public sealed partial class ZWorld
    {
        /// <summary>K248d switch (ZObject.SniperSettle.cs): a sniper goes down only where its fight needs no more walking. false =
        /// K248b's stance rules exactly. A view rule unless the rules' own stance is in the game (then it is part of that rule).</summary>
        public static bool SniperDownToStay = true;
                                                                                                                                          
                                                                                                                   
        public static int SniperSettleMarginPx = 16;
                                                                                       
        public static double SniperSettleLookSecs = 0.25;
        /// <summary>K248d statistics (checks): the rules' stance kept a sniper standing because its fight leads on (each look).</summary>
        public static int SniperStoodToWalkOn;
    }
}
