namespace OpenZ
{
                 
                                                                                                                                             
                                                                                                                                               
                                                                                                                                           
                                                                                                                                              
                                                                                                 
                                                                                                                                             
                                                                                                                                       
                                                                     
                  
    public sealed partial class OzPlayableShuttle
    {
                                                                                             
        public int KickDeathBakes { get; private set; }

        void KickflipDeathBake()
        {
            if (flip.Phase == OzKickflipPhase.Idle && !kickOn) return;
            bool gone = Obj == null || game == null || game.World == null || Obj.Destroyed || Obj.KillAt >= 0 || game.World.Get(Obj.Id) != Obj || BrokenUp || dying || crashing;
            if (!gone) return;
            if (!kickOn && KickNow.Active) KickPose(true, true);                                                 // the picture's last flipped pose (the gate had put the level one back)
            kickOn = false; kickGimballed = false; flip.Kill(); KickNow = default; KickBaked++; KickDeathBakes++;
            for (int i = 0; i < kickLampDimmed.Length; i++) kickLampDimmed[i] = false;                          // the lamps stay as drawn and go out with the ship
            for (int h = 0; h < kickLightDimmed.Length; h++) kickLightDimmed[h] = false;
        }
    }
}
