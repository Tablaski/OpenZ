// OpenZ (GPL-3.0). Command-feed performances for the fallback Red reports.
// The dispatcher owns the voice clock. Apply the cast after Animator evaluation.
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace OpenZ
{
    public sealed partial class ZodStage
    {
        string winId;
        OzEndLine[] winLines;
        int winLine;
        float winTime, winJaw;
        OzPoseRig winBody;
        AudioSource oldWinVoice;
        float oldWinChew, oldWinBob, oldWinGain, oldWinSmile;
        bool oldWinFallback, oldWinGaze;
        Vector3 oldWinPos, oldWinScale;
        Quaternion oldWinRot;
        DepthOfFieldMode oldWinDof;
        float oldWinFocal, oldWinAperture, oldWinDistance;
        WinBoy savedA, savedB;
        bool winLights;

        sealed class WinBoy
        {
            readonly Boy boy;
            readonly Vector3 pos, scale, face, origin;
            readonly Quaternion rotation, start;
            readonly float speed;
            readonly bool left, right;
            public WinBoy(Boy b)
            {
                boy = b;
                pos = b.t.localPosition;
                scale = b.t.localScale;
                rotation = b.t.localRotation;
                face = b.face;
                origin = b.basePos;
                start = b.baseRot;
                speed = b.speed;
                left = b.can && b.can.gameObject.activeSelf;
                right = b.canR && b.canR.gameObject.activeSelf;
            }
            public void Restore()
            {
                var b = boy;
                if (b == null || !b.t) return;
                b.t.SetLocalPositionAndRotation(pos,rotation);
                b.t.localScale = scale;
                b.face = face; b.basePos = origin; b.baseRot = start;
                b.speed = speed;
                if (b.anim) b.anim.speed = speed;
                if (b.mouth) b.mouth.localRotation = b.mouthRest;
                Cans(b,left,right);
            }
        }

        internal bool BeginRedWin(string id, OzEndLine[] lines)
        {
            if (winId != null) EndRedWin();
            if (id != "C5" && id != "C8" && id != "RW1" && id != "RW2" && id != "RW3" && id != "RL4" && id != "RL5" && id != "RW4") return false;
            if (lines == null || lines.Length == 0 || !model || !anim || !rig || !FrontReady ||
                !alanB.anim || !bradB.anim || !alanB.head || !bradB.head || !alanB.mouth || !bradB.mouth) return false;
            foreach (var row in lines)
                if (row == null || row.end <= row.start) return false;
            ResetBoys();
            SetBed("idle", 0f);
            anim.Update(0f);
            var body = new OzPoseRig(model);
            if (!body.Ok || !body.Spine || !body.Spine2) return false;
            winBody = body;
            winId = id; winLines = lines;
            winLine = -1; winTime = -.4f; winJaw = 0f;
            savedA = new WinBoy(alanB); savedB = new WinBoy(bradB);
            oldWinPos = model.localPosition; oldWinRot = model.localRotation; oldWinScale = model.localScale;
            oldWinSmile = rig.drySmile; rig.drySmile = 0f;
            oldWinVoice = rig.voice; oldWinChew = rig.idleChew; oldWinBob = rig.headBob;
            oldWinGain = rig.jawGain; oldWinFallback = rig.liveFallback; oldWinGaze = GazeBoys;
            rig.voice = null; rig.liveFallback = false;
            rig.idleChew = 0f; rig.headBob = .67f; rig.jawGain = 1.48f;
            GazeBoys = false;
            if (dof != null)
            {
                oldWinFocal = dof.focalLength.value; oldWinAperture = dof.aperture.value;
                oldWinDistance = dof.focusDistance.value; oldWinDof = dof.mode.value;
                dof.mode.Override(DepthOfFieldMode.Bokeh);
                dof.focalLength.Override(58f); dof.aperture.Override(3.82f);
            }
            winLights = id == "RW1" || id == "RW2";
            if (winLights) LightOrders(city: false);
            bool ready = id=="C5" || id=="C8" ? VolcanicCockpit(id=="C8") : id == "RW4" ? BeginDeparture() : id == "RL5" ? BeginGate() : id == "RL4" ? BeginEscape() : id == "RW3" ? BeginDisco() :
                         id == "RW2" ? BeginToastWin() : BeginRewardWin();
            if (!ready) EndRedWin();
            return ready;
        }

        void WinCast(Vector3 zod, float zyaw, Vector3 alan, float ayaw, Vector3 brad, float byaw, bool cans = true)
        {
            model.SetLocalPositionAndRotation(zod,Quaternion.Euler(0,zyaw,0));
            void PlaceActor(Boy b, Vector3 p, float yaw, float s)
            {
                Place(b,p);
                b.face = Quaternion.Euler(0,yaw,0) * Vector3.forward;
                b.baseRot = Quaternion.LookRotation(-b.face,Vector3.up);
                b.t.localRotation = b.baseRot;
                b.t.localScale = Vector3.one*s;
                Cans(b,cans);
                PlayAt(b,cans ? "Drink" : b.idleState,.18f,0f);
            }
            PlaceActor(alanB,alan,ayaw,.834f);
            PlaceActor(bradB,brad,byaw,.717f);
        }

        internal void TickRedWin(float t, int line, float jaw)
        {
            if (winId == null) return;
            winTime = t; winLine = line; winJaw = Mathf.Clamp01(jaw);
        }

        void ActRedWin()
        {
            string role = winLine >= 0 && winLine < winLines.Length ? winLines[winLine].who : null;
            bool Is(string who) => string.Equals(role,who,System.StringComparison.OrdinalIgnoreCase);
            rig.extraMouth = Is("Zod") ? winJaw : 0f;
            AlanMouth01 = alanJaw = Is("Alan") || Is("Boys") ? winJaw : 0f;
            BradMouth01 = bradJaw = Is("Brad") || Is("Boys") ? winJaw : 0f;
            switch(winId)
            {
                case "C5": case "C8": RideCaldera(winTime); break;
                case "RW4": TickDeparture(winTime); break;
                case "RW1": TickRewardWin(winTime); break;
                case "RW2": TickToastWin(winTime); break;
                case "RW3": TickDisco(winTime,winLine,winJaw); break;
                case "RL5": TickGate(winTime,winLine,winJaw); break;
                case "RL4": TickEscape(winTime,winLine,winJaw); break;
            }
            if (alanB.mouth) alanB.mouth.localRotation = alanB.mouthRest * Quaternion.Euler(AlanMouth01 * alanJawDeg * alanB.jawSign,0,0);
            if (bradB.mouth) bradB.mouth.localRotation = bradB.mouthRest * Quaternion.Euler(BradMouth01 * bradJawDeg * bradB.jawSign,0,0);
        }

        internal void EndRedWin()
        {
            if (winId == null) return;
            switch (winId)
            {
                case "C5": case "C8": EndVolcanicCabin(); break;
                case "RW4": EndDeparture(); break;
                case "RW1": EndRewardWin(); break;
                case "RW2": EndToastWin(); break;
                case "RW3": EndDisco(); break;
                case "RL5": EndGate(); break;
                case "RL4": EndEscape(); break;
            }
            if (winLights)
            {
                RestoreOrderLights();
                winLights = false;
            }
            winBody?.ResetToRest(); winBody = null;
            winId = null; winLines = null;
            if (model) { model.SetLocalPositionAndRotation(oldWinPos,oldWinRot); model.localScale = oldWinScale; }
            GazeBoys = oldWinGaze;
            if (rig)
            {
                rig.gazeYaw = rig.gazePitch = rig.extraMouth = 0f;
                rig.drySmile = oldWinSmile;
                rig.voice = oldWinVoice; rig.idleChew = oldWinChew;
                rig.jawGain = oldWinGain; rig.headBob = oldWinBob; rig.liveFallback = oldWinFallback;
            }
            oldWinVoice = null;
            ResetBoys();
            savedA?.Restore(); savedB?.Restore(); savedA = savedB = null;
            AlanMouth01 = alanJaw = BradMouth01 = bradJaw = 0f;
            if (dof != null)
            {
                dof.mode.Override(oldWinDof); dof.focusDistance.Override(oldWinDistance);
                dof.focalLength.Override(oldWinFocal); dof.aperture.Override(oldWinAperture);
            }
        }
    }
}
