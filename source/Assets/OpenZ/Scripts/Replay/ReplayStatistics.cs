using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using OpenZ.Sim;

namespace OpenZ.Replay
{
    internal sealed class ReplayStatistics
    {
        internal readonly List<Sample> Samples = new List<Sample>();
        internal readonly List<ReplayNote> Results = new List<ReplayNote>();
        internal readonly bool[] Teams = new bool[9];
        internal byte GuestSeats;
        internal List<(long Tick, string View)>[] LocalPerspectives;

        internal sealed class Sample
        {
            internal long Tick;
            internal bool BeginsSegment;
            internal readonly int[] Units = new int[9], Territories = new int[9];
            internal int[] Military;
        }

        internal static ReplayStatistics Read(ReplayEntry entry, CancellationToken cancellation)
        {
            using var timeline = new ReplayTimeline(entry.Path, !entry.Complete, entry.BrotliDirectory);
            var result = new ReplayStatistics();
            var records = new Dictionary<int, byte[]>();
            long interval = Math.Max(100, (timeline.EndTick - timeline.FirstTick) / 1400);
            long last = -interval;
            var eliminated = new HashSet<int>();
            for (int i = 0; i < timeline.Archive.Blocks.Count; i++)
            {
                cancellation.ThrowIfCancellationRequested();
                var block = timeline.Archive.Blocks[i];
                var frame = timeline.Read(i);
                result.GuestSeats |= frame.Seats;
                if (frame.Delta.Full) records.Clear();
                foreach (var record in frame.Delta.Changed) records[record.Key] = record.Value;
                foreach (int key in frame.Delta.Removed) records.Remove(key);
                foreach (var combat in frame.Events)
                {
                    if (combat.type != ZEventType.TeamEliminated) continue;
                    int seat = (int)combat.value;
                    if (seat < 1 || seat > 8 || !eliminated.Add(seat) ||
                        seat == entry.Header.Seat && (entry.Outcome == ReplayOutcome.Surrendered || entry.Outcome == ReplayOutcome.Exit)) continue;
                    result.Results.Add(new ReplayNote { tick = block.Tick, text = TeamColors.Name((Team)seat) + " eliminated" });
                }
                bool starts = block.Kind == ReplayBlockKind.Start;
                if (!starts && block.Tick - last < interval && i + 1 < timeline.Archive.Blocks.Count &&
                    timeline.Archive.Blocks[i + 1].Kind != ReplayBlockKind.Start) continue;
                var sample = new Sample { Tick = block.Tick, BeginsSegment = starts };
                DuelReplica.CountReplayForces(records, sample.Units);
                using var clock = new BinaryReader(new MemoryStream(records[0], false));
                clock.BaseStream.Position = 21;
                int zones = clock.ReadInt32();
                if (zones < 0 || zones != (clock.BaseStream.Length - 25) / sizeof(int))
                    throw new InvalidDataException("Invalid replay territories.");
                for (int zone = 0; zone < zones; zone++)
                {
                    int owner = clock.ReadInt32();
                    if (owner > 0 && owner < sample.Territories.Length) sample.Territories[owner]++;
                }
                for (int team = 1; team < result.Teams.Length; team++)
                    result.Teams[team] |= sample.Units[team] != 0 || sample.Territories[team] != 0;
                result.Samples.Add(sample);
                last = block.Tick;
            }
            if (entry.Outcome is ReplayOutcome.Exit or ReplayOutcome.Surrendered ||
                entry.Outcome == ReplayOutcome.Lost && !eliminated.Contains(entry.Header.Seat))
                result.Results.Add(new ReplayNote { tick = timeline.EndTick, text = entry.Outcome == ReplayOutcome.Exit ? "Left the match" : entry.Outcome.ToString() });
            result.LocalPerspectives = ReplayGuestRecorder.ReadLocalTracks(entry, cancellation);
            for (int seat = 0; seat < result.LocalPerspectives.Length; seat++)
                if (result.LocalPerspectives[seat]?.Count > 0) result.GuestSeats |= (byte)(1 << seat);
            return result;
        }

        internal Sample At(long tick)
        {
            int low = 0, high = Samples.Count;
            while (low < high)
            {
                int mid = (low + high) / 2;
                if (Samples[mid].Tick <= tick) low = mid + 1;
                else high = mid;
            }
            return low == 0 ? null : Samples[low - 1];
        }
    }
}
