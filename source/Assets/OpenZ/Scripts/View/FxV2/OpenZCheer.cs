using System.Collections;
using UnityEngine;

namespace OpenZ
{
    /// <summary>
    /// The original takeoff, jump, landing and raised rifle salute.
    /// Use a single smaller hop on a flag. Victory gets the full routine
    /// and ignores stale movement and attack orders after game over.
    /// </summary>
    [DefaultExecutionOrder(200)]
    public sealed class OpenZCheer : MonoBehaviour
    {
        public static float HopHeightMin = 0.9f, HopHeightMax = 1.4f, HopTime = 0.62f, SaluteShotsMin = 3, SaluteShotsMax = 5;

        UnitView view;
        Animator anim;
        bool running, capture, saluteQueued, saluting;
        int seed;
        int pendingSalute;
        FxWeapon pendingWeapon;
        string now;
        float delay;

        public void Begin(UnitView v, bool fireIntoSky, int id, bool flag=false)
        {
            if (running && (!capture || flag)) return;
            StopPose();
            view=v; seed=id; capture=flag;
            if (!Valid) return;
            anim=GetComponentInChildren<Animator>();
            delay=flag?.048f+.133f*R(1):.16f+.33f*R(1);
            RobotGestures.Begin(view,RobotGestures.CelebrationOf(view.Obj.Type),delay,!flag);
            enabled=running=true;
            saluteQueued=fireIntoSky;
            StartCoroutine(Run());
        }

        bool Valid => view && view.isActiveAndEnabled && view.Obj!=null && !view.Dying &&
            !view.Obj.Destroyed && view.Obj.KillAt<0 && !OpenZEnding.Holds(view.Obj.Id) &&
            (!capture || (!view.Obj.Stunned && !view.ReactingAny && (view.Obj.AttackObject==null || view.Obj.AttackObject.Destroyed)));

        public bool HandUp()
        {
            if(capture || running || !Valid || !anim || !anim.isHuman)return false;
            float offset=.16f*R(61);
            if(!RobotGestures.Begin(view,RobotGestures.Kind.ArmUp,offset,true,true))return false;
            enabled=running=true;
            StartCoroutine(FinalHop(offset));
            return true;
        }

        IEnumerator FinalHop(float offset)
        {
            if(offset>0f)yield return new WaitForSeconds(offset);
            if (!Valid) {Finish();yield break;}
            view.BeginCheerPose();
            Play("jump_takeoff",.062f);
            float h=Mathf.Lerp(1.05f,1.34f,R(64)),dur=Mathf.Lerp(.57f,.69f,R(65));
            float angle=Mathf.Lerp(-24f,24f,R(63));
            for(float q=0;q<dur && Valid;q+=Time.deltaTime)
            {
                float u=q/dur;
                view.ozCheerHeight=4*h*u*(1-u);
                view.ozCheerTurn=angle*Mathf.Sin(u*Mathf.PI);
                if(u>.79f)Play("landing",.072f);
                else if(u>.17f)Play("jump_air",.064f);
                yield return null;
            }
            if(Valid)
            {
                view.ozCheerHeight=view.ozCheerTurn=0;
                Play("idle",.13f);
                yield return new WaitForSeconds(.53f);
                if(saluteQueued && Valid){saluting=true;yield return Salute(view.Obj.Type);}
            }
            Finish();
        }

        public bool FireSalute()
        {
            if (capture || !Valid || saluteQueued || saluting) return false;
            var t=view.Obj.Type;
            if (t!="grunt" && t!="psycho" && t!="sniper") return false;
            if (running) saluteQueued=true;
            else { enabled=running=saluting=true; StartCoroutine(LastSalute(t)); }
            return true;
        }

        IEnumerator LastSalute(string t)
        {
            view.BeginCheerPose();
            yield return Salute(t);
            Finish();
        }

        float R(int k) { float x = Mathf.Sin((seed + 1) * 12.9898f + k * 78.233f) * 43758.5453f; return x - Mathf.Floor(x); }

        IEnumerator Run()
        {
            yield return new WaitForSeconds(delay);
            if (!Valid) { Finish(); yield break; }
            view.BeginCheerPose();
            int hops=capture?1:2+(int)(R(2)*2.99f);
            int twirlHop=capture?-1:1+(int)(R(3)*(hops-1));
            for (int i = 0; i < hops && Valid; i++)
            {
                float h = Mathf.Lerp(HopHeightMin, HopHeightMax, R(10 + i)), dur = HopTime * (0.9f + 0.2f * R(20 + i));
                if(capture) { h*=.68f; dur*=.91f; }
                Play("jump_takeoff", 0.06f);
                float t = 0f;
                while (t < dur && Valid)
                {
                    t += Time.deltaTime; float k = Mathf.Clamp01(t / dur);
                    view.ozCheerHeight = 4f * h * k * (1f - k);
                    view.ozCheerTurn = i == twirlHop ? (R(60)<.5f?-34f:34f)*Mathf.Sin(Mathf.PI*k) : 0f;
                    if (k > 0.18f && k < 0.8f) Play("jump_air", 0.08f);
                    else if (k >= 0.8f) Play("landing", 0.06f);
                    yield return null;
                }
                if(!Valid) break;
                view.ozCheerHeight=view.ozCheerTurn=0f;
                if(capture) break;
                Play("idle", 0.15f);
                yield return new WaitForSeconds(0.12f+0.2f*R(30+i));
            }
            if (saluteQueued && Valid)
            {
                saluting=true;
                yield return Salute(view.Obj.Type);
            }
            Finish();
        }

