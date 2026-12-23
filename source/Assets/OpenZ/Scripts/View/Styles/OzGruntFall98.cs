using System;
using System.Collections.Generic;
using UnityEngine;
using Q = UnityEngine.Quaternion;

namespace OpenZ
{
    // Additive art clearance for the revised Grunt's lower face in the original
    // death_back and death_side clips. All placements, root turns and surface alignment stay live.
    [DisallowMultipleComponent, DefaultExecutionOrder(84)]
    internal sealed class OzGruntFall98 : MonoBehaviour
    {
        static readonly int Back = Animator.StringToHash("death_back");
        static readonly int Side = Animator.StringToHash("death_side");
        static readonly int Driver = Animator.StringToHash("seated_driver");
        static readonly int Gunner = Animator.StringToHash("seated_gunner");
        Animator anim;
        UnitView view;
        Transform neck, head;
        Q nativeNeck, nativeHead, lastNeck, lastHead;
        bool written, movedNeck;
        List<AnimatorClipInfo> blend;

        internal static void Attach(GameObject robot, string type)
        {
            if (!robot) return;
            var c = robot.GetComponent<OzGruntFall98>();
            if (c) c.enabled = false;
            if (!string.Equals(type, "grunt", StringComparison.OrdinalIgnoreCase)) return;
            var view = robot.GetComponent<UnitView>();
            if (view && view.Obj != null && view.Obj.IsHero) return;
            var animator = robot.GetComponentInChildren<Animator>(true);
            if (!animator || !animator.avatar || !animator.avatar.isHuman) return;
            foreach (var renderer in animator.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (renderer.name != "BS01_Body") continue;
                foreach (var joint in renderer.bones)
                {
                    if (!joint || joint.name != "mixamorigHead" ||
                        !joint.parent || joint.parent.name != "mixamorigNeck") continue;
                    if (!c) c = robot.AddComponent<OzGruntFall98>();
                    c.anim = animator;
                    c.view = view;
                    c.head = joint;
                    c.neck = joint.parent;
                    c.enabled = true;
                    return;
                }
            }
        }
        internal static void Detach(GameObject robot)
        {
            if (robot && robot.TryGetComponent<OzGruntFall98>(out var c)) c.enabled = false;
        }

        static bool Ours(Q a, Q b)
        {
            float s = Q.Dot(a,b) < 0f ? -1f : 1f;
            return Mathf.Abs(a.x-s*b.x) + Mathf.Abs(a.y-s*b.y) +
                   Mathf.Abs(a.z-s*b.z) + Mathf.Abs(a.w-s*b.w) < .00001f;
        }
        void Restore()
        {
            if (!written) return;
            written = false;
            if (movedNeck && neck && Ours(neck.localRotation,lastNeck)) neck.localRotation = nativeNeck;
            if (head && Ours(head.localRotation,lastHead)) head.localRotation = nativeHead;
        }
        void OnDisable() => Restore();

        // The real state weight covers interruption and zero-speed scrubbing.
        // Query clip weights only inside a transition involving the fall.
        float Weight(bool next)
        {
            if (blend == null) blend = new List<AnimatorClipInfo>(2);
            blend.Clear();
            if (next) anim.GetNextAnimatorClipInfo(0, blend);
            else anim.GetCurrentAnimatorClipInfo(0, blend);
            float weight = 0f;
            for (int i = 0; i < blend.Count; ++i) weight += blend[i].weight;
            return Mathf.Clamp01(weight);
        }
        static bool Seated(int state) => state == Driver || state == Gunner;
        static bool Fall(int state) => state == Back || state == Side;
        void LateUpdate()
        {
            if (!anim || !anim.isActiveAndEnabled || !anim.isInitialized || anim.layerCount == 0 || !neck || !head)
            {
                // A ragdoll may now own this skeleton. Never write into it.
                written = false;
                return;
            }
            // An Animator can deliberately hold a frame without rewriting the
            // hierarchy. Recover our previous two outputs only if still present.
            Restore();
            if ((view && view.Obj != null && view.Obj.IsHero) || OzFarUnits.UnseenBodyOf(view)) return;
            var a = anim.GetCurrentAnimatorStateInfo(0);
            bool changing = anim.IsInTransition(0);
            var b = changing ? anim.GetNextAnimatorStateInfo(0) : default;
            if (Seated(a.shortNameHash) || Seated(b.shortNameHash)) return;
            bool from = Fall(a.shortNameHash);
            bool into = changing && Fall(b.shortNameHash);
            if (!from && !into) return;
            float w0 = from ? (changing ? Weight(false) : 1f) : 0f;
            float w1 = into ? Weight(true) : 0f;
            float sum = w0 + w1;
            if (sum < .0001f) return;
            Sample(from ? a : b, out var n, out var h);
            if (from && into)
            {
                Sample(b, out var n2, out var h2);
                n = Q.Slerp(n,n2,w1/sum);
                h = Q.Slerp(h,h2,w1/sum);
            }
            if (sum < 1f)
            {
                n = Q.Slerp(Q.identity,n,sum);
                h = Q.Slerp(Q.identity,h,sum);
            }
            movedNeck = (a.shortNameHash == Back && w0 > 0f) || (b.shortNameHash == Back && w1 > 0f);
            if (!movedNeck && Ours(h, Q.identity)) return;
            nativeNeck = neck.localRotation;
            nativeHead = head.localRotation;
            lastNeck = (nativeNeck * n).normalized;
            lastHead = (nativeHead * h).normalized;
            if (movedNeck) neck.localRotation = lastNeck;
            head.localRotation = lastHead;
            written = true;
        }

