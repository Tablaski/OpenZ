using System.Collections.Generic;
using System.Linq;
using OpenZ.Multiplayer;
using OpenZ.Sim;
using UnityEngine;

namespace OpenZ
{
    [DefaultExecutionOrder(110)]
    public sealed class OzHeavy1996Model : MonoBehaviour
    {
        public const string ResourcesPath = "OpenZ/Heavy1996/";
        const string Suspension = "Heavy1996Suspension";
        const float WheelRadius = .362f, WheelY = .477f, EndZ = 1.265f, BeltRadius = .425f;
        const float BeltLength = 4f * EndZ + 2f * Mathf.PI * BeltRadius;
        const int Shoes = 64, Wheels = 4;
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int GltfBaseColor = Shader.PropertyToID("baseColorFactor");
        static readonly Dictionary<(Material, Team), Material> Finishes = new Dictionary<(Material, Team), Material>();
        static readonly Dictionary<string, Texture2D> Portraits = new Dictionary<string, Texture2D>();
        static GameObject prefab;

        readonly Transform[,] shoes = new Transform[2, Shoes];
        readonly Transform[,] wheels = new Transform[2, Wheels];
        readonly float[] travel = new float[2];
        readonly float[,] stroke = new float[2, Wheels];
        readonly List<(Renderer, Material[])> stripes = new List<(Renderer, Material[])>();
        ZObject unit;
        Transform model, hull;
        Vector3 previous;
        float previousYaw;
        Team painted = (Team)(-1);

        public static GameObject Asset => prefab ? prefab : (prefab = Resources.Load<GameObject>(ResourcesPath + "Heavy1996"));

        public static void Fit(UnitView view, ZObject unit)
        {
            if (unit.UsesHeavy1996 && !view.GetComponent<OzHeavy1996Model>())
                FitRig(view.gameObject, unit);
        }

        internal static void FitPlacementGhost(GameObject root, Team team)
        {
            var rig = FitRig(root, new ZObject { Owner = team });
            if (rig) rig.enabled = false;
        }

        static OzHeavy1996Model FitRig(GameObject root, ZObject unit)
        {
            if (!Asset)
            {
                Debug.LogWarning("The Heavy 1996 runtime model is missing.", root);
                return null;
            }
            var stock = root.transform.Find("Model");
            var rig = root.AddComponent<OzHeavy1996Model>();
            if (!rig.Mount(unit))
            {
                rig.enabled = false;
                Destroy(rig);
                Debug.LogWarning("Heavy 1996 runtime model is missing or incomplete.", root);
                return null;
            }

            if (stock)
            {
                stock.gameObject.SetActive(false);
                foreach (var node in stock.GetComponentsInChildren<Transform>(true))
                    node.name = "Heavy1996HiddenStock";
            }
            return rig;
        }

        public static Texture2D Portrait(Team team)
        {
            if (team == Team.Neutral) team = UnitArt.HumanDrawnBlue ? Team.Blue : Team.Red;
            string key = TeamColors.PortraitKey(team);
            if (!Portraits.TryGetValue(key, out var portrait))
            {
                portrait = Resources.Load<Texture2D>(ResourcesPath + "portrait_heavy_1996_" + key);
                Portraits[key] = portrait;
            }
            return portrait;
        }

        bool Mount(ZObject obj)
        {
            if (!Asset) return false;
            unit = obj;
            model = Instantiate(Asset, transform).transform;
            model.SetAsFirstSibling();
            model.localScale *= 5.80f / (1.771f + 2.296f);
            model.localPosition += new Vector3(0f, .00335f, .2625f) * model.localScale.x;

            var nodes = model.GetComponentsInChildren<Transform>(true).GroupBy(t => t.name).ToDictionary(group => group.Key, group => group.First());
            if (!nodes.TryGetValue("Heavy1996Hull", out hull) ||
                !nodes.TryGetValue("TurretPivot", out var turret) ||
                !nodes.TryGetValue("GunElevation", out var gun) ||
                !nodes.ContainsKey("Muzzle"))
            {
                model.gameObject.SetActive(false);
                Destroy(model.gameObject);
                return false;
            }
            hull.name = Suspension;
            turret.name = "Heavy1996TurretYaw";
            gun.name = "Heavy1996BarrelPitch";
            var recoil = new GameObject("Heavy1996Recoil").transform;
            recoil.SetParent(gun, false);
            var barrelParts = gun.Cast<Transform>().Where(child => child != recoil).ToArray();
            foreach (var part in barrelParts) part.SetParent(recoil, false);

            for (int side = 0; side < 2; side++)
            {
                string key = side == 0 ? "-1" : "+1";
                for (int i = 0; i < Shoes; i++) shoes[side, i] = nodes[$"TreadLink_{key}_{i:00}"];
                for (int i = 0; i < Wheels; i++) wheels[side, i] = nodes[$"RoadWheel_{key}_{i}"];
            }
            foreach (var renderer in model.GetComponentsInChildren<Renderer>())
            {
                var slots = renderer.sharedMaterials;
                if (slots.Any(IsTeamPaint))
                {
                    stripes.Add((renderer, slots));
                    continue;
                }
                for (int i = 0; i < slots.Length; i++) slots[i] = ReadableFinish(slots[i], Team.Neutral);
                renderer.sharedMaterials = slots;
            }
            ApplyPaint();
            previous = model.position;
            previousYaw = model.eulerAngles.y;
            return true;
        }

