// OpenZ (GPL-3.0). Visual support-hand contact on the revised Electrobot.
using UnityEngine;

namespace OpenZ
{
    public partial class WeaponHold
    {
        bool electroContact, electroTracked;
        int electroSample = -1;
        float contactBlend;
        Vector3 lastFacing, startFacing;

        internal void ElectroContact(bool active)
        {
            electroContact = active;
            electroSample = -1;
        }

        // Ease the change from idle to tracking across the same short blend
        // as the shoulders. No delayed targeting or changes to the simulation.
        Vector3 CarryFacing(Vector3 facing, bool tracked)
        {
            float dt = Time.deltaTime;
            if (electroSample != Time.frameCount-1 || dt > .12f)
                contactBlend = 1f;
            else if (tracked != electroTracked)
            {
                startFacing = lastFacing;
                contactBlend = 0f;
            }
            electroTracked = tracked;
            electroSample = Time.frameCount;
            contactBlend = Mathf.Min(1f, contactBlend + dt/.145f);
            lastFacing = contactBlend < 1f
                ? Vector3.Slerp(startFacing,facing,Mathf.SmoothStep(0f,1f,contactBlend))
                : facing;
            return lastFacing;
        }

        // Solving the elbow also rotates the off-centre palm marker. Keep
        // that solved palm orientation and correct its residual translation.
        // If a reach is at full extension, bring both wrists in together.
        void SeatElectroPalm()
        {
            if (!lGrip || leftHandFree > .001f || !rArm || !rFore || !rHandBone) return;
            Vector3 shift = foregrip.position - lGrip.position;
            if (shift.sqrMagnitude < .00000016f) return;
            var palm = lHand.rotation;
            Vector3 elbow = lFore.position;
            Vector3 target = lHand.position + shift;
            Vector3 reach = target - lArm.position;
            float limit = Vector3.Distance(lArm.position,lFore.position) +
                Vector3.Distance(lFore.position,lHand.position) - .002f;
            if (limit > 0f && reach.sqrMagnitude > limit*limit)
            {
                var right = rHandBone.rotation;
                var pose = weapon.rotation;
                var offset = Vector3.ClampMagnitude(reach,limit) - reach;
                TwoBone(rArm,rFore,rHandBone,rHandBone.position + offset,rFore.position);
                rHandBone.rotation = right;
                weapon.rotation = pose;
                weapon.position += rHand.position - grip.position;
                target = lHand.position + (foregrip.position - lGrip.position);
            }
            TwoBone(lArm,lFore,lHand,target,elbow);
            lHand.rotation = palm;
        }
    }
}
