using System;
using System.Collections.Generic;

namespace OpenZ.Sim
{
                 
                                                                                                                                       
                                                                                                                                         
                                                                                                                                            
                                                                                                                                           
                                                                                                                                    
                                                                                                                                              
                                                                                                                                             
                                                                                                                                            
                                                                                                                                          
                                                                                                                                           
                                                                                                                                           
                                                                                                                                         
                                                                                                                       
                  
    public partial class ZObject
    {
        /// <summary>A grunt or psycho on foot, the jeep (its gun) or the gatling gun: the four small arms of DV212.</summary>
        internal bool IsSmallArm => ZWorld.IsSmallArmType(Kind, Type);

        /// <summary>DV212: the HP a body hit of this shooter removes from t, given d = today's (DV78 pair or HullDamage).</summary>
        int SmallArmsHit(ZObject t, int d)
        {
            if (!IsSmallArm || IsFortDefender) return d;
            if (ZWorld.SmallArmsDeviation && t.IsRobot && !t.IsFortDefender && t.Type != ZEvilZod.Type)
            {
                int v = ZWorld.SmallArmsRobotHit(Type, t.Type);
                return v > d ? v : d;                                                     // never lower than today
            }
            if (ZWorld.SmallArmsZ95Deviation && (t.Kind == ZKind.Vehicle || t.Kind == ZKind.Cannon) && ZWorld.SmallArmsHullQuarter(Type))
                return Math.Max(1, (d + ZWorld.SmallArmsHullDivisor / 2) / ZWorld.SmallArmsHullDivisor);   // part 2: a quarter, rounded, at least 1
            return d;
        }
    }

    public sealed partial class ZWorld
    {
        /// <summary>DV212 part 1 switch. Static like RiflePairDeviation: ZGame sets it at every start (on; off in 'Zod exact'); off by
        /// default so every headless world (parity rows, tests) keeps today's damage.</summary>
        public static bool SmallArmsDeviation = false;

                                                                                                                                          
                                                                               
        public static bool SmallArmsZ95Deviation = false;

        /// <summary>Holds both DV212 switches for a block (the parity report's Zod rows and probes, checks), then puts them back.</summary>
        public static IDisposable SmallArmsOff() => new SmallArmsHold(false, false);
        public static IDisposable SmallArmsOn() => new SmallArmsHold(true, false);
        sealed class SmallArmsHold : IDisposable
        {
            readonly bool was = SmallArmsDeviation, wasZ95 = SmallArmsZ95Deviation;
            public SmallArmsHold(bool on, bool z95) { SmallArmsDeviation = on; SmallArmsZ95Deviation = z95; }
            public void Dispose() { SmallArmsDeviation = was; SmallArmsZ95Deviation = wasZ95; }
        }

        /// <summary>DV212 for the Unit editor's stats (View/OzUeLiveStats.cs VsGrunt): the HP one hit of this unit type removes from a
        /// grunt with DV212 on, given today's value d (the DV78 pair or the damage). Any other type: d.</summary>
        public static int SmallArmsVsGrunt(string type, int d)
        {
            if (type != "grunt" && type != "psycho" && type != "jeep" && type != "gatling" && type != ZHovercraft.Type) return d;
            int v = SmallArmsRobotHit(type, "grunt");
            return v > d ? v : d;
        }

                                                                                                                                          
                                                                                                                                           
                                                                                                                                 
                                                                                                                                         
        public static readonly Dictionary<string, int> VsRobotHit = new Dictionary<string, int>
        {
            ["grunt"] = 100,
            ["psycho"] = 40,
            ["jeep"] = 45,
            ["gatling"] = 75,
        };

        /// <summary>DV212: shooter / target pairs that take the place of VsRobotHit. grunt>grunt 155 = 7 hits fell a grunt, the original
        /// Z's 7 (5 of 30 HP; DV78 125 = 9 hits, Zod 11 = 99).</summary>
        public static readonly Dictionary<(string attacker, string target), int> SmallArmsPair = new Dictionary<(string attacker, string target), int>
        {
            [("grunt", "grunt")] = 155,
        };

        /// <summary>DV212 part 2: hull hit = today's / SmallArmsHullDivisor (rounded, at least 1) for these shooters.</summary>
        public const int SmallArmsHullDivisor = 4;
                                                                                                                                             
        public const double SmallArmsZ95CrewRoll = 60.0 / 128.0;

        public static bool IsSmallArmType(ZKind kind, string type) =>
            kind == ZKind.Robot ? (type == "grunt" || type == "psycho") : kind == ZKind.Vehicle ? (type == "jeep" || type == ZHovercraft.Type) : kind == ZKind.Cannon && type == "gatling";

        internal static bool SmallArmsHullQuarter(string type) => type == "psycho" || type == "jeep" || type == "gatling" || type == ZHovercraft.Type;

        /// <summary>DV212: the vs-robot hit of attacker type on target type (0 = none listed).</summary>
        public static int SmallArmsRobotHit(string attacker, string target)
        {
            if (attacker==ZHovercraft.Type) attacker="gatling";
            if (SmallArmsPair.TryGetValue((attacker, target), out int p)) return p;
            return VsRobotHit.TryGetValue(attacker, out int v) ? v : 0;
        }

        /// <summary>DV212 part 2: the crew roll of a small arm at least Z95's 60/128 (off: sc as it is).</summary>
        internal static double SmallArmsCrewRoll(ZObject attacker, double sc) =>
            SmallArmsZ95Deviation && attacker != null && attacker.IsSmallArm && sc < SmallArmsZ95CrewRoll ? SmallArmsZ95CrewRoll : sc;

        /// <summary>DV212 part 2: a crew hit of a small arm removes at least the shooter's hit on a grunt (off: d as it is).</summary>
        internal static int SmallArmsDriverHit(ZObject attacker, int d)
        {
            if (!SmallArmsZ95Deviation || attacker == null || !attacker.IsSmallArm) return d;
            int v = SmallArmsRobotHit(attacker.Type, "grunt");
            return v > d ? v : d;
        }
    }
}
