                                                                                                                                            
                                                                                                                                          
                                                                                                                                      
                                                                                                                                     
                                                                                                                                   
                                                                                                                                       
                                                                                                                                   
                                                                                                                                 
using UnityEngine;

namespace OpenZ
{
    public sealed partial class OzPlayableShuttle
    {
        bool stageShip;

                                                                                                                                    
                                                                                                                                                         
        public static OzPlayableShuttle StageRig(GameObject go)
        {
            if (!go) return null;
            var me = go.GetComponent<OzPlayableShuttle>(); if (!me) me = go.AddComponent<OzPlayableShuttle>();
            if (me.Obj != null) return null;                                                             // a real unit's view: never touched from a stage
            me.stageShip = true;
            for (int i = 0; i < 4; i++) { me.legs[i] = FindDeep(go.transform, LegNames[i]); if (me.legs[i]) me.legRest[i] = me.legs[i].localPosition; }
            if (!me.legs[0] || !me.legs[1] || !me.legs[2] || !me.legs[3]) return me;
            me.FootParts = me.SplitFootParts();                                                          // the pads' lamps and neon rings ride on their legs, as in the game
            if (!me.SuspReady()) return me;                                                              // (logs why when the model is not the measured one)
            if (LegsFoldOn) me.LegsFit();
            return me;
        }

        /// <summary>The stage ship's legs are on the game's rigs (the suspension and the fold both fitted).</summary>
        public bool StageLegsReady => stageShip && susRig != null && legsOk && legsRig != null;
        /// <summary>The suspension alone is fitted (the legs can stroke; no fold).</summary>
        public bool StageSuspReady => stageShip && susRig != null;

        /// <summary>Poses the stage ship's legs: fold 0 = down .. 1 = folded flat under the belly (the game's own motion: piston closes, the
        /// leg swings about its hinge, the pad tucks); h0..h3 = each foot's place under its parked place along the ship's up (m; FL FR BL
        /// BR; + = hanging out on its piston, - = the strut pushed up into its pod). Call after the ship's root is placed.</summary>
        public void StageLegs(float fold, float h0, float h1, float h2, float h3)
        {
            if (!stageShip || susRig == null) return;
            legsPh = LegsFoldOn && legsOk && legsRig != null ? Mathf.Clamp01(fold) : 0f; legsDir = 0;
            susX = 0f; susRk = Quaternion.identity;
            susD[0] = h0; susD[1] = h1; susD[2] = h2; susD[3] = h3;
            for (int i = 0; i < 4; i++)
            {
                if (!legs[i]) continue;
                SuspLeg(i, legs[i], 0f);
                LegsFoldLeg(i);
            }
            FootGlow();
        }
    }
}
