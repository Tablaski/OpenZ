using UnityEngine;

namespace OpenZ
{
    /// <summary>
    /// deaths_mech_v1 (DV17): the flipped light-vehicle wreck's ground contacts. The first real hit is the heavy crash (shooter-project tank
    /// impact + metal land, sparks, a dust cloud, a scorch where it lands, a small camera kick; dust and kick only when on screen),
    /// later bounces clank lighter (dst_debris_metal, at most 4, 0.3 s apart). The body freezes (kinematic, collider off) once it
    /// sleeps or after 6 s, so the burning wreck stays put until UnitView pops it away.
    /// 1.3 item 9: at that freeze a hull that came to rest in the ground (pushed into it by the landing, or through a thin ground
    /// collider) is lifted to lie on it first (WreckGroundRest: its hull box's lowest corner on the ground under it); nothing else changes.
    /// </summary>
    public class WreckContact : MonoBehaviour
    {
        int id, contacts; bool heavy, crashed, frozen; float age, last = -10f; Rigidbody rb;

        float liftLeft, fallSpeed;
        UnitView landing;

        public void Init(int objId, bool heavyCrash) { id = objId; heavy = heavyCrash; rb = GetComponent<Rigidbody>(); }

        void Update()
        {
            age += Time.deltaTime;
            if (liftLeft > 0f)
            {
                if (!landing || !landing.RamRestWreck) { liftLeft = 0f; return; }
                float dy = Mathf.Min(liftLeft, 2.4f * Time.deltaTime);
                transform.position += Vector3.up * dy;
                liftLeft -= dy;
                if (liftLeft <= 0f) OzWreckGround.FlipFrozen(this, fallSpeed);
                return;
            }
            if (!frozen && rb && age > 0.5f && (rb.IsSleeping() || age > 6f))
            {
                frozen = true;
                var hull = transform.Find("OZ_WreckHull");
                bool moving = !rb.isKinematic; float ozFall = moving ? Mathf.Max(0f, -rb.linearVelocity.y) : 0f;   /* 1.5 kit wreck_rest_ground_r6: the speed it falls at */                                                                                                                 // not already held (fading)
                // Changing an interpolated body to kinematic can expose the next physics
                // pose for one frame. Hand off the pose the player actually saw.
                bool hover = moving && TryGetComponent(out landing) && landing.Obj != null && landing.Obj.IsHovercraft;
                Vector3 p = transform.position;
                Quaternion q = transform.rotation;
                rb.isKinematic = true;
                rb.interpolation = RigidbodyInterpolation.None;
                var box = hull ? hull.GetComponent<BoxCollider>() : null;
                if (hover)
                {
                    rb.position = p; rb.rotation = q;
                    transform.SetPositionAndRotation(p, q);
                    liftLeft = WreckGroundRest.LiftDistance(transform, box);
                    fallSpeed = ozFall;
                }
                else if (moving) WreckGroundRest.Lift(transform, box);
                if (hull) { var c = hull.GetComponent<Collider>(); if (c) c.enabled = false; }
                if (moving && liftLeft <= 0f) OzWreckGround.FlipFrozen(this, ozFall);
            }
        }

        void OnCollisionEnter(Collision c)
        {
            if (frozen || age < 0.15f) return;
            float sp = c.relativeVelocity.magnitude;
            var at = c.contactCount > 0 ? c.GetContact(0).point : transform.position;
            if (OzWaterLanding.UnderSurface(at)) return;                                               // b27: the flipped wreck touched the bed under a drawn water surface: no crash, sparks, scorch or shake there (its plunge is made at the surface)
            if (!crashed && sp > 2.5f)
            {
                crashed = true; last = age;
                var au = CombatAudio.I;
                if (au)
                {
                    au.PlayPitched("wreck_crash", at, heavy ? 1f : 0.8f, 0f, id, Random.Range(0.85f, 1f), LegacyMatch.BankTankImpact);
                    au.Play("turret", at, 0.8f, 0, id, OzSoundV3.BankMetalHeavy);   // sound_v3
                }
                OpenZHitSparks.Burst(at + Vector3.up * 0.2f, Vector3.down, FxWeapon.MachineGun, FxSurface.Metal, 1.5f, false);
                ScorchDecals.Add(new Vector3(at.x, at.y, at.z), 1.6f, ScorchKind.Wreck);
                if (WreckFx.OnScreen(at))
                {
                    var fxp = OpenZFxPlayer.I;
                    if (fxp && fxp.isActiveAndEnabled) { fxp.Dust(at, 1.6f); fxp.DemolitionDust(at, 2.6f, 2.6f, 0.5f); }
                    else FxManager.I?.Dust(at, 1.3f);
                    var rc = FindFirstObjectByType<RtsCamera>(); if (rc) rc.Shake(0.3f, at, "wreck_slam");   // task_camera_shake_check: OzShakeGate
                }
                return;
            }
            if (contacts >= 4 || age - last < 0.3f || sp < 1.6f) return;
            contacts++; last = age;
            AudioDirector.Fire("dst_debris_metal", at, id, Mathf.Clamp01(0.4f + sp * 0.06f));
        }
    }
}
