namespace OpenZ.Sim
{
                 
                                                                                                                                      
                                                                                                                                   
                                                                                                                                      
                                                                                                                                     
                                                                                                                                      
                                                                                                                                  
                                                                                                                                    
                                                                                                                                            
                  
    public sealed partial class ZPathing
    {
        /// <summary>The pair may overlap under the option: same team, at least one of the two moving.</summary>
        public static bool OverlapPair(ZObject a, ZObject b) =>
            ZWorld.FriendsOverlap && a.Owner == b.Owner && a.Owner != Team.Neutral && (Moving(a) || Moving(b));
    }

    public sealed partial class ZWorld
    {
        /// <summary>FRIENDLY UNITS OVERLAP (off in the rule file; View/ZGame.cs and the Options row set it from oz_overlap, never in
        /// 'Zod exact').</summary>
        public static bool FriendsOverlap = false;
    }
}
