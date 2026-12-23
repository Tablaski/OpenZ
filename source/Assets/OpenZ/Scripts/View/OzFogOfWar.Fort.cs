using System.Collections.Generic;
using OpenZ.Sim;
using UnityEngine;

namespace OpenZ
{
    public sealed partial class OzFogOfWar
    {
        // A Mayhem assault opens a local view of the defenders. Match the regular
        // explored and live sight layers, including the minimap and unit visibility.
        // None of this participates in movement, targeting or CPU knowledge.
        sealed class FortApproach
        {
            const int Reach = 10 * ZConst.TILE;
            const float Travel = 1.65f, Hold = 2.6f;
            readonly ZObject fort;
            readonly float outer;
            int edgeX, edgeY, x, y;
            float radius, elapsed, linger;
            bool inReach;

            public FortApproach(ZObject fort)
            {
                this.fort = fort;
                float w = fort.WidthPix * .5f, h = fort.HeightPix * .5f;
                outer = Mathf.Sqrt(w*w + h*h) + 7 * ZConst.TILE;
            }

            public void BeginRound() { inReach = false; }

            public void Approach(ZObject o)
            {
                if (inReach) return;
                int u = Mathf.Clamp(o.CenterX, fort.LocX, fort.LocX + fort.WidthPix);
                int v = Mathf.Clamp(o.CenterY, fort.LocY, fort.LocY + fort.HeightPix);
                int dx = o.CenterX-u, dy = o.CenterY-v;
                if (dx*dx + dy*dy > Reach*Reach) return;
                inReach = true;
                if (elapsed > 0) return;
                // Grow from a point the arriving unit can already see. The center
                // moves more slowly than the radius so the opening stays connected.
                edgeX = u;
                edgeY = v;
            }

            public void Advance(Team human, float dt, OzFowMask map)
            {
                if (fort.Destroyed || fort.KillAt >= 0 || fort.Owner == human || fort.Owner == Team.Neutral)
                {
                    radius = elapsed = linger = 0;
                    return;
                }
                if (inReach) linger = Hold;
                else linger = Mathf.Max(0, linger-dt);
                if (linger <= 0)
                {
                    elapsed = radius = 0;
                    return;
                }
                if (elapsed >= Travel) return;
                elapsed = Mathf.Min(Travel, elapsed+dt);
                float t = Mathf.SmoothStep(0,1,elapsed/Travel);
                x = Mathf.RoundToInt(Mathf.Lerp(edgeX,fort.CenterX,t));
                y = Mathf.RoundToInt(Mathf.Lerp(edgeY,fort.CenterY,t));
                radius = outer*t;
                if (radius >= OzFowMask.CellPx) map.StampFractional(x,y,radius);
            }

            public void LiveSight(OzFowSeen sight)
            {
                // Fractional stamp avoids building a kernel cache for every radius.
                if (radius >= OzFowMask.CellPx) sight.Stamp(x,y,radius);
            }
        }

        List<FortApproach> approaches;

        void BeginApproaches()
        {
            approaches = null;
            if (!game.IsMayhem) return;
            foreach (var o in W.Objects)
            {
                if (o == null || !o.IsFort || o.Owner == Team.Neutral || o.Owner == player || o.Destroyed) continue;
                if (approaches == null) approaches = new List<FortApproach>(1);
                approaches.Add(new FortApproach(o));
            }
        }

        void ObserveApproach(ZObject o)
        {
            if (approaches == null || !(o.IsRobot ||
                (o.Kind == ZKind.Vehicle && o.Drivers.Count > 0 && o.Drivers[0] > 0))) return;
            foreach (var a in approaches) a.Approach(o);
        }

        void StepApproaches()
        {
            if (approaches == null) return;
            if (!game.IsMayhem) { approaches = null; return; }
            float dt = FowDt;
            foreach (var a in approaches) a.Advance(player,dt,mask);
        }

        void FinishSightRound()
        {
            if (approaches != null)
                foreach (var a in approaches) a.LiveSight(seen);
            seen.End();
            losCursor = 0;
        }
    }
}
