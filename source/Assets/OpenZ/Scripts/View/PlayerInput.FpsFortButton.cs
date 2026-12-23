                                                                                                                                           
// wall SELF DESTRUCT panel's press (View/OzFpsFortButton.cs).
using OpenZ.Sim;

namespace OpenZ
{
    public partial class PlayerInput
    {
                                                                                                                                                           
                                                                                                                                                     
                                                                                                                                                         
                                                                                                                                          
        internal bool FpsEnterFort(ZObject u, ZObject f)
        {
            if (u == null || f == null || W == null || !f.IsFort || f.Destroyed || f.Owner == Team.Neutral || f.Owner == SideOf(u)) return false;
            int x = f.LocX + 80, y = f.LocY + (f.Type == "fort_front" ? 80 : 48);                             // the middle of Zod's door rectangle (OnFortDoor)
            var wp = BuildWaypoint(u, f, x, y, false, false);
            return wp.mode == WpMode.EnterFort && W.SendWaypoints(SideOf(u), u, new[] { wp });
        }
    }
}
