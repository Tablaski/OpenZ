using System;
using System.Collections.Generic;

namespace OpenZ.Sim
{
                 
                                                                                                                                
                                                                                                                         
                            
                                                                                                                                     
                                                                                                                                   
                                                                                                                                        
                                                                                                                                     
                                                                                                                                
                                                                                                                                
                                                                                                                                      
                                                                                                                                                                              
                                                                                              
                                                                                                                                     
                                                                                                                               
                                                                                                                                   
                                                                                                                                     
                                                                                                                                        
               
                                                                             
                  
    public sealed partial class ZBot
    {
        double nextFinish;
        /// <summary>DV60 statistics: fort-entry orders the finisher gave.</summary>
        public int FinishOrders { get; private set; }

        /// <summary>DV60, once per AI tick after Zod's order round and DV56.</summary>
        void FinishGame()
        {
            if (!ZWorld.BotFinishDeviation || W.GameOver) return;
            if (W.Time + TIME_EPS < nextFinish) return;
            nextFinish = W.Time + ZWorld.BotFinishInterval;
            bool anyFort = false;
            foreach (var o in W.Objects) if (o.IsFort && !o.Destroyed && o.Owner != Team && o.Owner != Team.Neutral) { anyFort = true; break; }
            if (!anyFort) return;
            int lim = (LastAllOut ? ZWorld.BotFinishTilesAllOut : ZWorld.BotFinishTiles) * 16;
            var sent = new List<ZObject>();
            foreach (var u in W.Objects)
            {
                if (!u.IsMobile || u.Owner != Team || Gone(u) || u.IsFortDefender || u.IsMinion || u.Destroyed || u.KillAt >= 0 || u.EvilGuarding) continue;   // DV165: EvilZod on guard stays (Sim/ZEvilZod.Appear.cs)
                if (!(u.Kind == ZKind.Robot || u.Kind == ZKind.Vehicle) || !u.CanMove || u.Stunned) continue;
                if (u.Kind == ZKind.Vehicle && u.Type == "crane") continue;                                  // the crane mends, it does not storm forts
                if (u.StrikeHeld) continue;                                                                  // DV107: a member of a strike group goes with its group
                if (u.CpuRepairHeld) continue;                                                               // DV137: a vehicle on its repair trip comes back first (ZBot.CpuRepair.cs)
                if (u.CpuDefendHeld) continue;                                                               // DV136: a guard of the frontier stays at its flag (ZBot.CpuDefend.cs)
                if (u.Waypoints.Count > 0 || u.IsMoving) continue;                                           // busy (Zod's orders, a grab, a dodge)
                if (u.AttackObject != null && InReach(u, u.AttackObject)) continue;                            // really fighting (target in its range)
                ZObject f = null; double fd = double.MaxValue;
                foreach (var o in W.Objects)
                {
                    if (!o.IsFort || o.Destroyed || o.Owner == Team || o.Owner == Team.Neutral || !o.CanEnterFort(Team)) continue;
                    double dx = o.CenterX - u.CenterX, dy = o.CenterY - u.CenterY, d = Math.Sqrt(dx * dx + dy * dy);
                    if (d < fd) { fd = d; f = o; }
                }
                if (f == null || fd > lim) continue;
                TargetPoint(f, out int tx, out int ty);
                if (!BotPairRegion(u, f, u.LocX + 8, u.LocY + 8, tx, ty)) continue;   // 1.5 DV199 (kit level18_rules): a big tank of the computer asks the live reachability on its own grid (Sim/ZBot.BigTanks.cs)
                sent.Add(u); FortOf[u.Id] = f;
            }
            foreach (var u in sent)
            {
                int before = Orders;
                Command(u, FortOf[u.Id], true);
                if (Orders > before)
                {
                    FinishOrders++;
                    Log.Add($"{W.Time:F0}s {Team} DV60 {u.Type}#{u.Id} -> enter fort {FortOf[u.Id].Type}#{FortOf[u.Id].Id}");
                }
            }
            FortOf.Clear();
        }
        readonly Dictionary<int, ZObject> FortOf = new Dictionary<int, ZObject>();

                                                                                                                                    
                                                                                                                                                         
        static bool InReach(ZObject u, ZObject t)
        {
            if (t.Destroyed || t.KillAt >= 0) return false;
            double r = u.RangeTo(t) + 16, dx = t.CenterX - u.CenterX, dy = t.CenterY - u.CenterY;
            return dx * dx + dy * dy <= r * r && u.HasLineOfSight(t);                                  // DV23: no line = it holds its fire and stands
        }
    }

    public sealed partial class ZWorld
    {
        /// <summary>bundle_exe2_gameplay DV60: idle CPU units near an enemy fort storm it (ZBot.FinishGame.cs). OFF = Zod exact.
        /// PlayerPrefs oz_bot_finish, oz_zod_exact.</summary>
        public static bool BotFinishDeviation = true;
        /// <summary>DV60: tiles from the enemy fort centre within which an idle CPU unit storms it; while Zod's all-out tier is on.</summary>
        public const int BotFinishTiles = 14, BotFinishTilesAllOut = 30;
        /// <summary>DV60: check interval (game s).</summary>
        public const double BotFinishInterval = 2.0;

                                                                                                                                   
                                                             
        public static bool CraneFixDeviation = true;
                                                                                                        
        public const double CraneFixSeconds = 4.0;

                                                                                                                                       
                                                                                                                                      
                                                                                                                                     
                                                                                                                                       
                                                                                                                                         
                                                                                                                                   
                                                                                                   
                                                                                                                                      
        public static bool CraneAnyRuinDeviation = false;
    }
}
