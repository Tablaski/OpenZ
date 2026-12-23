                                                                                                                                
namespace OpenZ
{
    public sealed partial class ZodComms
    {
                                                                                                                                            
                                                                                                                   
        public void CloseNow()
        {
            if (state == State.Closed) return;
            state = State.Closed; stateAt = OzMotion.Now;
            burstK = 0f; burstFrom = burstUntil = -10f; Burst = 0f; blueOn = false;
            if (win) win.gameObject.SetActive(false);
        }
    }
}
