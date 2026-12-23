// OpenZ (GPL-3.0) - 1.6, kit fx16_gun_head_solid (tracker N93): the landed gun head's settle and its watch; UnitView's hooks for the throw
// and the landing. View only.
using OpenZ.Sim;
using UnityEngine;

namespace OpenZ
{
    /// <summary>
    /// On a gun head this kit laid down (OzGunHeadSolid): the settle after the landing frame (a short bounce of up to
    /// <see cref="OzGunHeadSolid.BounceMax"/> and a damped rock over its contact edge of up to <see cref="OzGunHeadSolid.RockDegMax"/>, its
    /// lowest point never under its sink, <see cref="OzGunHeadSolid.SettleSeconds"/>), then exactly the planned pose and the log line; then
    /// every 0.3 s a look at what it lies on: level 10 ice that broke under it hands it to the water rule (splash, the game's ripple); ground
    /// that dropped (a crater, a bridge deck gone) lets it fall at 1 g onto it in the same pose. Idle once its wreck starts to sink (the sink
    /// moves it) or another rule (water, lava) holds it. It waits while the game is paused.
    /// </summary>
    public sealed class OzGunHeadRest : MonoBehaviour
    {
        internal OzGunHeadSolid.RestPlan plan; internal UnitView owner; internal ZObject unit;
        Vector3 rockAxis; float t, rockDeg, bounceH, vy, nextLook; bool done, idle, falling;

        internal void Begin(Vector3 velocity)
        {
            var h = new Vector3(velocity.x, 0f, velocity.z);
            rockAxis = h.sqrMagnitude > 0.01f ? Vector3.Cross(Vector3.up, h.normalized) : Vector3.right;
            rockDeg = OzGunHeadSolid.Settle ? Mathf.Clamp(1.2f * h.magnitude, 2.5f, OzGunHeadSolid.RockDegMax) : 0f;
            bounceH = OzGunHeadSolid.Settle ? Mathf.Clamp(0.006f * Mathf.Abs(Mathf.Min(0f, velocity.y)), 0.015f, OzGunHeadSolid.BounceMax) : 0f;
            t = 0f; done = !OzGunHeadSolid.Settle;
            transform.SetPositionAndRotation(plan.at, plan.rot);
            if (done) Final();
        }

        void Update()
        {
            if (idle || plan == null) return;
            var g = ZGame.I; float dt = g && g.paused ? 0f : Time.deltaTime;
            if (dt <= 0f) return;
            if (OzWaterLanding.Watched(transform) || OzLavaMelt.Busy(transform) || (owner && owner.HeadSinking)) { idle = true; return; }   // another rule, or its wreck's sink, moves it now
            if (!done)
            {
                t += dt;
                if (t >= OzGunHeadSolid.SettleSeconds) { Final(); return; }
                float rock = rockDeg * Mathf.Exp(-t / 0.09f) * Mathf.Sin(2f * Mathf.PI * t / 0.2f);
                var rot = Quaternion.AngleAxis(rock, rockAxis) * plan.rot;
                float u = t / 0.14f, bounce = u < 1f ? bounceH * 4f * u * (1f - u) : 0f;
                float y = OzGunHeadSolid.Fit(plan.pts, plan.at, rot) - plan.press - plan.dig;   /* 1.6 kit fx16_gun_head_solid_fix5 (N93 round 6) */   /* 1.6 kit fx16_gun_head_solid_fix4 (N93 round 5) */                                             // its lowest point at its sink under every turn of the rock
                transform.SetPositionAndRotation(new Vector3(plan.at.x, y + bounce, plan.at.z), rot);
                return;
            }
            if (!OzGunHeadSolid.Watch) return;
            if (falling)
            {
                vy += 9.81f * dt; float gap = Gap();
                float step = Mathf.Min(Mathf.Max(0f, gap), vy * dt);
                transform.position += Vector3.down * step;
                if (step >= gap - 1e-3f) { falling = false; vy = 0f; }
                return;
            }
            if (Time.time < nextLook) return;
            nextLook = Time.time + 0.3f;
            if (plan.ice && !OzGunHeadSolid.IceHolds(transform.position))
            {   // level 10: the ice broke under it
                plan.ice = false;
                if (OzWaterLanding.Enter(transform, "turret", Vector3.down * 2f, false, true)) { OzGunHeadSolid.ToWater++; idle = true; return; }
            }
            float gp = Gap();
            if (gp > 0.03f) { falling = true; vy = 0f; OzGunHeadSolid.Falls++; }
        }

