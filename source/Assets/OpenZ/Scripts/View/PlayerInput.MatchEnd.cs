using OpenZ.Sim;
using UnityEngine;
using UnityEngine.InputSystem;

namespace OpenZ
{
                 
                                                                                                                                          
                                                                                                                                           
                                                                                                                                          
                                                                                                                                         
                                                                                                                                         
                                                                                                                                        
                                                                                                                                           
                                                                                                                                          
                                                                                                                           
                  
    public partial class PlayerInput
    {
        /// <summary>The match is decided: the world takes no selection, order or hover from the player.</summary>
        public static bool MatchDecided(ZWorld w) => w != null && !w.NoGameEnd && (w.GameOver || OpenZEnding.Running) && !GateBattery.Running;
                                                                                                                                   
        public static int EndLockFrames, EndLockDropped, EndLockRefused;

        /// <summary>Update, before anything reads the pointer: true = the match is decided, the frame's world input is over.</summary>
        bool EndLockStep(Mouse mouse, Vector2 mp)
        {
            if (!MatchDecided(W)) return false;
            EndLockFrames++;
            if (Selection.Count > 0) { EndLockDropped += Selection.Count; Selection.Clear(); }
            Hover = null;
            if (Placing != null) CancelPlace();
            pending.Clear(); PatrolArmed = false; lDown = dragging = false;
            if (InView(mp) && (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasReleasedThisFrame)) EndLockRefused++;
            return true;
        }
    }
}
