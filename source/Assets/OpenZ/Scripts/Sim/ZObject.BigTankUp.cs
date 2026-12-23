using System;

namespace OpenZ.Sim
{
                 
                                                                                                                                                  
                                                                                                                                                  
                                                                   
                                                                                                                                               
                                                                                                                                               
                                                                                                                                                  
                                                                                                                                                
                                                                                                                                           
                                                                                                                                              
                                                                                                                                           
                                                                                                                                          
                                                                                                                                                   
                                                                                                                                            
                                                                                                                                                      
                                                                                                               
                                                                                                                                               
                                                                                                                                               
                                                                                                                                              
                                                                                                                                           
                                                                                                                           
                                                                                                                                      
                                                                                                                                      
                                                                                                                                         
                                                                                                                                                  
                                                                                                                                                 
                                                                                                                 
                                                                                                                                              
                                                                                                                                              
                                                                                                                                                
                                                                                                                                             
                                                                                                            
                  
    public sealed partial class ZWorld
    {
        /// <summary>DV211 switch (static like the others). View/ZGame.cs sets it at every level start (off in 'Zod exact').</summary>
        public static bool BigTankUpDeviation = false;

                                                                                                                                              
                                                                                                               
        public const double BigTankUpLingerSeconds = 8.0;

        /// <summary>DV211 statistics (checks, all worlds): lids the rule opened (a fight that Zod's roll left shut, a target Zod never opens
        /// for, the drive in to a target, past a bridge / door lane); holds that ended after 8 s without a fight.</summary>
        public static int BigTankUpOpens, BigTankUpDowns;

        public static IDisposable BigTankUpOff() => new BigTankUpHold(false);
        public static IDisposable BigTankUpOn() => new BigTankUpHold(true);
        sealed class BigTankUpHold : IDisposable
        {
            readonly bool was = BigTankUpDeviation;
            public BigTankUpHold(bool on) { BigTankUpDeviation = on; }
            public void Dispose() { BigTankUpDeviation = was; }
        }
    }

    public partial class ZObject
    {
        double btFightAt = -1, btUntil = -1; long btTick = -1; bool btHeld;

        /// <summary>DV211: sim time this big tank last fought (-1 = not in this hold). Checks only.</summary>
        public double BigTankFightAt => btFightAt;
        /// <summary>DV211: the rule holds this big tank's lid open now (its driver up for the fight). Checks only; the view reads LidOpen.</summary>
        public bool BigTankUpHeld => btHeld;

        /// <summary>DV211: this vehicle is a Mammoth or a Bizon the rule is for (switch on, owned, crewed; a veteran crew too).</summary>
        bool BigTankUpFor => ZWorld.BigTankUpDeviation && Kind == ZKind.Vehicle && HasLid && ZBigTanks.Is(Type) && !Destroyed && Owner != Team.Neutral && Drivers.Count > 0;

        /// <summary>DV211: the big tank fights in this tick: it has a target, or its first order is an attack / agro on a live target of
        /// another side inside its agro reach (it drives in to fire).</summary>
        public bool BigTankFighting()
        {
            if (AttackObject != null) return true;
            if (Waypoints.Count == 0 || World == null) return false;
            var wp = Waypoints[0];
            if (wp.mode != WpMode.Attack && wp.mode != WpMode.Agro) return false;
            var t = World.Get(wp.refId);
            return t != null && !t.Destroyed && t.KillAt < 0 && t.Owner != Owner && Within(CenterX, CenterY, t.CenterX, t.CenterY, AgroReachTo(t));
        }

        /// <summary>DV211, in DriverFireStep right after DV87 part B (every tick of a lid tank, also in the stun hold; after the tick's move
        /// and shot, before the hatch driver's own shot): while the big tank fights, and until BigTankUpLingerSeconds after the last tick it
        /// did, the lid is open, and Zod's own close of the lid (ProcessServerLid) is set to that moment: a close drawn when the tank lets go
        /// of a target is moved there, and when 8 s pass without a fight Zod's close step shuts the lid (this step does it in a stun hold,
        /// where Zod's close step does not run).</summary>
        void BigTankUpStep(double time)
        {
            if (!ZWorld.BigTankUpDeviation || !ZBigTanks.Is(Type)) return;                       // every other vehicle, and the switch off: nothing here
            long tick = World != null ? World.TickIndex : 0;
            if ((btHeld || btDown) && tick != btTick + 1) BigTankUpRelease();                                 // this step did not run in the last tick (the tank stood empty: DV79's hold ends its tick before it): a crew in it now starts afresh
            btTick = tick;
            if (!BigTankUpFor) { if (btHeld || btDown) BigTankUpRelease(); return; }                        // emptied (with DV79 off; with it on the hold ends the tick before this step): Zod's lid
            if (BigTankFighting()) { if (btFightAt < 0 || time >= btUntil) BigTankFightStart(); btFightAt = time; btUntil = time + ZWorld.BigTankUpLingerSeconds; }                                                                                                                                               
            if (btFightAt < 0 || time >= btUntil)
            {                                                                                     // no fight for 8 s: down (Zod's close step already shut the lid at btUntil)
                if (btHeld) { BigTankUpRelease(); if (ZWorld.BigTankUpDowns < int.MaxValue) ZWorld.BigTankUpDowns++; } else if (btDown) BigTankUpRelease();
                return;
            }
            if (BigTankVetDownHold()) return;                                                                                                                                                                                    
            btHeld = true;
            if (!LidOpen)
            {
                if (HatchShutSpot(time, true)) { doCloseLid = false; return; }                     // DV87 part B: never up on a bridge or in a door lane (up again past it)
                LidOpen = true;
                if (ZWorld.BigTankUpOpens < int.MaxValue) ZWorld.BigTankUpOpens++;
            }
            doCloseLid = true; nextCloseLidTime = btUntil;                                         // Zod's own close, 8 s after the last fighting tick
        }

        /// <summary>DV211: the hold ends. No target: the lid shuts now (the driver down). A target still set (the switch turned off in a
        /// fight, a driver shot out with DV79 off): the lid stays as Zod has it and Zod's own close comes when the tank lets go of it.</summary>
        void BigTankUpRelease()
        {
            btHeld = btDown = false; btFightAt = btUntil = -1;
            if (AttackObject == null) LidOpen = false;
            doCloseLid = false;
        }
    }
}
