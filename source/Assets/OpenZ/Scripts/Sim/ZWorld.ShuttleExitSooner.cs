using System;

namespace OpenZ.Sim
{
                 
                                                                                                                                              
                                                                                                                                          
                                                                                                                                              
                                                                                                                                              
                                                                                                                      
                                                                                                                                              
                                                                                                                                              
                                                                                                
                                                                                                                                       
                                                                                                                                           
                                                                                                                                                 
                                                                                                  
                  
    public partial class ZObject
    {
        /// <summary>K426: standing on the ground after its touchdown, not yet level (a crash landing: it crashes, rests tilted or rights itself):
        /// EXIT is taken now and carried out once it stands level. False with the switch off and for every other unit.</summary>
        public bool ShuttleExitWhileRighting => ZWorld.ShuttleExitSoonerOn && IsShuttle && !Destroyed && World != null
                                                && ShuttleState == ZShuttleState.Landed && ShuttleLift <= 0 && ShuttleTouchdownAt >= 0 && World.Time >= ShuttleTouchdownAt;
    }

    public sealed partial class ZWorld
    {
        /// <summary>K426 switch (the game: on; checks may switch it off to see the old rules: EXIT only once level, the crash 1.4 + 1.0 + 1.2 s).</summary>
        public static bool ShuttleExitSoonerOn = true;
        /// <summary>K426: a crash landing's timing after the touchdown (s): the crash (the slam, the bounce, the other side, the slump and the
        /// slide), the tilted rest, the self-righting.</summary>
        public const double ShuttleSoonerCrashSec = 0.8, ShuttleSoonerRestSec = 0.2, ShuttleSoonerLevelSec = 0.7;
        /// <summary>K426: the same before (the switch off).</summary>
        public const double ShuttleOldCrashSec = 1.4, ShuttleOldRestSec = 1.0, ShuttleOldLevelSec = 1.2;
    }
}
