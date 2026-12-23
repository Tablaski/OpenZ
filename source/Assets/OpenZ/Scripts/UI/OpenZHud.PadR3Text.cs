                                                                                                                                          
                                                                                                                                           
                                                                                               
namespace OpenZ
{
    public partial class OpenZHud
    {
                                                                                                        
        public const string PadR3Key = "L3 · R3", PadR3Text = "Exit crew · last message", PadR3TextPause = "Exit crew · tactical pause";
        OzText padR3Label;

                                                                                                        
        void PadR3Keep(string column, string key, OzText label) { if (column == "Pad" && key == PadR3Key) padR3Label = label; }

                                                                                              
        void PadR3Refresh() { if (padR3Label != null) padR3Label.Set(OzTacticalPause.TakesLastMessageKey ? PadR3TextPause : PadR3Text); }
    }
}
