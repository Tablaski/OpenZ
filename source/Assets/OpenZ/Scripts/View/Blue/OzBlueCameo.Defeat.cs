// OpenZ, GPL-3.0
namespace OpenZ
{
    public sealed partial class OzBlueCameo
    {
        static readonly bool DotReady = true;
        static void PrepareDefeat(ResultPair p)
        {
            const string ez = OzBlueScenes.EvilZod, sk = OzBlueScenes.Sidekick;
            if (p.id == "A")
                p.outro = ReportTrack(p, "BLA", .60f, .73f,
                    ("BLA1", sk, "We’re surrounded, sir!", 0f),
                    ("BLA2", ez, "All according to plan!", .13f),
                    ("BLA3", sk, "The enemy’s all over us!", .08f),
                    ("BLA4", ez, "Now, where’s my damn return ticket?!", .22f));
            else if (p.id == "C")
                p.outro = ReportTrack(p, "BLC", .60f, 1.40f,
                    ("BLC1", ez, "What happened to my fort?!", 0f),
                    ("BLC2", sk, "The Reds took it, sir.", .13f),
                    ("BLC3", ez, "Then what’s that little blue dot running away so damn fast?", .18f),
                    ("BLC4", sk, "That’s us, sir.", .82f));
            else
                p.outro = ReportTrack(p, "BLB", .60f, .82f,
                    ("BLB1", ez, "We might have lost the battle… but NOT THE WAR!", 0f),
                    ("BLB2", sk, "Technically, sir, it’s just you and me now.", .23f),
                    ("BLB3", ez, "Then get packing!", .39f));
        }
    }
}