        /// <summary>How far its deepest point is over its sink in the ground (m; + = over).</summary>
        float Gap() => transform.position.y - (OzGunHeadSolid.Fit(plan.pts, new Vector3(transform.position.x, 0f, transform.position.z), transform.rotation) - plan.press - plan.dig);   /* 1.6 kit fx16_gun_head_solid_fix5 (N93 round 6) */   // 1.6 kit fx16_gun_head_solid_fix4 (N93 round 5)

        void Final()
        {
            done = true;
            transform.SetPositionAndRotation(plan.at, plan.rot);
            OzGunHeadSolid.Report(transform, plan, unit, OzGunHeadSolid.Settle ? OzGunHeadSolid.SettleSeconds : 0f);
            nextLook = Time.time + 0.3f;
        }
    }

    public partial class UnitView
    {
        OzGunHeadSolid.RestPlan headPlan;

        /// <summary>OzGunHeadRest: this view's wreck has begun to sink (its landed head goes down with it) or is gone.</summary>
        internal bool HeadSinking => tossFadeOn || fading || death == Death.Gone;

        /// <summary>TossAimRest, first: a gun head of OzGunHeadSolid.Types: its meshes made solid, then (on ground or level 10 ice that holds) the
        /// pose it lies in from its own shape, the arc's end there. False = the old aim runs (open water, not planned, switched off).</summary>
        bool HeadAimRest()
        {
            headPlan = null; headWater = null;                                                                                // 1.6 kit fx16_gun_head_solid_fix1 (N93 round 2)
            if (!OzGunHeadSolid.Applies(Obj) || !tossed || !game) return false;
            OzGunHeadSolid.Swap(tossed);
            if (!OzGunHeadSolid.StablePose) return false;
            if (OzGunHeadSolid.TestTileX >= 0 && OzGunHeadSolid.TestTileY >= 0)
            {   // check aid: the landing tile (view only)
                var tt = ZGame.PxToWorld(OzGunHeadSolid.TestTileX * 16 + 8, OzGunHeadSolid.TestTileY * 16 + 8);
                tossTo = new Vector3(tt.x, OzGunHeadSolid.Ground(tt.x, tt.z) + 0.35f, tt.z);
                if (!OzGunHeadSolid.IceHolds(tossTo) && OzWaterLanding.OpenWaterAt(tossTo, out float wy)) tossTo.y = wy + 0.1f;
            }
            if (OzGunHeadSolid.WaterOn && OzGunHeadSolid.WaterAt(tossTo, out _, out _)) return HeadWaterAim();             // 1.6 kit fx16_gun_head_solid_fix1 (N93 round 2): open water: splash, sink, gone (View/OzGunHeadSolid.Water.cs)
            if (!OzGunHeadSolid.IceHolds(tossTo) && OzWaterLanding.OpenWaterAt(tossTo, out _)) return false;    // open water: the water rule as before
            var plan = OzGunHeadSolid.Plan(tossed, tossTo, Obj);
            if (plan == null) return false;
            float ground = OzGunHeadSolid.Ground(tossTo.x, tossTo.z);
            tossEaseRest = plan.rot; tossRestPicked = true;
            LastTossAimMove = tossAimMove = plan.at.y - (ground + 0.35f);                                         // TossDustAt: the dust where it was (ground + 0.35)
            tossTo = plan.at; TossAimed++;
            headPlan = plan;
            if (OzGunHeadSolid.WaterOn) HeadEdgeRule(plan);                                                                   // 1.6 kit fx16_gun_head_solid_fix1 (N93 round 2): its centre over open water at an edge: it tips in
            return true;
        }

        /// <summary>UpdateToss, the landing frame: a planned head lies down by its own rest (not the heavy landing's). False = not planned.</summary>
        bool HeadSolidLanding(Vector3 p)
        {
            if (HeadWaterLanding(p)) return true;                                                                              // 1.6 kit fx16_gun_head_solid_fix1 (N93 round 2)
            if (headPlan == null || !tossed || !OzGunHeadSolid.On) return false;
            float T = Mathf.Max(0.1f, tossDur);
            var vel = new Vector3((tossTo.x - tossFrom.x) / T, (tossTo.y - tossFrom.y - 4f * tossApex) / T, (tossTo.z - tossFrom.z) / T);
            var old = tossed.GetComponent<OzHeavyLanding>(); if (old) Destroy(old);
            var r = tossed.GetComponent<OzGunHeadRest>(); if (!r) r = tossed.gameObject.AddComponent<OzGunHeadRest>();
            r.plan = headPlan; r.owner = this; r.unit = Obj;
            r.Begin(vel);
            return true;
        }

        /// <summary>UpdateToss, the landing frame: true = a planned head on ground or ice (the clang and dust; the water rule is not asked).</summary>
        bool HeadSolidDry() => headPlan != null && OzGunHeadSolid.On;
    }
}
