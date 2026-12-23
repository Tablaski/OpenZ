using System;

namespace OpenZ.Sim
{
                 
                                                                                                                        
                                                                                                                                    
                                                                                                                                     
                                                                                                                                         
                                                                                                                                     
                                                                                                                                      
                                                                                                                                       
                                                                                                                                        
                                                                                                                              
                                           
                                                                                                                                          
                                                                                       
                                                                                                                                      
                                                                                                                                         
                                                                                                                                    
                                                                                                                                      
                                                                                                                                      
                                                                                                                                                 
                                                                     
                                                                          
                                                                                                                               
                                                                                                                                      
                                                                                                                            
                                                                                                                                       
                                                                                                                              
                                                                                                                                       
                                                         
                                                                                                                                     
                                                                                                                                      
                  
    public partial class ZObject
    {
        /// <summary>DV120 applies to this unit: a sniper on foot (not the fort's roof sniper), the switch on.</summary>
        public bool SniperSteady => (ZWorld.SniperSteadyDeviation && Kind == ZKind.Robot && Type == "sniper" && !IsFortDefender) || ToughSteady;   // DV123: the Tough on foot too (ZObject.ToughSteady.cs)

        bool snStood;

        /// <summary>DV120, ProcessServer in front of the waypoint step: true = it stands this tick (the waypoint step is skipped; the
        /// passive check and the weapon run as on every tick).</summary>
        bool SniperStand()
        {
            if (!SniperSteady) return false;
            if (SniperStandNow()) { snStood = true; return true; }
            if (snStood) { snStood = false; if (Waypoints.Count > 0) SetVelocity(); }        // nothing left to shoot from here: on with the order from where it stands
            return false;
        }

        bool SniperStandNow()
        {
            var wp = Waypoints[0];
            bool agro = wp.mode == WpMode.Agro;
            if (!agro && wp.mode != WpMode.Attack) return false;                            // the player's move, enter, crate, fort, repair, a step aside: never held
            if (!agro && HumanDirectOrder) return false;                                    // the player's own attack order: at once and until it is done (DV16)
            var own = World.Get(wp.refId);
            if (own == null || !CanAttackObject(own)) return false;                         // the waypoint ends itself
            bool ownIn = WithinAttackRadius(own);
            if (ownIn && (!agro || !SniperCloseIn(own))) return false;                      // its own target in range: the waypoint stands and fires (Zod)
            var t = SniperStopTarget(own, IsMoving && !snStood);
            if (t == null)
            {
                if (ownIn) return false;                                                    // agro: it closes in on its own target (ProcessAgroWP)
                if (agro || !snStood || !SniperKeepsPosition(World.Time)) return false;
                StopMove(); ZWorld.SniperKeptSpot++;                                       // attack: enemies at the edge and its squad fired a moment ago: it keeps its spot
            }
            else if (agro) { KillWP(); ZWorld.SniperAgroEnded++; Engage(t); }                // an agro / help walk ends here
            else { StopMove(); if (!snStood) ZWorld.SniperAttackHeld++; Engage(t); }        // an attack waits
            PS.lastProgress = World.Time; PS.stillX = double.NaN; PS.heldTicks = 0; PS.wait = ZPathWait.None;                                     
            World.SniperStands++;
            return true;
        }

                                                                                                                                        
                                                                                                                              
        bool SniperInPosition(double time)
        {
            if (!SniperSteady || !SniperKeepsPosition(time)) return false;
            ZWorld.SniperHeldPosition++;
            return true;
        }

        /// <summary>DV120: its squad fired in the last SniperHoldSecs s (or one of them still holds a target) and an enemy it would stop for
        /// stands within SniperEdgeBand px outside its range, in sight.</summary>
        bool SniperKeepsPosition(double time)
        {
            var l = IsMinion && Leader != null ? Leader : this;
            bool fired = SniperFiredSince(l, time);
            foreach (var m in l.Minions) if (!fired && m != null && !m.Destroyed && m.KillAt < 0) fired = SniperFiredSince(m, time);
            if (!fired) return false;
            foreach (var o in World.NearUnits(CenterX, CenterY, NbRangeReach() + ZWorld.SniperEdgeBand, World.Objects))   // 1.4 speed-up 5 (Sim/ZWorld.NeighbourGrid.cs): only the units in reach, same order
                if (SniperStopsFor(o) && Dist(CenterX, CenterY, o.CenterX, o.CenterY) <= RangeTo(o) + ZWorld.SniperEdgeBand && CanSee(o)) return true;
            return false;
        }

        static bool SniperFiredSince(ZObject o, double time) => o.AttackObject != null || o.nextDamageTime - o.AttackSpeed > time - SteadyHoldSecs(o);   // DV123: a Tough's hold is ZWorld.ToughHoldSecs (ZObject.ToughSteady.cs)

        /// <summary>DV120, ProcessAgroWP: the agro target left the leash: a sniper stays where the chase ended (no walk back).</summary>
        bool SniperNoWalkBack()
        {
            if (!SniperSteady) return false;
            ZWorld.SniperNoReturn++;
            return true;
        }

                                                                                                                         
                                                                                                                                           
                                                                                                                                        
                                                
