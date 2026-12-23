using System.Collections.Generic;
using UnityEngine;

namespace OpenZ
{
    // Only the final fort cinematic. This never changes the match, awards credit,
    // affects a Unit Editor preview, or breaks the permanent rim of the level.
    public sealed partial class OpenZFortShockwave
    {
        const float FallReach = 29f;
        const int FallLimit = 8;
        struct Fault
        {
            public RockPillar rock;
            public float distance, crack, slip;
        }
        List<Fault> faults;
        int nextFault;

        // Local variation must not advance Unity or simulation random state.
        static float Joint(int id, int salt)
        {
            uint x = unchecked((uint)(id * 16381 + salt));
            x = unchecked((x ^ (x >> 16)) * 0x7feb352dU);
            x = unchecked((x ^ (x >> 15)) * 0x846ca68bU);
            return ((x ^ (x >> 16)) & 65535U) / 65535f;
        }

        void FindFaults()
        {
            if (!OpenZEnding.Running || !ZGame.I || ZGame.I.World == null) return;
            var world = ZGame.I.World;
            foreach (var r in OzLiveSet<RockPillar>.All)
            {
                if (!r || r.simId < 0 || !r.CanFracture || r.gameObject.scene != ZGame.I.gameObject.scene) continue;
                var d = r.transform.position - centre;
                float flat2 = d.x * d.x + d.z * d.z;
                if (flat2 > FallReach * FallReach) continue;
                var o = world.Get(r.simId);
                if (o == null || o.Type != "rock" || o.Destroyed) continue;
                float dist = Mathf.Sqrt(flat2);
                // Bias the near, exposed and already cracked columns. Keep intact
                // columns between failures so the whole formation never pops out.
                float cost = dist + 7f * Joint(r.simId, 17) - (o.Health * 2 <= o.MaxHealth ? 4f : 0f);
                var f = new Fault { rock = r, distance = dist, crack = cost };
                (faults ??= new List<Fault>(16)).Add(f);
            }
            if (faults == null) return;
            faults.Sort((a,b) => a.crack != b.crack ? a.crack.CompareTo(b.crack) : a.rock.simId.CompareTo(b.rock.simId));
            int keep = Mathf.Min(FallLimit, Mathf.CeilToInt(faults.Count * .44f));
            faults.RemoveRange(keep, faults.Count - keep);
            // The ring travels over the actual terrain. First a puff at its foot,
            // then the fractured column gives way and throws chunks outward.
            for (int i = 0; i < keep; ++i)
            {
                var f = faults[i];
                f.crack = TimeAt(f.distance) + Mathf.Max(0, SurfaceLag(f.rock.transform.position));
                f.slip = .09f + .18f * Mathf.InverseLerp(9, FallReach, f.distance)
                    + .23f * Joint(f.rock.simId, 337);
                faults[i] = f;
            }
            faults.Sort((a,b) => a.crack != b.crack ? a.crack.CompareTo(b.crack) : a.rock.simId.CompareTo(b.rock.simId));
        }

        void AdvanceFaults()
        {
            if (faults == null || !OpenZEnding.Running) return;
            int budget = 3;
            while (nextFault < faults.Count && faults[nextFault].crack <= age && budget-- > 0)
            {
                var f = faults[nextFault++];
                if (!f.rock || !f.rock.CanFracture) continue;
                f.rock.Fracture(centre, f.slip);
            }
            if (nextFault >= faults.Count) faults = null;
        }
    }
}
