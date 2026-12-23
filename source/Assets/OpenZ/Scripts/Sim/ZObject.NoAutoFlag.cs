using System;

namespace OpenZ.Sim
{
                 
                                                                                                                                       
                                                                              
                                                                                              
                                                                                                                                          
                                                                                                                                       
                                                                                                                                          
                                                                            
                                                                                                                                         
                                                                                                                                          
                                                                   
                                                                                                                                                   
                                                                                                                                               
            
                                                                                                                             
                                                                                                                                        
                                                 
                                                                                                                           
                                                                                                                                             
                                                                                                                                            
                                                                        
                                                                                                                                          
                                                                                                                                         
                                                                                                                                        
                                                                                                                                           
                                                                                                                                          
                                                                                                                                            
                                                                                                  
                                                                                                                                         
                                                                                                                     
                                                                                                                                           
                                                                                                                                      
                                                                                   
                  
    public sealed partial class ZWorld
    {
        /// <summary>DV130 switch (see ZObject.NoAutoFlag.cs). View/ZGame.cs sets it at every start (off in 'Zod exact'); headless default off.</summary>
        public static bool NoAutoFlagUnderFireDeviation = false;
                                                                                                                                                  
                                                                                                                                              
        public static double NoAutoFlagCalmSec = 4.0;
        /// <summary>DV130 statistics (checks, the Play watch): half-second looks in which an idle robot's flag run was held; flag runs of its
        /// own ended under fire; flags beside the way of the player's move left alone under fire.</summary>
        public static int NoAutoFlagHeld, NoAutoFlagDropped, NoAutoFlagWayHeld;

                                                                                                                                          
                                                                                                     
        public sealed class NoAutoFlagHold : IDisposable
        {
            readonly bool was;
            internal NoAutoFlagHold() { was = NoAutoFlagUnderFireDeviation; NoAutoFlagUnderFireDeviation = false; }
            public void Dispose() { NoAutoFlagUnderFireDeviation = was; }
        }
        public static NoAutoFlagHold NoAutoFlagOff() => new NoAutoFlagHold();
    }

    public partial class ZObject
    {
        int k438FoughtId = -1; double k438FoughtAt = -100;                                   // DV130: the enemy this robot last held as its target or walked to attack / chase, and when (its half-second looks)

        /// <summary>DV130 applies to this unit: a robot of a player's team, the switch on.</summary>
        public bool NoAutoFlagApplies => ZWorld.NoAutoFlagUnderFireDeviation && World != null && Kind == ZKind.Robot && Owner != Team.Neutral && !IsFortDefender && World.IsHumanTeam(Owner);

        /// <summary>DV130: this robot's squad (its leader and the leader's robots) is in a fight it can take now (see the class summary).
        /// Public: the counted check and the Play watch read it.</summary>
        public bool SquadUnderFire
        {
            get
            {
                if (World == null) return false;
                var lead = Leader ?? this;
                double now = World.Time;
                bool hit = false;
                if (Fights(lead, now, ref hit)) return true;
                foreach (var m in lead.Minions) if (m != null && Fights(m, now, ref hit)) return true;
                foreach (var e in World.Objects)
                {
                    if (!e.IsUnit || e.Destroyed || e.KillAt >= 0 || e.Owner == Team.Neutral || e.Owner == lead.Owner) continue;
                    var a = e.AttackObject;
                    bool fire = hit || (a != null && (a == lead || lead.Minions.Contains(a)));
                    if (Pressed(lead, e, fire)) return true;
                    foreach (var m in lead.Minions) if (m != null && Pressed(m, e, fire)) return true;
                }
                return false;
            }
        }

        /// <summary>DV130: the rule holds this robot's flag runs of its own at this moment (applies, and its squad is in a fight it can take).</summary>
        public bool FlagRunHeld => NoAutoFlagApplies && SquadUnderFire;