        bool SniperCloseIn(ZObject t)
        {
            if (!SniperSteady || t == null || ZWorld.SniperStandBand <= 0 || !IsMoving) return false;
            double rx = t.CenterX - CenterX, ry = t.CenterY - CenterY, d = Math.Sqrt(rx * rx + ry * ry);
            if (d <= RangeTo(t) - ZWorld.SniperStandBand || d < 1) return false;
            if (SniperComes(t)) return false;                                               // it comes nearer: it walks into the band by itself
            int ax = CenterX + (int)(rx / d * ZWorld.SniperStandBand), ay = CenterY + (int)(ry / d * ZWorld.SniperStandBand);
            var wc = World.Map.ClassAt(ax >> 4, ay >> 4);
            if (wc == ZClass.Water || wc == ZClass.DeepWater) return false;                 // never into the water for it
            ZWorld.SniperCloseIns++;
            return true;
        }

        /// <summary>DV120: a sniper on foot that stands and fires: it does not walk and it holds a target or fired in the last
        /// SniperHoldSecs s (between two targets it is still in its firing position).</summary>
        public bool SniperFiring => SniperSteady && !IsMoving && (AttackObject != null || nextDamageTime - AttackSpeed > World.Time - SteadyHoldSecs(this));   // DV123: a Tough's hold (ZObject.ToughSteady.cs)

        /// <summary>DV120, the spacing layer's overlap push (ZSeparation.PushShare): a sniper that stands and fires takes no share of the
        /// push against a robot of its own team that does not (that one goes round it, as round a parked gun); vehicles first and every
        /// other pair are unchanged. Counter ZWorld.SniperPushesHeld.</summary>
        internal static bool SniperHoldsAgainst(ZObject a, ZObject b)
        {
            if (!ZWorld.SniperNoPush || !a.SniperFiring || b.Kind != ZKind.Robot || b.Owner != a.Owner || b.SniperFiring) return false;
            ZWorld.SniperPushesHeld++;
            return true;
        }

        /// <summary>DV120: o walks towards this unit.</summary>
        bool SniperComes(ZObject o) => o.IsMoving && o.Dx * (double)(CenterX - o.CenterX) + o.Dy * (double)(CenterY - o.CenterY) > 0;

        /// <summary>DV120: an enemy worth stopping for: a robot, or a vehicle / gun whose crew it can snipe now.</summary>
        bool SniperStopsFor(ZObject o) =>
            o != null && o.IsUnit && !o.Destroyed && o.KillAt < 0 && o.Owner != Team.Neutral && o.Owner != Owner && CanAttackObject(o) && (o.Kind == ZKind.Robot || o.CanBeSniped() || ToughSteady);                                                                           

                                                                                                                                            
                                                                                                                                       
                                                                                                                                          
                                                        
        ZObject SniperStopTarget(ZObject except, bool walking)
        {
            if (AttackObject != null && AttackObject != except && SniperStopsFor(AttackObject) && WithinAttackRadius(AttackObject)) return AttackObject;
            ZObject best = null; double bd = double.MaxValue;
            foreach (var o in World.NearUnits(CenterX, CenterY, NbRangeReach(), World.Objects))   // 1.4 speed-up 5 (Sim/ZWorld.NeighbourGrid.cs): only the units in range, same order
            {
                if (o == except || !SniperStopsFor(o)) continue;
                double d = Dist(CenterX, CenterY, o.CenterX, o.CenterY);
                int reach = RangeTo(o); double deep = walking ? reach - ZWorld.SniperStandBand : reach;
                if (d >= bd || d > reach || (d > deep && !SniperComes(o)) || !WithinAttackRadius(o)) continue;
                bd = d; best = o;
            }
            return best;
        }
    }

    public sealed partial class ZWorld
    {
        /// <summary>DV120 switch (see ZObject.SniperSteady.cs). View/ZGame.cs sets it at every start (off in 'Zod exact'); headless
        /// default off.</summary>
        public static bool SniperSteadyDeviation = false;
                                                                                                                                           
                                                                                                                                     
                                                                                                                                                   
        public static int SniperStandBand = 16;
        /// <summary>DV120: in position, an enemy this many px outside its range does not start a new walk while its squad fires.</summary>
        public static int SniperEdgeBand = 16;
                                                                                                              
        public static double SniperHoldSecs = 1.0;
        /// <summary>DV120 part (4): a firing sniper takes no share of the overlap push against robots of its team.</summary>
        public static bool SniperNoPush = true;
        /// <summary>DV120 statistics (checks): agro / help walks ended by an enemy in range, attacks held (each hold once), attack holds
        /// kept for an enemy at the edge (ticks), agro walk-backs not walked, close-in ticks, passive checks in which a squad kept its
        /// position, overlap pushes a firing sniper did not take; per world: ticks a sniper stood to fire in front of a waypoint.</summary>
        public static int SniperAgroEnded, SniperAttackHeld, SniperKeptSpot, SniperNoReturn, SniperCloseIns, SniperHeldPosition, SniperPushesHeld;
        public int SniperStands;
    }
}
