using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                         
                                                                                             
                                                                                                                                                                                  
                                                                                                                                             
                                                                                                         
                                                                                                                               
                                                                                                                                                         
                                                                                                             
                  
    public static class OzStopMoveLayout
    {
        public static readonly OzRect Stop = new OzRect(366, 108, 70, 24);
        public static readonly OzRect Progress = new OzRect(OzLayout.ProdProgress.x, OzLayout.ProdProgress.y, 249, OzLayout.ProdProgress.h);
    }

                 
                                                                                                                                           
                                                                                                                                             
                                                                                                                                       
                                                                                                                                           
                                                                                                                                                  
                                                                                                                                                        
                  
    public partial class OpenZProductionWindow
    {
        RectTransform progRoot;
        bool stopMoved;

        /// <summary>The progress bar's width in window units (Refresh: the moving edge and the sheen).</summary>
        float ProgressW => stopMoved ? OzStopMoveLayout.Progress.w : OzLayout.ProdProgress.w;

        partial void StopMoveBuild()
        {
            progRoot = progFill.rectTransform.parent as RectTransform;
            StopMoveLayout(true);
        }

        /// <summary>kit = STOP in the header (1.4), else the 1.3 places (the layout check's before picture).</summary>
        partial void StopMoveLayout(bool kit)
        {
            if (progRoot == null) return;
            stopMoved = kit;
            var s = kit ? OzStopMoveLayout.Stop : OzBuildMenuLayout.Stop;
            bStop.Rt.SetParent(kit ? body : actionsRoot, false);
            bStop.Rt.Place(s); Rehatch(bStop, s.Size);
            progRoot.Place(kit ? OzStopMoveLayout.Progress : OzLayout.ProdProgress);
        }
    }
}
