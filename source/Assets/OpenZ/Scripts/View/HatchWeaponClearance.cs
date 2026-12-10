using System;
using System.Linq;
using UnityEngine;

namespace OpenZ
{
    [DefaultExecutionOrder(86)]
    sealed class HatchWeaponClearance : MonoBehaviour
    {
        const float Margin = .035f, MaxLift = .65f, LowerSpeed = .8f;
        Transform turret;
        Renderer[] weapon, turretParts;
        Bounds[] weaponBounds, turretBounds;
        Vector2[] liftRanges;
        int drivenFrame = -1;
        bool ready;
        float lift;

        public bool Hidden { get; private set; }

        public void Bind(Transform mount, Transform gun)
        {
            turret = mount;
            weapon = gun.GetComponentsInChildren<Renderer>(true).Where(IsSolidMesh).Where(r => r.enabled).ToArray();
            weaponBounds = new Bounds[weapon.Length];
            turretParts = turret.GetComponentsInChildren<Renderer>(true).Where(IsSolidMesh).ToArray();
            turretBounds = new Bounds[turretParts.Length];
            liftRanges = new Vector2[weapon.Length * turretParts.Length];
        }

        static bool IsSolidMesh(Renderer renderer) => renderer is MeshRenderer || renderer is SkinnedMeshRenderer;

        public void Pose(bool canRaise)
        {
            drivenFrame = Time.frameCount;
            ready = canRaise;
            if (!ready) ShowWeapon(false);
        }

        void LateUpdate()
        {
            if (drivenFrame != Time.frameCount || !turret)
            {
                lift = 0f;
                ShowWeapon(true);
                return;
            }
            if (!ready)
            {
                lift = 0f;
                return;
            }
            // WeaponHold has posed the gun for this frame. Lift the whole figure so its hands stay on the grips.
            float scale = turret.TransformVector(Vector3.up).magnitude;
            lift = Mathf.Max(0f, lift - Time.deltaTime * LowerSpeed);
            var start = transform.position;
            transform.position += turret.up * lift;
            lift += RequiredLift(Margin / scale) * scale;
            if (lift > MaxLift)
            {
                transform.position = start;
                lift = 0f;
                ShowWeapon(false);
                return;
            }
            transform.position = start + turret.up * lift;
            ShowWeapon(true);
        }

        float RequiredLift(float margin)
        {
            var turretFromWorld = turret.worldToLocalMatrix;
            for (int i = 0; i < weapon.Length; i++)
                if (weapon[i]) weaponBounds[i] = InTurret(weapon[i], turretFromWorld);
            int solidCount = 0;
            foreach (var part in turretParts)
            {
                if (!part || !part.enabled || !part.gameObject.activeInHierarchy) continue;
                turretBounds[solidCount++] = InTurret(part, turretFromWorld);
            }
            int rangeCount = 0;
            for (int i = 0; i < weapon.Length; i++)
            {
                if (!weapon[i] || !weapon[i].gameObject.activeInHierarchy) continue;
                var gun = weaponBounds[i];
                for (int j = 0; j < solidCount; j++)
                {
                    var solid = turretBounds[j];
                    if (gun.min.x > solid.max.x + margin || gun.max.x < solid.min.x - margin ||
                        gun.min.z > solid.max.z + margin || gun.max.z < solid.min.z - margin) continue;
                    float upper = solid.max.y + margin - gun.min.y;
                    if (upper > 0f) liftRanges[rangeCount++] = new Vector2(solid.min.y - margin - gun.max.y, upper);
                }
            }
            // Each range is the lift at which the two meshes overlap. A raised lid can leave room below it.
            float needed = 0f;
            bool moved;
            do
            {
                moved = false;
                for (int i = 0; i < rangeCount; i++)
                {
                    var range = liftRanges[i];
                    if (needed <= range.x || needed >= range.y) continue;
                    needed = range.y;
                    moved = true;
                }
            } while (moved);
            return needed;
        }

        static Bounds InTurret(Renderer mesh, Matrix4x4 turretFromWorld)
        {
            var matrix = turretFromWorld * mesh.localToWorldMatrix;
            var box = mesh.localBounds;
            var half = box.extents;
            var size = new Vector3(
                Mathf.Abs(matrix.m00) * half.x + Mathf.Abs(matrix.m01) * half.y + Mathf.Abs(matrix.m02) * half.z,
                Mathf.Abs(matrix.m10) * half.x + Mathf.Abs(matrix.m11) * half.y + Mathf.Abs(matrix.m12) * half.z,
                Mathf.Abs(matrix.m20) * half.x + Mathf.Abs(matrix.m21) * half.y + Mathf.Abs(matrix.m22) * half.z);
            return new Bounds(matrix.MultiplyPoint3x4(box.center), size * 2f);
        }

        void ShowWeapon(bool visible)
        {
            if (Hidden == !visible) return;
            Hidden = !visible;
            foreach (var mesh in weapon ?? Array.Empty<Renderer>()) if (mesh) mesh.enabled = visible;
        }

        void OnDisable()
        {
            lift = 0f;
            ShowWeapon(true);
        }
    }
}
