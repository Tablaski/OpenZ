using UnityEngine;

namespace OpenZ
{
    /// <summary>OpenZ 1.6 kit perf16_viewloops: PlayerInput.Cam read the RtsCamera's Camera with GetComponent on every call (many calls
    /// per hover pass). The component is kept per RtsCamera and fetched again when the RtsCamera changes or the Camera is gone, so the
    /// same Camera (or the same null) is returned. Switch OzViewLoops.CamCache.</summary>
    public partial class PlayerInput
    {
        RtsCamera ozCamOf; Camera ozCam;

        Camera OzCachedCam()
        {
            if (!ReferenceEquals(ozCamOf, cam) || !ozCam) { ozCamOf = cam; ozCam = cam.GetComponent<Camera>(); }
            return ozCam;
        }
    }
}