        void ApplyPaint()
        {
            var shown = TeamColors.Shown(unit.Owner);
            if (shown == painted) return;
            painted = shown;
            foreach (var (renderer, original) in stripes)
            {
                var slots = new Material[original.Length];
                for (int i = 0; i < slots.Length; i++) slots[i] = ReadableFinish(original[i], shown);
                renderer.sharedMaterials = slots;
            }
        }

        static bool IsTeamPaint(Material material) => material && material.name == "red";

        static Material ReadableFinish(Material source, Team shown)
        {
            if (!source) return source;
            bool teamPaint = IsTeamPaint(source);
            var key = (source, teamPaint ? shown : Team.Neutral);
            if (Finishes.TryGetValue(key, out var finish) && finish) return finish;

            // Match the standard Heavy's warm armor and hardware while retaining the model's texture maps.
            Vector3 gain = source.name switch
            {
                "olive" or "shade" or "panel" => new Vector3(8.05f, 4.784f, 3.128f),
                "rimDark" or "steelShade" => new Vector3(3.85f, 2.45f, 1.30f),
                "trackShade" or "track" or "rust" => new Vector3(2.95f, 2.40f, 1.74f),
                "dark" or "rubber" => new Vector3(1.85f, 1.60f, 1.34f),
                "rim" or "steel" => new Vector3(2.15f, 1.18f, .66f),
                "silver" => new Vector3(1.25f, .92f, .57f),
                "barrel" => new Vector3(3.10f, 1.65f, .74f),
                "barrelBand" => new Vector3(3.70f, 2.40f, 1.38f),
                _ => Vector3.one
            };
            if (!teamPaint && gain == Vector3.one) return source;

            bool gltf = source.HasProperty(GltfBaseColor);
            if (!gltf && !source.HasProperty(BaseColor)) return source;
            // glTFast stores the tint in sRGB. Lift it in linear space and keep the original texture maps.
            Color original = gltf ? (Color)source.GetVector(GltfBaseColor) : source.GetColor(BaseColor);
            Color linear = original.linear;
            if (teamPaint)
                linear = Color.Lerp(TeamColors.OriginalPaint(shown), Color.white, .22f).linear;
            else
            {
                linear.r *= gain.x;
                linear.g *= gain.y;
                linear.b *= gain.z;
            }
            Color tint = new Color(Mathf.Clamp01(linear.r), Mathf.Clamp01(linear.g), Mathf.Clamp01(linear.b), original.a).gamma;
            finish = new Material(source);
            if (gltf) finish.SetVector(GltfBaseColor, tint);
            else finish.SetColor(BaseColor, tint);
            return Finishes[key] = finish;
        }

        internal VLVehicle Lighting(VLVehicle template)
        {
            var mounts = new List<VLSocket>();
            float scale = model.localScale.x;
            var head = template.sockets?.FirstOrDefault(socket => socket?.kind == "head");
            var tail = template.sockets?.FirstOrDefault(socket => socket?.kind == "tail");

            void Socket(string id, string kind, Vector3 lens, VLSocket reference, Vector3 fallbackAxis,
                float fallbackSize, float fallbackHalo, float[] fallbackColor, float sizeFactor = 1f)
            {
                var inRoot = model.localPosition + lens * scale;
                var axis = fallbackAxis;
                if (reference?.nrm is { Length: >= 3 } normal)
                {
                    float side = Mathf.Sign(lens.x);
                    float lateral = kind == "head" ? -side : side;
                    axis = new Vector3(lateral * Mathf.Abs(normal[0]), normal[1], normal[2]);
                }
                mounts.Add(new VLSocket
                {
                    id = id, kind = kind, node = Suspension, nodeScale = scale,
                    pos = new[] { lens.x, lens.y, lens.z }, root = new[] { inRoot.x, inRoot.y, inRoot.z },
                    nrm = new[] { axis.x, axis.y, axis.z }, rootNrm = new[] { axis.x, axis.y, axis.z },
                    size = (reference?.size ?? fallbackSize) * sizeFactor,
                    halo = (reference?.halo ?? fallbackHalo) * sizeFactor,
                    rgb = reference?.rgb ?? fallbackColor, colour = reference?.colour, directional = reference?.directional ?? true
                });
            }

            const float pairedLensScale = .70710678f; // Two rear lenses share the stock lamp's lit area.
            var headColor = new[] { 1f, .84f, .6f };
            var tailColor = new[] { 1f, .06f, .03f };
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                Socket(i == 0 ? "head_L" : "head_R", "head", new Vector3(side * .786f, .942f, -1.812f),
                    head, Vector3.back, .12f, .85f, headColor);
                Socket($"tail_{i}_inner", "tail", new Vector3(side * .924f, .856f, 1.774f),
                    tail, Vector3.forward, .09f, .5f, tailColor, pairedLensScale);
                Socket($"tail_{i}_outer", "tail", new Vector3(side * 1.036f, .856f, 1.774f),
                    tail, Vector3.forward, .09f, .5f, tailColor, pairedLensScale);
            }
            return new VLVehicle { type = DuelUnitRoster.Heavy1996, sockets = mounts.ToArray(), headlight = template.headlight, brake = true };
        }

