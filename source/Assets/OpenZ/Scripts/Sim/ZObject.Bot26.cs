namespace OpenZ.Sim
{
    /// <summary>
    /// 1.6 kit ai16_2026, DV214 "the 2026 AI difficulty" (Sim/ZBot26.cs): one read-only fact the new computer player reads about a unit.
    /// A player sees a unit fire and then pause; the brain asks the same compare the sim makes itself before a shot. Nothing is written.
    /// </summary>
    public partial class ZObject
    {
        /// <summary>DV214: this unit's weapon is still reloading (the next shot is not due yet).</summary>
        internal bool Bot26Reloading => World != null && World.Time < nextDamageTime;
    }
}
