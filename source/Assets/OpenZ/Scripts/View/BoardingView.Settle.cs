namespace OpenZ
{
                 
                                                                                                                                             
                                                                                                                                       
                                                                                                                                     
                  
    public partial class BoardingView
    {
        /// <summary>How long a saved robot's drawn offset may step back while it stands (s).</summary>
        public static float DoorwaySettleSec = 5f;
                                                                  
        public static int DoorwaySettles;

        void DoorwaySettle(UnitView live)
        {
            if (!live) return;
            live.SettleOnSimSpot(DoorwaySettleSec); DoorwaySettles++;
        }
    }
}
