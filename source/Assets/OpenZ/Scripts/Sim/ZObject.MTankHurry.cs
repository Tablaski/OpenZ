using System;

namespace OpenZ.Sim
{
                 
                                                                                                                                       
                                                                                                                                       
                                                                                                                                          
                                                                                                                                           
                                                                                                                                            
                                                                                                                                          
                                                                                                                                          
                                                                                                                                          
                            
                  
    public partial class ZObject
    {
        /// <summary>DV150: sim time of the last enemy shell aimed at this unit, and of the last one from beyond its own range.</summary>
        public double IncomingAt = -100, IncomingFarAt = -100;

        internal void NoteIncoming(ZObject a, double time)
        {
            IncomingAt = time;
            if (Dist(CenterX, CenterY, a.CenterX, a.CenterY) > RangeTo(a)) IncomingFarAt = time;
        }

        bool MTankHurry(out double s)
        {
            s = 1.0;
            if (!ZWorld.MTankHurryDeviation || Kind != ZKind.Vehicle || Type != ZMTank.Type || Owner == Team.Neutral || Drivers.Count == 0 || Waypoints.Count == 0) return false;
            var m = Waypoints[0].mode;
            if (m != WpMode.Dodge && m != WpMode.Attack && m != WpMode.Agro) return false;     // fighting / sidestepping only, never a plain Move
            double t = World.Time, w = ZWorld.MTankHurrySec;
            if (t - IncomingAt > w && t - LastEnemyHit > w) return false;                        // not under fire
            s = t - IncomingFarAt <= w ? ZWorld.MTankHurryFarMul : ZWorld.MTankHurryMul;
            return true;
        }
    }

    public sealed partial class ZWorld
    {
        /// <summary>DV150 switch (code switch; ZGame: with DV145, off in 'Zod exact'; headless default off).</summary>
        public static bool MTankHurryDeviation = false;
        public static double MTankHurryMul = 1.10, MTankHurryFarMul = 1.15, MTankHurrySec = 3.0;

                                                                                                                                               
        public static IDisposable MTankHurryOff() => new MTankHurryOffHold();
        sealed class MTankHurryOffHold : IDisposable
        {
            readonly bool was = MTankHurryDeviation;
            public MTankHurryOffHold() { MTankHurryDeviation = false; }
            public void Dispose() { MTankHurryDeviation = was; }
        }

        /// <summary>DV150: a shell launched at a medium tank of another team is noted on it (ZWorld.AddMissile: every shell source).</summary>
        void NoteIncoming(ZMissile m)
        {
            if (!MTankHurryDeviation || m == null || m.debris) return;
            var t = Get(m.targetId); if (t == null || t.Type != ZMTank.Type) return;
            var a = GetAny(m.attackerId); if (a == null || a.Owner == t.Owner) return;
            t.NoteIncoming(a, Time);
        }
    }
}