        static void Sample(AnimatorStateInfo state, out Q n, out Q h)
        {
            float phase = state.normalizedTime;
            if (state.shortNameHash == Side)
            {
                // Side keys 4 to 16 only. The neighboring keys are identity.
                n = Q.identity;
                float f = Mathf.Clamp01(phase)*55f - 3f;
                if (f <= 0f || f >= SideHead.Length-1) { h = Q.identity; return; }
                int j = (int)f;
                h = Q.Lerp(SideHead[j],SideHead[j+1],f-j);
                return;
            }
            int end = Pairs.Length / 2 - 1;
            float frame = Mathf.Clamp01(phase) * end;
            int k = Mathf.Min((int)frame, end - 1);
            float t = frame - k;
            n = Q.Lerp(Pairs[2*k],   Pairs[2*k+2], t);
            h = Q.Lerp(Pairs[2*k+1], Pairs[2*k+3], t);
        }
        // Unity local postmultipliers, neck then head, sampled at the 51 original
        // animation keys. The first and last are intentionally different.
        static readonly Q[] Pairs = {
            new Q(-0.09690866f,-0.00733088f,-0.04480521f,0.99425721f), new Q(-0.08760859f,-0.00063202f,0.00079674f,0.99615449f),
            new Q(-0.08928731f,-0.00659732f,-0.04148416f,0.99511975f), new Q(-0.08077404f,-0.00062169f,0.00036978f,0.99673218f),
            new Q(-0.06769854f,-0.00383894f,-0.03175402f,0.99719298f), new Q(-0.06127691f,0.00012241f,-0.00057005f,0.99812061f),
            new Q(-0.03566022f,0.00050273f,-0.01701865f,0.99921894f), new Q(-0.03209067f,0.00232604f,-0.00320712f,0.99947709f),
            new Q(-0.01157880f,0.00079054f,-0.00540279f,0.99991804f), new Q(-0.01024360f,0.00123009f,-0.00180687f,0.99994516f),
            new Q(-0.00215970f,0.00017372f,-0.00097545f,0.99999720f), new Q(-0.00190456f,0.00021976f,-0.00032236f,0.99999809f),
            new Q(-0.00043867f,0.00003875f,-0.00020015f,0.99999988f), new Q(-0.00038674f,0.00004122f,-0.00007332f,0.99999994f),
            new Q(-0.00219323f,0.00017905f,-0.00103064f,0.99999708f), new Q(-0.00193824f,0.00012820f,-0.00042356f,0.99999803f),
            new Q(-0.01098253f,0.00091040f,-0.00538135f,0.99992478f), new Q(-0.00966421f,0.00024925f,-0.00268816f,0.99994963f),
            new Q(-0.03323078f,0.00226757f,-0.01700908f,0.99930036f), new Q(-0.02899694f,-0.00014195f,-0.00977985f,0.99953163f),
            new Q(-0.06953492f,0.00214342f,-0.03611105f,0.99692339f), new Q(-0.06036928f,-0.00188297f,-0.02162234f,0.99794012f),
            new Q(-0.11176826f,-0.00059893f,-0.05780455f,0.99205148f), new Q(-0.09673916f,-0.00454006f,-0.03520056f,0.99467677f),
            new Q(-0.14880976f,-0.00483104f,-0.07618949f,0.98591453f), new Q(-0.12822197f,-0.00711077f,-0.04787922f,0.99056357f),
            new Q(-0.17322302f,-0.00718452f,-0.08883877f,0.98084140f), new Q(-0.14860745f,-0.00831467f,-0.05796046f,0.98716122f),
            new Q(-0.18444814f,-0.00842048f,-0.09532666f,0.97817218f), new Q(-0.15775898f,-0.00850505f,-0.06391469f,0.98537034f),
            new Q(-0.18441950f,-0.01021521f,-0.09616477f,0.97807842f), new Q(-0.15736639f,-0.00903380f,-0.06575318f,0.98530746f),
            new Q(-0.17370993f,-0.01469260f,-0.08838076f,0.98071289f), new Q(-0.14851271f,-0.00739832f,-0.05976721f,0.98707503f),
            new Q(-0.14772753f,-0.01093230f,-0.07767210f,0.98591286f), new Q(-0.12669918f,-0.00694792f,-0.05181863f,0.99056238f),
            new Q(-0.10957012f,-0.00906942f,-0.05773501f,0.99225944f), new Q(-0.09447990f,-0.00649464f,-0.03704474f,0.99481606f),
            new Q(-0.06455641f,-0.00522233f,-0.03452856f,0.99730283f), new Q(-0.05554627f,-0.00452619f,-0.02241565f,0.99819422f),
            new Q(-0.03085554f,-0.00274962f,-0.01666377f,0.99938118f), new Q(-0.02634037f,-0.00185758f,-0.01145105f,0.99958575f),
            new Q(-0.02488476f,-0.00118395f,-0.01419157f,0.99958891f), new Q(-0.02179505f,-0.00302772f,-0.00813381f,0.99972481f),
            new Q(-0.04140491f,0.00293474f,-0.02639812f,0.99878937f), new Q(-0.03665066f,-0.00510258f,-0.01584355f,0.99918950f),
            new Q(-0.06793644f,0.00900095f,-0.04643991f,0.99656761f), new Q(-0.06022630f,-0.01163503f,-0.02878310f,0.99770182f),
            new Q(-0.10193554f,-0.00210348f,-0.06555669f,0.99262631f), new Q(-0.09056980f,-0.01874015f,-0.03602402f,0.99506187f),
            new Q(-0.13114618f,-0.00904155f,-0.08069336f,0.98803216f), new Q(-0.11832368f,-0.02204612f,-0.03850824f,0.99198318f),
            new Q(-0.14744924f,-0.01137238f,-0.08939212f,0.98495609f), new Q(-0.13379736f,-0.02515283f,-0.03901586f,0.98992091f),
            new Q(-0.15129122f,-0.01058765f,-0.09404722f,0.98394817f), new Q(-0.13617855f,-0.03014259f,-0.04405811f,0.98924500f),
            new Q(-0.15050820f,-0.01082258f,-0.09457985f,0.98401463f), new Q(-0.13412711f,-0.03517797f,-0.04559082f,0.98928958f),
            new Q(-0.14811020f,-0.01168344f,-0.09242999f,0.98457277f), new Q(-0.13158278f,-0.03857917f,-0.04198835f,0.98966390f),
            new Q(-0.14386360f,-0.01440231f,-0.08726028f,0.98563761f), new Q(-0.12837243f,-0.03898814f,-0.03394290f,0.99037784f),
            new Q(-0.13630921f,-0.01515651f,-0.08045821f,0.98727733f), new Q(-0.12233231f,-0.03620711f,-0.02639738f,0.99147719f),
            new Q(-0.12541194f,-0.01416013f,-0.07286258f,0.98932421f), new Q(-0.11313189f,-0.03162553f,-0.02124872f,0.99284917f),
            new Q(-0.11165830f,-0.01259481f,-0.06560822f,0.99149853f), new Q(-0.10172717f,-0.02353393f,-0.02127857f,0.99430627f),
            new Q(-0.09830873f,-0.01113894f,-0.05846491f,0.99337465f), new Q(-0.09021260f,-0.01530161f,-0.02194137f,0.99556321f),
            new Q(-0.08953804f,-0.00911998f,-0.05327861f,0.99451554f), new Q(-0.08269909f,-0.01127021f,-0.01911573f,0.99632746f),
            new Q(-0.08706230f,-0.00884130f,-0.05150058f,0.99483150f), new Q(-0.08037560f,-0.01110576f,-0.01806249f,0.99653912f),
            new Q(-0.08959922f,-0.00961441f,-0.05328696f,0.99450493f), new Q(-0.08231429f,-0.01216458f,-0.02054544f,0.99632037f),
            new Q(-0.09447260f,-0.01038748f,-0.05677540f,0.99385291f), new Q(-0.08646881f,-0.01363775f,-0.02351611f,0.99588358f),
            new Q(-0.09870112f,-0.01090622f,-0.05934994f,0.99328583f), new Q(-0.09041148f,-0.01428698f,-0.02437189f,0.99550372f),
            new Q(-0.10055865f,-0.01146354f,-0.05995574f,0.99305683f), new Q(-0.09230918f,-0.01423495f,-0.02354030f,0.99535030f),
            new Q(-0.10053611f,-0.01162982f,-0.05955178f,0.99308145f), new Q(-0.09241790f,-0.01383195f,-0.02263831f,0.99536681f),
            new Q(-0.10006074f,-0.01163385f,-0.05903803f,0.99316013f), new Q(-0.09206381f,-0.01351841f,-0.02194343f,0.99541950f),
            new Q(-0.09977453f,-0.01158527f,-0.05880600f,0.99320322f), new Q(-0.09184637f,-0.01334495f,-0.02164818f,0.99544841f),
            new Q(-0.09971985f,-0.01152078f,-0.05882658f,0.99320829f), new Q(-0.09179535f,-0.01332631f,-0.02172123f,0.99545175f),
            new Q(-0.09981430f,-0.01146192f,-0.05900509f,0.99318886f), new Q(-0.09184806f,-0.01342459f,-0.02203117f,0.99543875f),
            new Q(-0.09998177f,-0.01143127f,-0.05925099f,0.99315774f), new Q(-0.09195858f,-0.01358683f,-0.02240974f,0.99541789f),
            new Q(-0.10015618f,-0.01143155f,-0.05948400f,0.99312621f), new Q(-0.09207256f,-0.01376989f,-0.02276471f,0.99539679f),
            new Q(-0.10029563f,-0.01144198f,-0.05964358f,0.99310249f), new Q(-0.09215963f,-0.01390757f,-0.02302332f,0.99538088f),
            new Q(-0.10038700f,-0.01145442f,-0.05971500f,0.99308878f), new Q(-0.09222297f,-0.01396424f,-0.02313100f,0.99537176f),
            new Q(-0.10043333f,-0.01146463f,-0.05973470f,0.99308282f), new Q(-0.09226357f,-0.01397030f,-0.02313804f,0.99536771f),
        };
        static readonly Q[] SideHead = {
            new Q(0.00000000f,0.00000000f,0.00000000f,1.00000000f),
            new Q(-0.00731970f,-0.01569131f,0.00395078f,0.99984229f),
            new Q(-0.02271829f,-0.03997716f,0.02496799f,0.99863023f),
            new Q(-0.03698282f,-0.04264630f,0.05035408f,0.99713492f),
            new Q(-0.04432379f,-0.02907750f,0.05515735f,0.99706948f),
            new Q(-0.04915527f,-0.02062414f,0.05487109f,0.99706948f),
            new Q(-0.05079990f,-0.01530931f,0.05511286f,0.99706948f),
            new Q(-0.05203833f,-0.01062463f,0.05505962f,0.99706948f),
            new Q(-0.05467168f,-0.00651342f,0.05311323f,0.99706948f),
            new Q(-0.05877717f,-0.00423437f,0.04878265f,0.99706948f),
            new Q(-0.06435874f,-0.00293338f,0.04125264f,0.99706948f),
            new Q(-0.06977096f,-0.00015696f,0.03137548f,0.99706948f),
            new Q(-0.05446833f,0.00313316f,0.01540877f,0.99839169f),
            new Q(-0.01951249f,0.00218853f,0.00292652f,0.99980295f),
            new Q(0.00000000f,0.00000000f,0.00000000f,1.00000000f),
        };
    }
}
