using OpenZ.Sim;

namespace OpenZ
{
                 
                                                                                                                                            
                                                                                                                                       
                                                                                                                                         
                                                                                                                                          
                                                                                                                                             
                                                                                                                                              
                                                                
                  
    public partial class UnitAim
    {
        /// <summary>Bind: SlewFor's slew with the drawn model's own launcher limits (the MLRS v2); every other unit and model as it was.</summary>
        static Slew ModelSlew(Slew s, ZObject o, UnitView v)
        {
            if (o == null || !v || o.Kind != ZKind.Vehicle || o.Type != OzMlrs.Type || !OzMlrs.BoxModel(v.transform)) return s;   // the first v2 model's box only; the v2 on v1's model keeps v1's limits
            s.pitchMin = OzMlrs.PitchMinV2; s.pitchMax = OzMlrs.PitchMaxV2;
            return s;
        }

                                                                                                  
        public float PitchMinNow => slew.pitchMin;
        public float PitchMaxNow => slew.pitchMax;
    }
}