        /// <summary>DV130: robot m fights an enemy unit (its target, an attack / chase waypoint in front, or the enemy it held or went for in the
        /// calm span while that enemy is still within its range + 40 px); hit = it was hit in the calm span.</summary>
        static bool Fights(ZObject m, double now, ref bool hit)
        {
            if (m.Destroyed || m.KillAt >= 0) return false;
            if (now - m.LastEnemyHit < ZWorld.NoAutoFlagCalmSec) hit = true;
            if (Foe(m, m.AttackObject)) return true;
            if (m.Waypoints.Count > 0)
            {
                var w = m.Waypoints[0];
                if ((w.mode == WpMode.Attack || w.mode == WpMode.Agro) && Foe(m, m.World.Get(w.refId))) return true;
            }
            if (m.k438FoughtId >= 0 && now - m.k438FoughtAt < ZWorld.NoAutoFlagCalmSec)
            {
                var f = m.World.Get(m.k438FoughtId);
                if (Foe(m, f) && Within(m.CenterX, m.CenterY, f.CenterX, f.CenterY, m.AgroReachTo(f))) return true;
            }
            return false;
        }

        static bool Foe(ZObject m, ZObject t) => t != null && t.IsUnit && !t.Destroyed && t.KillAt < 0 && t.Owner != Team.Neutral && t.Owner != m.Owner;

        /// <summary>DV130: robot m can hit enemy unit e from where it stands, or (fire = its squad is under fire) e is near enough that the
        /// game's own agro would send m to fight it (within its range + 40 px, seen, not found unreachable).</summary>
        static bool Pressed(ZObject m, ZObject e, bool fire)
        {
            if (m.Destroyed || m.KillAt >= 0) return false;
            if (!Within(m.CenterX, m.CenterY, e.CenterX, e.CenterY, m.AgroReachTo(e)) || !m.CanAttackObject(e)) return false;
            if (m.WithinAttackRadius(e)) return true;
            return fire && m.WithinAgroRadius(e) && !m.PathUnreachable(e);
        }

        /// <summary>DV130, CheckPassiveEngageCore, before it picks between an empty vehicle, a flag and a crate: an idle robot of a player's
        /// team whose squad is in a fight it can take takes no flag by itself (true = the flags it found are left; an empty vehicle or a crate as before).</summary>
        bool AutoFlagHeld()
        {
            if (!FlagRunHeld) return false;
            ZWorld.NoAutoFlagHeld++;
            return true;
        }

        /// <summary>DV130, GrabOnTheWay (DV84), for a flag beside the way of the player's plain move: left alone while the squad is in a fight it can
        /// take (the order goes on; an empty vehicle beside the way as before).</summary>
        bool AutoFlagWayHeld()
        {
            if (!FlagRunHeld) return false;
            ZWorld.NoAutoFlagWayHeld++;
            return true;
        }

        /// <summary>DV130, CheckPassiveEngageCore on its half-second look, right after DV84's watch (before a walking robot leaves the look):
        /// first the note of the enemy this robot holds as its target or walks to attack or chase (each robot of a player's team); then, for
        /// a squad leader, a flag run of its own under way (the first waypoint, a move onto a flag that is not its team's, not the player's)
        /// ends while the squad is in a fight it can take. The squad stays (the run's speed ends with it); the rest of the look then picks
        /// its fight, or the player's order behind it goes on. Not a failed try for DV84 (no 20 s memory): when the fight is over it may take
        /// that flag. The note of an attack or chase waypoint matters here: the run's own attack-move gives a squad robot such a waypoint, and
        /// the squad's copy of the leader's list that follows the run's end clears it; without the note the next look found no fight, the
        /// run began again and the robot was called off again, every second (the robot now goes for that enemy by itself instead).</summary>
        void AutoFlagDrop(double time)
        {
            if (!NoAutoFlagApplies) return;
            var fought = Foe(this, AttackObject) ? AttackObject : null;                          // (every robot of the squad keeps its own note)
            if (fought == null && Waypoints.Count > 0 && (Waypoints[0].mode == WpMode.Attack || Waypoints[0].mode == WpMode.Agro))
            {
                var t = World.Get(Waypoints[0].refId);
                if (Foe(this, t)) fought = t;
            }
            if (fought != null) { k438FoughtId = fought.Id; k438FoughtAt = time; }
            if (IsMinion || Waypoints.Count == 0) return;
            var wp = Waypoints[0];
            if (wp.mode != WpMode.Move || wp.playerGiven || wp.refId < 0) return;
            var f = World.Get(wp.refId);
            if (f == null || f.Kind != ZKind.MapItem || f.Type != "flag" || f.Owner == Owner || !SquadUnderFire) return;
            if (grabId == f.Id) grabId = -1;
            KillWP();
            IsRunning = false;
            ZWorld.NoAutoFlagDropped++;
        }
    }
}