        void LateUpdate()
        {
            if (!model || unit == null) return;
            ApplyPaint();
            if (unit.Destroyed) return;
            var moved = model.InverseTransformVector(model.position - previous);
            float yaw = model.eulerAngles.y;
            float turn = Mathf.DeltaAngle(previousYaw, yaw) * Mathf.Deg2Rad;
            previous = model.position;
            previousYaw = yaw;
            // Exit animations and teleports position the whole rig without spinning the wheels.
            if (moved.sqrMagnitude > 1f) return;
            for (int side = 0; side < 2; side++)
            {
                travel[side] = Mathf.Repeat(travel[side] - moved.z + shoes[side, 0].localPosition.x * turn, BeltLength);
                for (int i = 0; i < Wheels; i++)
                {
                    var wheel = wheels[side, i];
                    var p = wheel.localPosition;
                    var contact = model.TransformPoint(new Vector3(shoes[side, 0].localPosition.x, WheelY - BeltRadius - .055f, p.z));
                    var game = ZGame.I;
                    float target = game ? (game.GroundY(contact.x, contact.z) + .014f - contact.y) /
                        Mathf.Max(.1f, model.TransformVector(Vector3.up).y) : 0f;
                    stroke[side, i] = Mathf.Lerp(stroke[side, i], Mathf.Clamp(target, -.075f, .10f),
                        1f - Mathf.Exp(-18f * Time.deltaTime));
                    p.y = WheelY + stroke[side, i];
                    wheel.SetLocalPositionAndRotation(p,
                        Quaternion.AngleAxis(-travel[side] / WheelRadius * Mathf.Rad2Deg, Vector3.right));
                }
                for (int i = 0; i < Shoes; i++) PlaceShoe(side, i);
            }
        }

        void PlaceShoe(int side, int index)
        {
            float d = Mathf.Repeat(index * BeltLength / Shoes - travel[side], BeltLength);
            float y, z, angle;
            if (d < 2f * EndZ)
            {
                y = WheelY + BeltRadius;
                z = -EndZ + d;
                angle = 0f;
            }
            else if (d < 2f * EndZ + Mathf.PI * BeltRadius)
            {
                angle = (d - 2f * EndZ) / BeltRadius;
                y = WheelY + BeltRadius * Mathf.Cos(angle);
                z = EndZ + BeltRadius * Mathf.Sin(angle);
            }
            else if (d < 4f * EndZ + Mathf.PI * BeltRadius)
            {
                y = WheelY - BeltRadius;
                z = 3f * EndZ + Mathf.PI * BeltRadius - d;
                angle = Mathf.PI;
            }
            else
            {
                angle = Mathf.PI + (d - 4f * EndZ - Mathf.PI * BeltRadius) / BeltRadius;
                y = WheelY + BeltRadius * Mathf.Cos(angle);
                z = -EndZ + BeltRadius * Mathf.Sin(angle);
            }
            float wheel = Mathf.Clamp((z + 1.113f) / .742f, 0f, Wheels - 1);
            int left = Mathf.Min(Wheels - 2, Mathf.FloorToInt(wheel));
            y += Mathf.Lerp(stroke[side, left], stroke[side, left + 1], wheel - left);
            var shoe = shoes[side, index];
            shoe.SetLocalPositionAndRotation(new Vector3(shoe.localPosition.x, y, z),
                Quaternion.AngleAxis(angle * Mathf.Rad2Deg, Vector3.right));
        }
    }
}
