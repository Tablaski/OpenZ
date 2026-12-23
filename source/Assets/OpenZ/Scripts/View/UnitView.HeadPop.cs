using System.Collections;
using OpenZ.Sim;
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                     
                                                                                                                                       
                                                                                                                 
                            
                                                                                                                                    
                                                                                                          
                                                                                                                                       
                                     
                                                                                                                              
                                                                                                                                    
               
                                                                                                                      
                  
    public partial class UnitView
    {
        public const string HeadPopEvent = "dst_head_pop";
        public static float HeadCallDelay = 0.3f, HeadClatterDb = 4f;
        public static int HeadPops;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void HeadPopStatics() { HeadPops = 0; }

                                                                                                          
        void HeadPop(Vector3 at)
        {
            HeadPops++;
            AudioDirector.Fire(HeadPopEvent, at, Obj != null ? Obj.Id : -1);
        }

        /// <summary>UnitView.Headshot.cs: the loose head (the can's physics) clatters louder than a can. True = it was thrown.</summary>
        static bool HeadThrown(AnticCan can)
        {
            if (!can) return false;
            can.clatterGain = Mathf.Pow(10f, HeadClatterDb / 20f);
            return true;
        }

        /// <summary>UnitView.Headshot.cs: the call, a moment after the pop (on CombatAudio, which outlives the dead robot's view).</summary>
        static void HeadCallLater(string pool)
        {
            if (HeadCallDelay > 0f && CombatAudio.I && CombatAudio.I.isActiveAndEnabled) CombatAudio.I.StartCoroutine(SayAfter(pool, HeadCallDelay));
            else AudioDirector.Say(pool);
        }

        static IEnumerator SayAfter(string pool, float delay)
        {
            yield return new WaitForSeconds(delay);
            AudioDirector.Say(pool);
        }

                                                                                                                                    
                                                                                           
        public static bool HeadshotRound(int targetId, int shooterId)
        {
            var w = ZGame.I ? ZGame.I.World : null;
            var t = w != null && targetId >= 0 ? w.GetAny(targetId) : null;
            return t != null && t.Kind == ZKind.Robot && t.HeadshotBy >= 0 && t.HeadshotBy == shooterId;
        }
    }
}
