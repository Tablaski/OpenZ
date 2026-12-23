using System.Collections.Generic;
using OpenZ.Sim;
using UnityEngine;

namespace OpenZ
{
    // Bridge between persistent scenery and the hover grid. No physics queries,
    // rendering flags, terrain stamps or team-specific obstacles.
    public partial class ZGame
    {
        readonly Dictionary<DetailProp,int> hoverDetails = new Dictionary<DetailProp,int>();
        readonly List<(Vector3 disc, int handle)> hoverFixtures = new List<(Vector3,int)>();
        bool hoverSet;

        void Start()
        {
            if (World == null) return;
            StartDustHazard();
            hoverSet = true;
            foreach (var prop in DetailProp.All) ObserveHoverProp(prop);
            // Include lamps and the solid bases already registered for separation.
            SyncHoverFixtures();
            World.Path.FlushHoverFeet();
        }

        internal void ObserveHoverProp(DetailProp p)
        {
            if (!hoverSet || !p || p.Broken || p.gameObject.scene != gameObject.scene || hoverDetails.ContainsKey(p)) return;
            switch (p.kind)
            {
                case "palm": case "cactus": case "windmill": case "sign":
                case "traffic_light": case "roadworks_signal": case "bus_stop":
                case "hydrant": case "neon": break;
                // Low stones, reeds and brush pass under the skirt. The pole of
                // an overhead banner is already in the fixtures, not its fabric.
                default: return;
            }
            // Tree entries in the sim are registered with their measured feet.
            // DetailPropHub does not bind SimId until its first Update.
            if ((p.kind == "palm" || p.kind == "cactus") && World.DetailPropUid.ContainsValue(p.name)) return;
            Vector3 scale = p.transform.lossyScale;
            float radius = Mathf.Max(.12f, p.hitRadius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z)));
            Vector3 point = p.transform.position;
            int id = World.Path.AddHoverFoot(8 * point.x, -8 * point.z, 8 * radius);
            if (id == 0) return;
            hoverDetails.Add(p, id);
            p.BrokenBy += ReleaseHoverProp;
        }

        internal void ReleaseHoverProp(DetailProp p, Vector3 from)
        {
            if (!hoverDetails.TryGetValue(p, out int id)) return;
            p.BrokenBy -= ReleaseHoverProp;
            hoverDetails.Remove(p);
            World.Path.RemoveHoverFoot(id);
        }

        long hoverFixtureRevision = -1;
        void SyncHoverFixtures()
        {
            var discs = UnitView.Obstacles;
            if (hoverFixtureRevision == discs.Revision) return;
            for (int i = hoverFixtures.Count - 1; i >= discs.Count; --i)
            {
                World.Path.RemoveHoverFoot(hoverFixtures[i].handle);
                hoverFixtures.RemoveAt(i);
            }
            for (int i = 0; i < discs.Count; ++i)
            {
                Vector3 v = discs[i]; // world X, world Z, radius in metres
                if (i == hoverFixtures.Count) hoverFixtures.Add(default);
                else if (hoverFixtures[i].disc == v) continue;
                else World.Path.RemoveHoverFoot(hoverFixtures[i].handle);
                int id = v.z <= 0 ? 0 : World.Path.AddHoverFoot(8 * v.x, -8 * v.y, 8 * v.z);
                hoverFixtures[i] = (v, id);
            }
            hoverFixtureRevision = discs.Revision;
        }
    }

    public partial class UnitView
    {
        // Separation is applied after simulation. Sweep it in at most quarter-metre
        // increments so a craft in traffic cannot be drawn through a narrow trunk.
        void LimitHoverOffset(Vector3 origin)
        {
            float d = sepOffset.magnitude;
            if (d < .001f) return;
            var pf = game.World.Path;
            int w = Obj.WidthPix, h = Obj.HeightPix;
            int n = Mathf.CeilToInt(d * 4f);
            var step = sepOffset / n;
            var previous = ZGame.WorldToPx(origin);
            for (int i = 1; i <= n; ++i)
            {
                var next = ZGame.WorldToPx(origin + i * step);
                if (pf.HoverEntersFoot(previous.x-w/2,previous.y-h/2,next.x-w/2,next.y-h/2,w,h,out _,out _))
                {
                    sepOffset = (i - 1) * step;
                    break;
                }
                previous = next;
            }
        }
    }
}
