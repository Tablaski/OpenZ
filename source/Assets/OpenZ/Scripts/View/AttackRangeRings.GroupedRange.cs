// OpenZ (GPL-3.0). Adapted from the OpenZ 1.6 grouped range display.
using UnityEngine;

namespace OpenZ
{
    public partial class AttackRangeRings
    {
        readonly OzRingUnion groupedRange = new OzRingUnion();
        const float UnionMoveSquared = 0.1f * 0.1f;
        float unionSolvedAt;

        void UpdateGroupedRange()
        {
            bool enabled = unionSameType && OzGroupedRangeOption.On;
            if (!enabled && groupedRange.Count == 0) return;
            int count = 0;
            bool membershipChanged = false, radiusChanged = false, moved = false;
            foreach (var ring in rings)
            {
                int previous = ring.unionIndex;
                ring.unionIndex = enabled && !ring.gun && ring.curR > 0f ? count++ : -1;
                if (ring.unionIndex < 0) continue;

                int i = ring.unionIndex;
                if (previous != i || i >= groupedRange.Count || groupedRange.Key(i) != (int)ring.team)
                {
                    membershipChanged = true;
                    continue;
                }
                if (Mathf.Abs(ring.curR - groupedRange.R(i)) > 0.01f) radiusChanged = true;
                float dx = ring.center.x - groupedRange.X(i), dz = ring.center.z - groupedRange.Z(i);
                if (dx * dx + dz * dz > UnionMoveSquared) moved = true;
            }
            if (count != groupedRange.Count) membershipChanged = true;
            float now = Time.unscaledTime;
            if (!membershipChanged && !radiusChanged && !(moved && (count < 64 || now < unionSolvedAt || now - unionSolvedAt >= 0.1f)))
                return;

            groupedRange.Begin(count);
            foreach (var ring in rings)
            {
                int i = ring.unionIndex;
                if (i < 0) continue;
                groupedRange.Set(i, ring.center.x, ring.center.z, ring.curR, (int)ring.team);
            }
            groupedRange.Solve();
            unionSolvedAt = now;
        }
    }
}
