// OpenZ (GPL-3.0). Visual style is independent of robot type, collision, supply,
// animation controller, selection bounds, and the player's team colour preference.
using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace OpenZ
{
    [DisallowMultipleComponent]
    internal sealed class OzRobotStyle : MonoBehaviour
    {
        public const string Label = "ROBOT STYLE";
        public const string Tip = "V2 uses the rebuilt robots and new poses. V1 restores the original seven robots. Switch during a match to compare.";
        const string Pref = "oz_robot_style";
        static int choice;
        static readonly string[] Actors = { "Grunt", "Psycho", "Tough", "Sniper", "Pyro", "Laser", "Electrobot" };
        static readonly Dictionary<string,OzRobotArt> library = new Dictionary<string,OzRobotArt>();
        internal static bool Active
        {
            get
            {
                if (choice == 0)
                {
                    choice = PlayerPrefs.GetInt(Pref, 2) == 1 ? 1 : 2;
                }
                return choice == 2;
            }
        }
        public static string Name => Active ? "V2" : "V1";
        public static void Step(int direction) => SetVersion(Active ? 1 : 2);
        internal static bool Applied(UnitView view) => view && Applied(view.gameObject);
        internal static bool Applied(GameObject owner) => owner && owner.TryGetComponent<OzRobotStyle>(out var s) && s.showing && s.body && s.art && s.body.sharedMesh == s.art.body;

        internal static void SetVersion(int version)
        {
            if (version != 1 && version != 2) throw new ArgumentOutOfRangeException(nameof(version));
            bool revised = version == 2;
            if (Active == revised) return;
            var instances = Object.FindObjectsByType<OzRobotStyle>(FindObjectsInactive.Include,FindObjectsSortMode.None);
            // Do not change the setting or switch half an army if an asset cannot load.
            if (revised)
                foreach (var actor in Actors)
                    if (!Lookup(actor)) return;
            choice = version;
            int changed = 0;
            foreach (var style in instances)
                if (style && style.gameObject.scene.isLoaded && style.SetStyle(revised)) changed++;
            Debug.Log("[OpenZ] Robot style V"+version+" on "+changed+" figures");
            PlayerPrefs.SetInt(Pref, version);
            PlayerPrefs.Save();
        }

        static OzRobotArt Lookup(string actor)
        {
            if (library.TryGetValue(actor, out var a) && a) return a;
            a = Resources.Load<OzRobotArt>("OpenZ/RobotV2/" + actor);
            if (!a || !a.Ready || a.actor != actor)
            {
                Debug.LogWarning("[OpenZ] Missing robot appearance for " + actor + ". Keeping V1.");
                return null;
            }
            library[actor] = a;
            return a;
        }

                                                                                
                                                                               
        [Serializable]
        struct Part
        {
            public Renderer renderer;
            public MeshFilter filter;
            public Mesh original;
            public Material[] slots;

            public void Capture(Renderer r, Mesh mesh, MeshFilter f = null)
            {
                renderer = r; filter = f; original = mesh; slots = r.sharedMaterials;
            }
            public bool Fits(Mesh mesh) => renderer && original && mesh && slots.Length >= mesh.subMeshCount;
            public void Restore()
            {
                if (filter) filter.sharedMesh = original;
                if (renderer) renderer.sharedMaterials = slots;
            }
            public void Change(Mesh mesh, Material team)
            {
                if (!renderer) return;
                if (filter) filter.sharedMesh = mesh;
                var m = new Material[mesh.subMeshCount];
                Array.Copy(slots, m, m.Length);
                m[0] = team;
                renderer.sharedMaterials = m;
            }
        }
        [Serializable] struct Accessory { public MeshFilter filter; public Mesh original; }
        [Serializable] struct Marker { public Transform t; public Vector3 before, after; }

        [SerializeField] string actor;
        [SerializeField] SkinnedMeshRenderer body;
        [SerializeField] Part skin, held, rotator;
        [SerializeField] Accessory[] accessories;
        [SerializeField] Marker[] markers;
        [SerializeField] Bounds bounds;
        [SerializeField] OzRobotArt art;
        [SerializeField] Material current;
        [SerializeField] bool showing;
        [SerializeField] TeamPaint paint;

        internal static void Attach(GameObject owner, string type)
        {
            if (!owner || string.IsNullOrEmpty(type)) return;
            string name = null;
            for (int i = 0; i < Actors.Length; i++)
                if (string.Equals(Actors[i],type,StringComparison.OrdinalIgnoreCase)) { name = Actors[i]; break; }
            if (name == null) return;
            if (owner.TryGetComponent<UnitView>(out var view) && view.Obj != null && view.Obj.IsHero) return;
            if (!owner.TryGetComponent<OzRobotStyle>(out var style))
            {
                var s = owner.GetComponentInChildren<SkinnedMeshRenderer>(true);
                if (!s || !s.sharedMesh || s.name != "BS01_Body") return;
                style = owner.AddComponent<OzRobotStyle>();
                style.Capture(s, name);
            }
            if (style.actor != name || !style.body) return;
            if (!style.SetStyle(Active) && style.showing) style.BindPose();
        }

        void Capture(SkinnedMeshRenderer s, string name)
        {
            body = s; actor = name; bounds = s.localBounds;
            paint = GetComponent<TeamPaint>();
            skin.Capture(s, s.sharedMesh);
            var extras = new List<Accessory>();
            foreach (var m in GetComponentsInChildren<MeshFilter>(true))
            {
                if (!m.sharedMesh || !m.TryGetComponent<MeshRenderer>(out var renderer)) continue;
                if (m.name == "BS01_Weapon_" + actor) held.Capture(renderer, m.sharedMesh, m);
                else if (actor == "Electrobot" && m.name == "BarrelSpin") rotator.Capture(renderer, m.sharedMesh, m);
                else if (actor == "Grunt" && m.name.StartsWith("BS01_Kit_Grunt_", StringComparison.Ordinal))
                    extras.Add(new Accessory { filter = m, original = m.sharedMesh });
            }
            accessories = extras.ToArray();
        }

        Marker[] MapAnchors()
        {
            var p = held.filter.transform;
            var points = new List<Marker>();
            var targets = GetComponentsInChildren<Transform>(true);
            foreach (var a in art.anchors)
            {
                foreach (var t in targets)
                {
                    if (t.name != a.name || !t.parent) continue;
                    bool onBody = !string.IsNullOrEmpty(a.parentBone);
                    if (onBody ? t.parent.name != a.parentBone : t.parent != p) continue;
                    points.Add(new Marker { t = t, before = t.localPosition, after = a.local });
                    break;
                }
            }
#if UNITY_EDITOR
            if (points.Count != art.anchors.Length)
                Debug.LogWarning("[OpenZ] "+actor+" visual attachments "+points.Count+"/"+art.anchors.Length);
#endif
            return points.ToArray();
        }

        void BindPose()
        {
            if (!showing) return;
            if (actor == "Electrobot" && TryGetComponent<WeaponHold>(out var electro)) electro.ElectroContact(true);
            OzRobotHold98.Attach(gameObject, actor);
            OzGruntFall98.Attach(gameObject, actor);
            if (TryGetComponent<UnitView>(out var view) && view.Obj != null)
                OzPosePreview81.Attach(view,GetComponentInChildren<Animator>(true),body,view.Obj.Type);
        }

        // Different vertex counts cannot share the previous draw's deformation
        // buffer. BS01 already uses camera-only motion vectors.
        void SetBody(Mesh mesh)
        {
            bool enabledBefore = body.enabled;
            body.enabled = false;
            body.skinnedMotionVectors = false;
            body.sharedMesh = null;
            body.sharedMesh = mesh;
            body.localBounds = bounds;
            body.enabled = enabledBefore;
        }

        bool SetStyle(bool revised)
        {
            if (!body || showing == revised) return false;
            if (revised)
            {
                if (!art) art = Lookup(actor);
                if (!art || !skin.Fits(art.body) || !held.Fits(art.prop) || !held.filter ||
                    (art.spinner && !rotator.Fits(art.spinner)) || body.bones.Length != art.body.bindposeCount)
                {
                    Debug.LogWarning("[OpenZ] Incompatible robot rig, retained V1 for " + actor);
                    return false;
                }
                if (markers == null || markers.Length == 0) markers = MapAnchors();
                SetBody(art.body);
                showing = true;
                current = null;
                Repaint(paint ? paint.Team : Team.Neutral);
            }
            else
            {
                showing = false;
                if (actor == "Electrobot" && TryGetComponent<WeaponHold>(out var electro)) electro.ElectroContact(false);
                OzRobotHold98.Detach(gameObject);
                OzGruntFall98.Detach(gameObject);
                OzPosePreview81.Detach(GetComponentInChildren<Animator>(true));
                SetBody(skin.original);
                if (actor == "Psycho" && TryGetComponent<OzPsychoGun>(out var rotary)) rotary.Retire();
                skin.Restore(); held.Restore(); rotator.Restore();
                current = null;
            }
            foreach (var item in accessories)
                if (item.filter) item.filter.sharedMesh = revised ? null : item.original;
            if (markers != null)
                foreach (var m in markers)
                    if (m.t) m.t.localPosition = revised ? m.after : m.before;
            if (paint) paint.Apply();
            if (revised) BindPose();
            return true;
        }

        // The V2 burner nozzle in the visible prop's own axes.
        internal static readonly Vector3 PyroTip=new Vector3(.3152f,-.295f,-1.41887f);
        internal bool PyroMouth(out Vector3 at)
        {
            at=default;
            if(!showing || actor!="Pyro" || !held.filter)return false;
            at=held.filter.transform.TransformPoint(PyroTip);
            return true;
        }

        internal void Repaint(Team team)
        {
            if (!showing || !art) return;
            var next = art.Palette(team);
            if (next == current) return;
            current = next;
            skin.Change(art.body, next);
            held.Change(art.prop, next);
            if (actor == "Psycho") OzPsychoGun.Fit(gameObject,held.filter,next);
            if (art.spinner) rotator.Change(art.spinner, next);
        }
    }
}
