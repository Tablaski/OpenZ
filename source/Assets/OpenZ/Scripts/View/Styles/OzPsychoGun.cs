using UnityEngine;

namespace OpenZ
{
    // One barrel pack per revised prop. The old model has different geometry
    // and is always restored intact by the in-game appearance switch.
    [DisallowMultipleComponent, DefaultExecutionOrder(84)]
    public sealed class OzPsychoGun : MonoBehaviour
    {
        public static readonly Quaternion Bore = Quaternion.AngleAxis(12f,Vector3.right);
        public static readonly Vector3 Tip = Bore * new Vector3(.15f,-.28985f,-1.266434f);
        const float PortRadius = .129f;
        static Mesh housing, cluster;
        [SerializeField] Transform pack;
        [SerializeField] MeshRenderer barrelPaint;
        [SerializeField] UnitView owner;
        Transform copy;
        Quaternion copyBasis;
        float spin, degreesPerSecond, driven;
        internal Transform Pack => pack;
        internal Vector3 Axis => -pack.forward;
        internal Vector3 TipCenter => pack.position;
        internal bool Active => isActiveAndEnabled && pack;
        internal int Pulses { get; private set; }
        internal float Angle => spin;
        internal float Rate => degreesPerSecond;

        internal static void Fit(GameObject robot, MeshFilter prop, Material paint)
        {
            if (!housing) housing = Resources.Load<Mesh>("OpenZ/RobotV2/PsychoHousing");
            if (!cluster) cluster = Resources.Load<Mesh>("OpenZ/RobotV2/PsychoRotor");
            if (!housing || !cluster || !prop.TryGetComponent<MeshRenderer>(out var source)) return;
            if (!robot.TryGetComponent<OzPsychoGun>(out var g)) g = robot.AddComponent<OzPsychoGun>();
            if (!g.pack)
            {
                g.owner = robot.GetComponent<UnitView>();
                var obj = new GameObject("Psycho_Barrels") { layer = prop.gameObject.layer };
                g.pack = obj.transform;
                g.pack.SetParent(prop.transform,false);
                g.pack.SetLocalPositionAndRotation(Tip,Bore);
                obj.AddComponent<MeshFilter>().sharedMesh = cluster;
                var r = g.barrelPaint = obj.AddComponent<MeshRenderer>();
                r.shadowCastingMode = source.shadowCastingMode;
                r.receiveShadows = source.receiveShadows;
                r.lightProbeUsage = source.lightProbeUsage;
                r.motionVectorGenerationMode = source.motionVectorGenerationMode;
                r.renderingLayerMask = source.renderingLayerMask;
            }
            prop.sharedMesh = housing;
            g.barrelPaint.sharedMaterial = paint;
            g.barrelPaint.enabled = source.enabled;
            g.pack.gameObject.SetActive(true);
            g.enabled = true;
        }

        internal void Retire()
        {
            if (pack) pack.gameObject.SetActive(false);
            degreesPerSecond = driven = 0;
            copy = null;
            enabled = false;
        }

        internal void AttachCopy(Transform duplicate)
        {
            copy = duplicate;
            if (copy) copyBasis = copy.localRotation * Quaternion.AngleAxis(-spin,Vector3.forward);
        }

        // Fire from the real port currently nearest twelve o'clock. A round
        // does not drag the barrels by a whole notch when the spin is slow.
        internal Vector3 Mouth(bool fps = false)
        {
            var frame = fps && copy ? copy : pack;
            float a = Mathf.Round(spin/60f)*60f*Mathf.Deg2Rad;
            return frame.TransformPoint(new Vector3(PortRadius*Mathf.Sin(a),PortRadius*Mathf.Cos(a),0f));
        }

        internal void Fire()
        {
            Pulses++;
            driven = .195f;
        }

        internal Vector3 Chute => pack.parent.TransformPoint(Bore * new Vector3(-.097f,-.226f,-.332f));
        internal Vector3 Outward => -pack.parent.right;

        void LateUpdate()
        {
            if (!pack || (degreesPerSecond<=0f && driven<=0f)) return;
            var game = ZGame.I;
            if (game && game.paused) return;
            if (owner && owner.Dying) driven = 0f;
            float dt = Time.deltaTime * (game ? Mathf.Min(1.1f,game.gameSpeed) : 1f);
            // Six-fold symmetry. Stay below the apparent reversal speed at 24/30 fps.
            float step = Mathf.Min(dt,.042f);
            driven = Mathf.Max(0f,driven - dt);
            float prev = degreesPerSecond;
            degreesPerSecond = Mathf.MoveTowards(degreesPerSecond, driven>0f ? 625f : 0f, dt*(driven>0f ? 5520f : 1330f));
            spin = Mathf.Repeat(spin + (prev+degreesPerSecond)*.5f*step,360f);
            var turn = Quaternion.AngleAxis(spin,Vector3.forward);
            pack.localRotation = Bore * turn;
            if (copy) copy.localRotation = copyBasis * turn;
        }
    }
}
