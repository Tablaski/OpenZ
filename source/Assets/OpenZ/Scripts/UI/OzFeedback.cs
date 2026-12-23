using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                         
                                                                                                                               
                                                                                                                                 
                                                                                                       
                  
    public static class OzFeedback
    {
        public static string Url => OzLinks.Get(OzLinks.FeedbackForm);                                    // the one links file holds the address
        public const string Line = "Share your ideas, report bugs, request features";
        public const string Button = "BUG REPORTS & SUGGESTIONS";

                                                                                                             
        public static bool ProofNoOpen;
        public static string LastOpened, LastFrom;
        public static int Opened;

        public static void Open(string from)
        {
            LastOpened = Url; LastFrom = from; Opened++;
            if (ProofNoOpen) { Debug.Log($"[OpenZ Feedback] OpenURL (proof: browser not opened) from {from}: {Url}"); return; }
            Debug.Log($"[OpenZ Feedback] OpenURL from {from}: {Url}");
            Application.OpenURL(Url);
        }
    }
}
