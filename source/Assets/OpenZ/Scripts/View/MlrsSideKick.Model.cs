using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                                
                                                                  
                                                                                                                                          
                                                                                                                                               
                                                                                                                                                 
                                                                                                                                                
                                                                                                                                              
                                                                                                                                              
                                                                                                                                             
                                                                                               
                  
    public partial class MlrsSideKick
    {
        float backM = BackM, rollDeg = RollDeg; bool sized, restBeforeAim;

        /// <summary>Fire, once the kicked node is found: the model's sizes, and whether the kicked node carries muzzles.</summary>
        void ModelSizes()
        {
            if (sized || !rack) return;
            sized = true;
            if (OzMlrs.BoxModel(transform)) { backM = OzMlrs.KickBackV2; rollDeg = OzMlrs.KickRollV2; }   // the first v2 model's box only; the v2 on v1's model kicks as v1
            foreach (var t in rack.GetComponentsInChildren<Transform>(true))
                if (t != rack && t.name.Contains("Muzzle")) { restBeforeAim = true; break; }
        }

        /// <summary>The launcher back at its rest before UnitAim's solve (only where the kicked node carries muzzles).</summary>
        void Update()
        {
            if (!restBeforeAim || !wrote || !rack) return;
            rack.localPosition = restPos; rack.localRotation = restRot;
        }

                                                                                                                                           
        public float KickBackNow => backM;
        public float KickRollNow => rollDeg;
        public bool RestBeforeAim => restBeforeAim;
                                                                                                                                           
        public float KickNow => Mathf.Clamp(kx, -0.3f, 1.2f);
        public float RollNow => Mathf.Clamp(rx, -1.2f, 1.2f);
    }
}
