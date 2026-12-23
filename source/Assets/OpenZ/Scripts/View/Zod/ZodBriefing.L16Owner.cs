                                                                   
                                                                                                                                         
                                                                                                                                 
                                                                                          
                                                                                                                                     
                                                                                                                  
                                                                                                            
namespace OpenZ
{
    public sealed partial class ZodBriefing
    {
        public static int StartLinesSkipped { get; private set; }

        /// <summary>StartLineBegin: true = this briefing plays no announcer start line.</summary>
        bool StartLineSkipped(Perf p)
        {
            if (p?.line == null || p.line.host != "boys" && p.line.host != OzL10Briefing.ShuttleHost) return false;   // 1.6 kit l10_briefings: no announcer line over the shuttle's opening
            StartLinesSkipped++;
            lastStartLine = "not played: the two robots hold this briefing (" + p.id + ")";
            UnityEngine.Debug.Log("[ZodCameo] briefing start line " + lastStartLine);
            return true;
        }
    }

    public sealed partial class ZodFlyover
    {
        /// <summary>The hand-held danger camera and crash zooms of the whole screen in the crocodile shots (off: the chase is close only in
        /// the briefing window now; the whole screen shows it from far).</summary>
        public static bool FullScreenDanger = false;
    }
}
