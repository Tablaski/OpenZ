namespace OpenZ.EditorTools
{
    /// <summary>
    /// The menus of the Unit editor's Arctic floor checks. The counted lines on paper
    /// (View/OzUeArctic.cs SelfCheck: any time, also outside Play) and the Play check (View/OzUeArcticCheck.cs); its frames and report
    /// </summary>
    public static class OzV16UeArcticMenu
    {
        static string Proof(string f) => System.IO.Path.GetFullPath(System.IO.Path.Combine(UnityEngine.Application.dataPath, "../../../../work/staging/v1_6/kits/ue16_arctic_backdrop/proof/" + f));

        [UnityEditor.MenuItem("OpenZ/V1.6/Unit Editor: Arctic Counted Lines")]
        static void Lines()
        {
            var log = new System.Text.StringBuilder();
            int fails = OpenZ.OzUeArctic.SelfCheck(log);
            string text = "[OpenZ V1.6 UE Arctic] counted lines: " + (fails == 0 ? "all PASS" : fails + " FAIL") + "\n" + log;
            if (fails == 0) UnityEngine.Debug.Log(text); else UnityEngine.Debug.LogError(text);
        }

        [UnityEditor.MenuItem("OpenZ/V1.6/Unit Editor: Arctic Check (Play, the unit editor open)")]
        static void Play()
        {
            if (!UnityEngine.Application.isPlaying) { UnityEngine.Debug.LogWarning("[OpenZ V1.6] UE Arctic check: enter Play and open the Unit editor first."); return; }
            OpenZ.OzUeArcticCheck.Begin(Proof("play/" + System.DateTime.Now.ToString("yyyyMMdd_HHmm")));
        }
    }
}
