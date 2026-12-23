namespace OpenZ.Sim
{
                 
                                                                                                                                         
                                                                                                                                         
                  
    public partial class ZObject
    {
        /// <summary>DV214: this unit's weapon is still reloading (the next shot is not due yet).</summary>
        internal bool Bot26Reloading => World != null && World.Time < nextDamageTime;
    }
}
