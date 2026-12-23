                                                                                                                                
                                                                                                                                       
                                                                                                                                        
                                                                                                                                    
                                                                      
                                                                                                                                
                                                                                                       
                                                                                                                         
                                                                                                                                   
                                                                        
                                                              
                                                                                                                              
using UnityEngine;

namespace OpenZ
{
    public sealed partial class OzL16LoungerSet
    {
        /// <summary>Play check: the contact sounds of this ending's toss that the sound table really started, and their events.</summary>
        public static int TossHeard;
        public static string TossHeardEvents = "";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void TossSoundStatics() { TossHeard = 0; TossHeardEvents = ""; }

                                                                                                                                          
        static string TossHitEvent(OzLoungerToss d, int i)
        {
            if (i == 0) { TossHeard = 0; TossHeardEvents = ""; }                                          // a new toss
            string ev = d != null && d.hitEv != null && i < d.hitEv.Length ? d.hitEv[i] : null;
            if (string.IsNullOrEmpty(ev) || !AudioDirector.Has(ev)) ev = d != null ? d.ev : null;
            return ev;
        }

        /// <summary>The toss's contact i was sent: count it when the sound table started it.</summary>
        static void TossHitHeard(string ev, bool started)
        {
            if (started) TossHeard++;
            TossHeardEvents += (TossHeardEvents.Length > 0 ? ", " : "") + ev + (started ? "" : " (not started)");
        }

        /// <summary>Play check: the toss's contacts, the sounds started, their events.</summary>
        public static string TossSoundStatus() => $"can toss sounds: contacts {TossHits}, started {TossHeard} ({TossHeardEvents}); {TossStatus}";
    }
}