        IEnumerator Salute(string type)
        {
            Play("aim_up", 0.12f);
            yield return new WaitForSeconds(0.18f);
            int shots = Mathf.RoundToInt(Mathf.Lerp(SaluteShotsMin, SaluteShotsMax, R(40)));
            var w = type == "psycho" ? FxWeapon.MachineGun : type == "sniper" ? FxWeapon.Sniper : FxWeapon.Rifle;
            for (int s = 0; s < shots && Valid; s++)
            {
                // Resolve the round after this frame's wrist and barrel solve.
                pendingSalute = s + 1;
                pendingWeapon = w;
                yield return new WaitForSeconds(w == FxWeapon.MachineGun ? 0.09f : 0.16f + 0.08f * R(70 + s));
            }
            yield return new WaitForSeconds(0.15f);
            Play("idle", 0.2f);
        }

        void Play(string clip, float fade)
        {
            if (!anim || !anim.isActiveAndEnabled || clip == now) return;
            string c = Resolve(clip);
            if (c != null) anim.CrossFadeInFixedTime(c, fade, 0);
            now = clip;
        }

        string Resolve(string want)
        {
            string[] chain;
            bool tough = view && view.Obj != null && view.Obj.Type == "tough";
            switch (want)
            {
                case "jump_takeoff": chain = new[] { "jump_takeoff", "jump_air" }; break;
                case "jump_air": chain = new[] { "jump_air", "jump_takeoff" }; break;
                case "landing": chain = new[] { "landing", tough ? "bazooka_idle" : "idle" }; break;
                case "aim_up": chain = new[] { "aim_up", "shooting" }; break;
                case "idle": chain = tough ? new[] { "bazooka_idle", "idle" } : new[] { "idle" }; break;
                default: chain = new[] { want }; break;
            }
            foreach (var c in chain)
                if (anim.HasState(0, Animator.StringToHash(c)) || anim.HasState(0, Animator.StringToHash("Base Layer." + c))) return c;
            return null;
        }

        public void StopPose()
        {
            if(!running)return;
            StopAllCoroutines();
            Finish();
        }

        void Finish()
        {
            if(view) view.EndCheerPose();
            now=null;
            pendingSalute=0;
            running=saluteQueued=saluting=false;
            enabled=false;
        }

        void LateUpdate()
        {
            if (!running) return;
            if (!Valid) { StopPose(); return; }
            if (pendingSalute == 0) return;
            int s = pendingSalute - 1;
            pendingSalute = 0;
            var w = pendingWeapon;
            var fx = OpenZFxPlayer.I;
            var from = view.WorldMuzzlePos();
            // The legacy model lacks the authored up-aim hold. Keep its old
            // skyward spray if no raised weapon is available on this frame.
            Vector3 dir = default;
            if (TryGetComponent<OzRobotHold98>(out var pose) && pose.LastWrittenFrame == Time.frameCount)
            {
                if (w == FxWeapon.MachineGun && TryGetComponent<OzPsychoGun>(out var rotary) && rotary.Active)
                {
                    dir = rotary.Axis;
                    rotary.Fire();
                }
                else if (TryGetComponent<RobotWeaponPose>(out var rifle) && rifle.Weapon)
                    dir = -rifle.Weapon.forward;
            }
            if (dir.y <= 0f)
                dir = (Vector3.up + new Vector3(R(50 + s) - 0.5f, 0f, R(60 + s) - 0.5f) * 0.35f).normalized;
            if (fx)
            {
                fx.Muzzle(from, dir, w);
                float speed = Mathf.Max(OpenZFxCatalog.TracerMinSpeed, 90f), dist = 30f, life = dist / speed;
                fx.EmitChannel("leg_tracer", from + dir * 0.4f, dir * speed, life, OpenZFxCatalog.TracerWidth, OpenZFxCatalog.TracerColor, OpenZFxCatalog.TracerAlpha);
                fx.EmitChannel("leg_tracer_sleeve", from + dir * 0.4f, dir * speed, life, OpenZFxCatalog.TracerSleeveWidth, OpenZFxCatalog.TracerSleeveColor, OpenZFxCatalog.TracerSleeveAlpha);
            }
            CombatAudio.I?.Play("rifle", from, 0.32f, 0.05f, seed, LegacyMatch.BankRifleSingle);
        }
        void OnDisable() { StopPose(); }
    }
}
