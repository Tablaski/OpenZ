using System;
using System.Collections.Generic;
using OpenZ.Sim;
using UnityEngine;

namespace OpenZ
{
    public sealed class OzFlameTankView : MonoBehaviour
    {
        internal const string TurretNode = "Flame turret", HatchPrefix = "flameTank_", HatchFrameNode = HatchPrefix + "HatchFrame";
        Transform turret;
        Transform[] muzzles, pilots, reservoirs;
        readonly Light[] jetLights = new Light[4];
        readonly List<MeshRenderer> heatedBarrelParts = new();
        MaterialPropertyBlock paint;
        float displayedHeat;
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int HeatTint = Shader.PropertyToID("_EmissionMapColor");
        const string SurfaceFolder = "OpenZ/FlameTank/flame-tank-";
        static Material armor, armorEdge, armorPanel, trim, barrelSteel, teamPaint, rubber, shadow, bronze, yellow, badge, ivory;
        readonly Dictionary<Vector4, Mesh> boxes = new();
        ZObject unit;
        float lastPulse = -100, nextSmoke;
        Vector3 impact;
        Transform pivot;

        public static void Fit(UnitView view, ZObject owner)
        {
            if (owner.Type != ZFlameTank.Type) return;
            FitModel(view.gameObject,owner.Owner,owner);
        }

        internal static void FitModel(GameObject view, Team teamColor, ZObject owner = null)
        {
            Transform pivot = null;
            foreach (var node in view.GetComponentsInChildren<Transform>(true))
                if (node.name == "TankTurretYaw") { pivot = node; break; }
            if (!pivot) return;
            foreach (var renderer in pivot.GetComponentsInChildren<Renderer>(true)) renderer.enabled = false;
            var visual = view.AddComponent<OzFlameTankView>();
            visual.paint = new MaterialPropertyBlock();
            visual.unit = owner;
            visual.pivot = pivot;
            EnsureMaterials();
            visual.BuildTurret(pivot);
            visual.AddHullBands(view.transform);
            if (!view.TryGetComponent<TeamPaint>(out var team))
                team = view.AddComponent<TeamPaint>();
            team.Team = teamColor;
            visual.turret.localRotation = Quaternion.Euler(0, 180, 0);
            if (owner == null) { visual.enabled = false; return; }
            for (int i = 0; i < visual.jetLights.Length; i++)
            {
                var lamp = Node("Flame bounce light",view.transform,Vector3.zero).gameObject.AddComponent<Light>();
                lamp.type = LightType.Point;
                lamp.color = new Color(1f,.26f,.045f);
                lamp.range = 6f;
                lamp.intensity = 0;
                visual.jetLights[i] = lamp;
            }
            foreach (var pilot in visual.pilots) visual.AddPilot(pilot);
        }

        void AddHullBands(Transform root)
        {
            foreach (var plate in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!plate.sharedMesh || !plate.name.StartsWith("Tank_sideplate_",StringComparison.OrdinalIgnoreCase)) continue;
                Transform space = plate.transform.parent;
                Bounds local = plate.sharedMesh.bounds;
                Bounds bounds = new Bounds(space.InverseTransformPoint(plate.transform.TransformPoint(local.center)),Vector3.zero);
                for (int i=0;i<8;i++)
                {
                    Vector3 side = new Vector3((i&1)==0 ? -1 : 1,(i&2)==0 ? -1 : 1,(i&4)==0 ? -1 : 1);
                    bounds.Encapsulate(space.InverseTransformPoint(plate.transform.TransformPoint(local.center + Vector3.Scale(local.extents,side))));
                }
                float sign = Mathf.Sign(root.InverseTransformPoint(space.TransformPoint(bounds.center)).x);
                float x = (sign < 0 ? bounds.min.x : bounds.max.x) + sign * .012f;
                for (int stripe=0;stripe<2;stripe++)
                {
                    var band = Box("Pyro Tank owner band",space,V(x,bounds.center.y,bounds.center.z + (stripe-.5f)*.38f),
                        V(.032f,bounds.size.y*.67f,.25f),.012f,teamPaint);
                    band.localRotation = Quaternion.Euler(16,0,0);
                }
            }
        }

        void AddPilot(Transform socket)
        {
            var emitter = socket.gameObject.AddComponent<ParticleSystem>();
            var main = emitter.main;
            main.startLifetime = .30f;
            main.startSpeed = .86f;
            main.startSize = new ParticleSystem.MinMaxCurve(.085f,.155f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(.32f,.55f,1f),new Color(1f,.57f,.09f));
            var emission = emitter.emission;
            emission.rateOverTime = 50;
            var shape = emitter.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.rotation = new Vector3(-90, 0, 0);
            shape.angle = 7;
            shape.radius = .017f;
            var renderer = socket.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = PilotMaterial();
            var lamp = Node("Pilot glow",socket,Vector3.up*.055f).gameObject.AddComponent<Light>();
            lamp.type = LightType.Point;
            lamp.color = new Color(1f,.42f,.10f);
            lamp.range = .82f;
            lamp.intensity = .68f;
            emitter.Play();
        }

        static Material pilotMaterial;
        static Material PilotMaterial()
        {
            if (pilotMaterial) return pilotMaterial;
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (!shader) shader = Shader.Find("Sprites/Default");
            pilotMaterial = new Material(shader);
            var shape = new Texture2D(32,32,TextureFormat.RGBA32,false);
            for (int y=0;y<32;y++)
            for (int x=0;x<32;x++)
            {
                float r = new Vector2((x-15.5f)/15.5f,(y-15.5f)/15.5f).magnitude;
                shape.SetPixel(x,y,new Color(1,1,1,Mathf.Pow(Mathf.Clamp01(1-r),1.55f)));
            }
            shape.Apply();
            pilotMaterial.SetTexture("_BaseMap",shape);
            pilotMaterial.SetTexture("_MainTex",shape);
            pilotMaterial.SetFloat("_Surface",1);
            pilotMaterial.SetFloat("_SrcBlend",(float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            pilotMaterial.SetFloat("_DstBlend",(float)UnityEngine.Rendering.BlendMode.One);
            pilotMaterial.SetFloat("_ZWrite",0);
            pilotMaterial.renderQueue = 3000;
            return pilotMaterial;
        }

        internal void Fire(ZObject victim, Vector3 to, bool primary, FxManager fx)
        {
            if (!primary)
            {
                OpenZPyroFire.DragonSplash(-unit.Id * 2 - 2, muzzles[0].position,victim,to);
                return;
            }
            impact = to;
            AimBarrels();
            if (Time.time - lastPulse < .045f) return;
            lastPulse = Time.time;
            for (int i = 0; i < 2; i++)
            {
                Transform mouth = muzzles[i];
                Vector3 offset = turret.right * mouth.localPosition.x;
                if (!OpenZPyroFire.FlameTankCue(-unit.Id * 2 - 2 - i, mouth, victim, to + offset) && fx)
                    fx.Flame(mouth.position,to + offset);
            }
        }

        void AimBarrels()
        {
            Vector3 direction = impact - turret.position;
            if (direction.sqrMagnitude < .1f) return;
            Quaternion estimate = Quaternion.LookRotation(direction, Vector3.up);
            Vector3 barrelHeight = estimate * (Vector3.up * muzzles[0].localPosition.y * turret.lossyScale.y);
            direction -= barrelHeight;
            if (direction.sqrMagnitude > .1f)
                turret.rotation = Quaternion.LookRotation(direction, Vector3.up);
        }

        void LateUpdate()
        {
            if (pilots == null || muzzles == null) return;
            bool alive = unit != null && !unit.Destroyed;
            if (!alive)
                foreach (var pilot in pilots)
                    if (pilot.gameObject.activeSelf) pilot.gameObject.SetActive(false);
            var world = alive ? unit.World : null;
            // Guests and replays receive fire events without running the attack tick locally.
            float speed = Mathf.Clamp(ZGame.I ? ZGame.I.gameSpeed : 1f,.25f,1f);
            bool firing = world != null && (world.DuelIsReplica
                ? Time.time - lastPulse < OpenZPyroFire.JetHold/speed
                : unit.FlameFiringAt(world.Time));
            float temperature = world != null ? (float)unit.FlameHeatAt(world.Time) : 0f;
            if (!firing)
                for (int i=0;i<muzzles.Length;i++) OpenZPyroFire.DragonStop(-unit.Id * 2 - 2 - i);
            if (firing) AimBarrels();

            if (temperature != displayedHeat)
            {
                displayedHeat = temperature;
                float glow = Mathf.Pow(temperature, 1.4f);
                float whiteHeat = Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.67f,.96f,temperature));
                var tint = new Vector4(glow,glow*Mathf.Lerp(.48f,1f,whiteHeat),
                    glow*Mathf.Lerp(.08f,1f,whiteHeat),1);
                // The heat map and the hit flash use separate emission properties.
                foreach (var renderer in heatedBarrelParts)
                {
                    renderer.GetPropertyBlock(paint, 0);
                    paint.SetVector(HeatTint,tint);
                    renderer.SetPropertyBlock(paint, 0);
                }
            }
            if (!firing && temperature > .02f) CooldownEffects(temperature);
            float dt = Time.deltaTime;
            Vector3 origin = (muzzles[0].position + muzzles[1].position) * .5f;
            for (int i=0;i<jetLights.Length;i++)
            {
                jetLights[i].transform.position = Vector3.Lerp(origin,impact,(i + .65f)/jetLights.Length);
                float intensity = firing ? Mathf.Lerp(2f,7f,NightGrade.NightK) : 0f;
                jetLights[i].intensity = Mathf.MoveTowards(jetLights[i].intensity,intensity,dt*34f);
            }
        }

        void CooldownEffects(float temperature)
        {
            bool puff = Time.time >= nextSmoke;
            if (puff) nextSmoke = Time.time + Mathf.Lerp(.36f, .13f, temperature);
            foreach (var muzzle in muzzles)
            {
                Vector3 outlet = muzzle.position + muzzle.forward * .09f;
                OpenZPyroFire.MuzzleShimmer(outlet + muzzle.forward * .18f, temperature);
                if (puff && OpenZFxPlayer.I)
                    OpenZFxPlayer.I.EmitChannel("m12_smoke", outlet,
                        muzzle.forward * .42f + Vector3.up * .63f, 1.15f,
                        Mathf.Lerp(.24f,.69f,temperature), OpenZPyroFire.SmokeDark, .44f * temperature);
            }
        }

        internal void Detonate(FxManager fx)
        {
            if (!fx || reservoirs == null) return;
            OpenZPyroFire.IgnitePyroTankWreck((reservoirs[0].position + reservoirs[1].position) * .5f, turret.right);
            var player = OpenZFxPlayer.I;
            for (int side = 0; side < reservoirs.Length; side++)
            {
                Vector3 center = reservoirs[side].position;
                Vector3 outward = turret.right * (side == 0 ? -1 : 1);
                fx.AddLight(center,new Color(1f,.49f,.14f),26f,14f,.85f,.24f,true);
                for (int i = 0; i < 14; i++)
                {
                    float angle = i * 2.39996f;
                    Vector3 radial = new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
                    Vector3 velocity = outward * 2.5f + radial * (1.4f + i % 4 * .84f) + Vector3.up * (1.1f + i % 5 * .63f);
                    if (player)
                    {
                        player.EmitChannel("m12_fire",center + radial * .18f,velocity,.60f+i%4*.12f,
                            1.45f+i%5*.34f,Color.white,.95f);
                        if (i%2==0)
                            player.EmitChannel("m12_smoke",center + Vector3.up * .32f,velocity*.57f + Vector3.up,
                                2.1f+i%5*.23f,1.28f+i%4*.39f,new Color(.24f,.215f,.18f),.66f);
                    }
                    else if (i%2 == 0) fx.Flame(center,center+velocity);
                }
            }
        }

        static void EnsureMaterials()
        {
            if (armor) return;
            var grain = Resources.Load<Texture2D>(SurfaceFolder + "steel-4k");
            armor = PaintedArmor("Sand armor",new Color32(179,137,95,255),grain);
            armorEdge = PaintedArmor("Sand armor edges",new Color32(194,154,111,255),grain);
            armorPanel = PaintedArmor("Sand armor panels",new Color32(166,123,83,255),grain);
            trim = Surface("Gunmetal",new Color(.34f,.31f,.29f),.64f,.4f,bump:1f,wornSteel:true);
            rubber = Surface("Fuel hose",new Color(.10f,.094f,.084f),.03f,.27f);
            teamPaint = Surface("Team identification paint",Color.white,.22f,.43f);
            // The default white base map is an opaque team mask for these dedicated pieces.
            teamPaint.SetFloat("_TeamMode",3);
            teamPaint.SetFloat("_Accent",1);
            teamPaint.SetFloat("_TeamRef",1);
            teamPaint.SetFloat("_ShadeMin",.95f);
            teamPaint.SetFloat("_ShadeMax",1.15f);
            shadow = Surface("Dark bore",new Color(.055f,.042f,.032f),.15f,.22f);
            bronze = Surface("Copper pipe",new Color(.55f,.29f,.14f),.7f,.44f);
            barrelSteel = Surface("Satin barrel steel",Color.white,.69f,.52f,bump:.12f);
            barrelSteel.SetFloat("_UnitLook",0);
            barrelSteel.SetFloat("_Stylize",0);
            barrelSteel.SetFloat("_UseVertexColor",1);
            ApplyBarrelFinish(barrelSteel);
            var heat = BarrelEmission();
            barrelSteel.SetTexture("_EmissionMap",heat);
            barrelSteel.SetFloat("_EmissionNight",0);
            shadow.SetTexture("_EmissionMap",heat);
            shadow.SetFloat("_EmissionNight",0);
            yellow = Surface("Reservoir indicator",new Color(1f,.52f,.12f),.15f,.44f);
            badge = Surface("Warning red",new Color(.44f,.027f,.017f),.08f,.35f);
            ivory = Surface("Stencil ivory",new Color(.87f,.81f,.70f),.08f,.33f);
        }

        static void ApplyBarrelFinish(Material material)
        {
            const int size = 1024;
            var albedo = new Color32[size*size];
            var surface = new Color32[albedo.Length];
            var random = new System.Random(2719);
            for (int i = 0; i < albedo.Length; i++)
            {
                int grain = random.Next(-9,10);
                albedo[i] = new Color32((byte)(184+grain),(byte)(195+grain),(byte)(211+grain),255);
                surface[i] = new Color32(176,0,0,(byte)(132+grain));
            }
            // Fine tool marks and small warm oxidation specks on the perforated shields.
            for (int mark = 0; mark < 2100; mark++)
            {
                int x = random.Next(size), y = random.Next(size);
                bool tarnish = random.Next(4) == 0;
                bool polished = random.Next(2) == 0;
                int length = tarnish ? random.Next(3,10) : random.Next(5,25);
                int width = tarnish ? random.Next(2,5) : random.Next(1,4);
                int drift = random.Next(-18,19);
                Color32 markColor = tarnish ? new Color32(109,86,67,255) :
                    polished ? new Color32(236,240,246,255) : new Color32(134,148,170,255);
                var markSurface = new Color32(tarnish ? (byte)134 : (byte)179,0,0,polished ? (byte)173 : (byte)103);
                for (int step = 0; step < length && y + step < size; step++)
                for (int lane = 0; lane < width; lane++)
                {
                    int column = (x + drift*step/length + lane + size) % size;
                    int pixel = (y + step)*size + column;
                    albedo[pixel] = markColor;
                    surface[pixel] = markSurface;
                }
            }
            material.SetTexture("_BaseMap",BarrelTexture("Barrel steel grain",size,albedo, false));
            material.SetTexture("_MaskMap",BarrelTexture("Barrel steel finish",size,surface, true));
            material.SetFloat("_UseMaskMap",1);
        }

        static Texture2D BarrelTexture(string name,int size,Color32[] pixels,bool linear)
        {
            var texture = new Texture2D(size,size,TextureFormat.RGBA32,true,linear)
            {
                name = name, wrapModeU = TextureWrapMode.Repeat, wrapModeV = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear, anisoLevel = 4
            };
            texture.SetPixels32(pixels);
            texture.Apply(true,true);
            return texture;
        }

        static Material PaintedArmor(string name, Color sand, Texture2D grain)
        {
            // Balance the neutral 4K steel grain around the Medium Tank's sand paint.
            Color neutral = ((Color)new Color32(126,119,108,255)).linear;
            Color tone = sand.linear;
            var tint = grain ? new Color(tone.r/neutral.r,tone.g/neutral.g,tone.b/neutral.b).gamma : sand;
            var material = Surface(name,tint,.08f,.36f,bump:.9f);
            if (grain) material.SetTexture("_BaseMap",grain);
            material.SetFloat("_UseVertexColor",1);
            return material;
        }

        static Texture2D BarrelEmission()
        {
            const int samples = 128;
            var map = new Texture2D(1,samples,TextureFormat.RGBAHalf,false,true)
            {
                name = "Pyro barrel heat", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
            };
            var pixels = new Color[samples];
            for (int i = 0; i < samples; i++)
            {
                float along = (float)i/(samples-1);
                // Carry the transition across the muzzle band so it survives a distant camera.
                // The rear collar stays steel and only the lip reaches neutral white.
                float rim = Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.89f,1f,along));
                float white = rim*rim;
                pixels[i] = new Color(1.9f*Mathf.Pow(along,3f)+4.5f*white,
                    .27f*Mathf.Pow(along,5f)+5.9f*white,.013f*Mathf.Pow(along,10f)+5.7f*white);
            }
            map.SetPixels(pixels);
            map.Apply(false,true);
            return map;
        }

        static Material Surface(string name, Color color, float metal, float smooth, float bump=0, bool wornSteel=false)
        {
            // Use the same lighting path as the Medium Tank, with emission available in player builds.
            var m = new Material(Shader.Find("OpenZ/TeamLit")) { name = name };
            m.SetColor(BaseColor,color);
            m.SetFloat("_TeamMode",0);
            m.SetFloat("_Degreen",0);
            m.SetFloat("_Metallic",metal);
            m.SetFloat("_Smoothness",smooth);
            m.SetFloat("_Stylize",1);
            m.SetFloat("_Degrime",0);
            m.SetFloat("_AmbientBoost",1.4f);
            m.SetFloat("_NightClass",1);
            m.SetFloat("_UnitLook",1);
            m.SetVector("_UnitRamp",new Vector4(-.2f,.85f,.6f,0));
            m.SetVector("_UnitShade",new Vector4(.7f,.12f,.05f,0));
            m.SetVector("_UnitKick",new Vector4(.74f,.93f,0,.1f));
            if (bump > 0)
            {
                var normal = Resources.Load<Texture2D>(SurfaceFolder + "normal-4k");
                if (normal)
                {
                    m.SetTexture("_BumpMap",normal);
                    m.SetFloat("_BumpScale",bump);
                    m.SetFloat("_UseNormalMap",1);
                }
            }
            if (wornSteel)
            {
                var steel = Resources.Load<Texture2D>(SurfaceFolder + "steel-4k");
                if (steel) m.SetTexture("_BaseMap",steel);
                var surface = Resources.Load<Texture2D>(SurfaceFolder + "surface-4k");
                if (surface)
                {
                    m.SetTexture("_MaskMap",surface);
                    m.SetFloat("_UseMaskMap",1);
                }
            }
            return m;
        }

        static void AddSurfaceUv(Mesh mesh)
        {
            var vertices = mesh.vertices;
            var normals = mesh.normals;
            var uv = new Vector2[vertices.Length];
            var tangent = new Vector4[vertices.Length];
            for (int i = 0; i < uv.Length; i++)
            {
                Vector3 n = normals[i], p = vertices[i];
                Vector3 x = Vector3.Cross(Mathf.Abs(n.y) > .85f ? Vector3.forward : Vector3.up,n).normalized;
                if (x.sqrMagnitude < .1f) x = Vector3.right;
                uv[i] = new Vector2(Vector3.Dot(p,x),Vector3.Dot(p,Vector3.Cross(n,x))) * .72f;
                tangent[i] = new Vector4(x.x,x.y,x.z,1);
            }
            mesh.uv = uv;
            mesh.tangents = tangent;
        }

        void BuildTurret(Transform pivot)
        {
            turret = Node(TurretNode, pivot, Vector3.zero);
            var t = turret;
            Tube("Turret ring", t, V(0,.10f,0), Vector3.up, .20f, .96f, 0, trim);
            Tube("Race ring", t, V(0,.208f,0), Vector3.up, .031f, .92f, 0, armorEdge);
            Box("Faceted turret shell", t, V(0,.40f,.06f), V(1.75f,.68f,1.48f), .14f, armor);
            Box("Turret roof", t, V(0,.80f,.00f), V(1.43f,.13f,1.12f), .05f, armorEdge);
            var hatch = Node(HatchFrameNode, t, V(-.10f,.97f,-.04f));
            Tube("Hatch collar", hatch, V(0,-.07f,0), Vector3.up, .14f, .39f, .32f, trim);
            Tube("Hatch well", hatch, V(0,-.095f,0), Vector3.up, .02f, .325f, 0, shadow);
            var hinge = Node(HatchPrefix + "HatchHinge", t, hatch.localPosition + V(0,.02f,-.40f));
            Tube("Hatch lid", hinge, V(0,.03f,.40f), Vector3.up, .094f, .36f, 0, armorPanel);
            Tube("Hatch hub", hinge, V(0,.084f,.40f), Vector3.up, .047f, .22f, 0, armorEdge);
            Tube("Antenna mount", t, V(.55f,.89f,-.33f), Vector3.up, .14f, .105f, 0, trim);
            Tube("Whip antenna", t, V(.55f,1.28f,-.33f), Vector3.up, .69f, .028f, 0, trim);
            Tube("Antenna owner marker", t, V(.55f,1.48f,-.33f), Vector3.up, .12f, .040f, 0, teamPaint);
            var vent = Node("Turret intake", t, V(0,.76f,.53f));
            vent.localRotation = Quaternion.Euler(28,0,0);
            Box("Intake frame", vent, Vector3.zero, V(.70f,.075f,.32f), .03f, armorEdge);
            Box("Intake recess", vent, V(0,.047f,0), V(.57f,.035f,.23f), .01f, shadow);
            for (int i = -1; i <= 1; i++) Box("Intake louver", vent, V(0,.075f,i*.075f), V(.55f,.032f,.035f), .008f, trim);

            muzzles = new Transform[2];
            pilots = new Transform[2];
            reservoirs = new Transform[2];
            for (int index = 0; index < 2; index++)
            {
                int sign = index == 0 ? -1 : 1;
                float x = sign*.43f;
                Box("Turret side armor", t, V(sign*.79f,.55f,.11f), V(.16f,.41f,.94f), .06f, armorPanel).Rotate(0, 0, -sign*14);
                for (int i = 0; i < 3; i++) Bolt(t, V(sign*.885f,.51f,-.21f+i*.32f), Vector3.right*sign);
                var tank = Node("Rear reservoir", t, V(sign*.47f,.56f,-1.00f));
                reservoirs[index] = tank;
                Box("Armored reservoir", tank, Vector3.zero, V(.80f,.74f,.67f), .093f, armor);
                Box("Reservoir owner band", tank, Vector3.zero, V(.15f,.770f,.700f), .045f, teamPaint);
                Box("Rear owner inspection plate", tank, V(0,0,-.355f), V(.66f,.57f,.078f), .032f, teamPaint);
                for (int i = -1; i <= 1; i += 2)
                for (int j = -1; j <= 1; j += 2)
                    Bolt(tank, V(i*.25f,j*.20f,-.405f), Vector3.back);
                var mark = Node("Hazard stencil", tank, V(0,0,-.406f));
                var diamond = Node("Warning diamond", mark, Vector3.zero);
                diamond.localRotation = Quaternion.Euler(0,0,45);
                Box("Diamond outline", diamond, Vector3.zero, V(.28f,.28f,.012f), .005f, ivory);
                Box("Diamond face", diamond, V(0,0,-.01f), V(.25f,.25f,.012f), .005f, badge);
                FlameStencil(mark);
                Pipe("Reservoir handle", tank, armorEdge, .052f, V(-.24f,.38f,0), V(-.24f,.49f,0), V(-.18f,.55f,0),
                    V(.18f,.55f,0), V(.24f,.49f,0), V(.24f,.38f,0));
                Box("Reservoir indicator", tank, V(.18f,.39f,.17f), V(.20f,.024f,.065f), .010f, yellow);

                Pipe("External hose", t, rubber, .072f, V(sign*.74f,.36f,-.88f), V(sign*.93f,.33f,-.84f),
                    V(sign*1.01f,.23f,-.58f), V(sign*1.02f,.22f,.38f), V(sign*.86f,.25f,.62f), V(sign*.66f,.37f,.70f));
                for (int i = 0; i < 18; i++)
                    Tube("Hose rib", t, V(sign*1.026f,.225f,-.55f+i*.052f), Vector3.forward, .018f, .078f, .064f, trim, 12);
                Tube("Receiver", t, V(x,.48f,.77f), Vector3.forward, .41f, .325f, 0, trim);
                Tube("Rear collar", t, V(x,.48f,.96f), Vector3.forward, .15f, .294f, .159f, barrelSteel, heated:true);
                Tube("Inner barrel", t, V(x,.48f,1.49f), Vector3.forward, 1.15f, .199f, .166f, shadow, 32);
                PerforatedJacket(t, V(x,.48f,1.00f));
                Tube("Muzzle heat band", t, V(x,.48f,2.04f), Vector3.forward, .12f, .235f, .173f, barrelSteel, 36, heated:true);
                Tube("Bright muzzle rim", t, V(x,.48f,2.104f), Vector3.forward, .037f, .241f, .170f, barrelSteel, 36, heated:true);
                Tube("Dark inner rim", t, V(x,.48f,2.083f), Vector3.forward, .061f, .174f, .160f, shadow, 36, heated:true);
                float px = x + sign*.115f;
                Pipe("Pilot tube", t, bronze, .032f, V(px,.322f,2.052f), V(px,.29f,2.18f), V(px,.30f,2.26f),
                    V(px,.352f,2.31f), V(px,.415f,2.322f));
                Tube("Pilot head", t, V(px,.409f,2.322f), Vector3.up, .057f, .043f, .024f, barrelSteel, 16);
                muzzles[index] = Node("Flame socket", t, V(x,.48f,2.132f));
                pilots[index] = Node("Pilot socket", t, V(px,.435f,2.322f));
            }
        }

        void FlameStencil(Transform parent)
        {
            Vector2[] outline = {
                new Vector2(0,.094f), new Vector2(.049f,.024f), new Vector2(.059f,-.022f),
                new Vector2(.033f,-.061f), new Vector2(-.014f,-.073f), new Vector2(-.057f,-.047f),
                new Vector2(-.066f,-.006f), new Vector2(-.041f,.048f), new Vector2(-.033f,.002f)
            };
            var points = new List<Vector3> { V(0,-.021f,-.021f) };
            foreach (var p in outline) points.Add(V(p.x,p.y,-.021f));
            var triangles = new List<int>();
            for (int i = 0; i < outline.Length; i++) triangles.AddRange(new[] { 0, i+1, (i+1)%outline.Length+1 });
            Make("Flame stencil", parent, Vector3.zero, (stencilMesh ??= PersistMesh("FlameStencil",points,triangles)), ivory);
        }

        Mesh jacketMesh;
        Mesh stencilMesh;

        void PerforatedJacket(Transform parent, Vector3 origin)
        {
            if (!jacketMesh) jacketMesh = BuildJacket(origin.z);
            heatedBarrelParts.Add(Make("Perforated heat shield",parent,origin,jacketMesh,barrelSteel).GetComponent<MeshRenderer>());
        }

        static Mesh BuildJacket(float barrelOffset)
        {
            var v = new List<Vector3>(); var tris = new List<int>();
            var normals = new List<Vector3>(); var colors = new List<Color>();
            var uv = new List<Vector2>();
            const int rows = 7, sides = 10, sample = 12;
            const float pitch = .141f, radius = .229f, hole = .0375f;
            float step = 2*Mathf.PI/sides;
            void AddVertex(float angle,float z,float r,Vector3 normal,float shade)
            {
                v.Add(V(Mathf.Cos(angle)*r,Mathf.Sin(angle)*r,z));
                normals.Add(normal);
                uv.Add(new Vector2(angle/(2*Mathf.PI),BarrelHeatV(barrelOffset+z)));
                colors.Add(new Color(shade,shade,shade,1));
            }
            for (int row = 0; row < rows; row++)
            for (int side = 0; side < sides; side++)
            {
                float middle = (side + .5f)*step, z = (row+.5f)*pitch;
                int start = v.Count;
                for (int k = 0; k < sample; k++)
                {
                    float a = k*2*Mathf.PI/sample + Mathf.PI/4;
                    float u = Mathf.Cos(a), w = Mathf.Sin(a);
                    float edge = Mathf.Max(Mathf.Abs(u),Mathf.Abs(w));
                    float outerAngle = middle + u/edge*step*.5f;
                    float lipAngle = middle + u*hole/radius;
                    Vector3 radial = V(Mathf.Cos(lipAngle),Mathf.Sin(lipAngle),0);
                    Vector3 wall = V(u*radial.y,-u*radial.x,-w);
                    AddVertex(outerAngle,z+w/edge*pitch*.5f,radius,V(Mathf.Cos(outerAngle),Mathf.Sin(outerAngle),0),1);
                    AddVertex(lipAngle,z+w*hole,radius,(radial+wall*.35f).normalized,1.14f);
                    AddVertex(lipAngle,z+w*hole,radius-.031f,wall,.36f);
                }
                for (int k = 0; k < sample; k++)
                {
                    int a = start+k*3, b = start+(k+1)%sample*3;
                    Quad(tris,a,b,b+1,a+1);
                    Quad(tris,a+1,b+1,b+2,a+2);
                }
            }
            var mesh = PersistMesh("Perforated jacket",v,tris,normals,projectUv:false);
            mesh.SetUVs(0,uv);
            mesh.SetColors(colors);
            mesh.RecalculateTangents();
            return mesh;
        }

        static float BarrelHeatV(float position) => Mathf.InverseLerp(.89f,2.12f,position);

        static void SetBarrelUv(Mesh mesh, float barrelOffset)
        {
            // All sections sample the same heat ramp along the whole barrel.
            var uv = mesh.uv;
            var vertices = mesh.vertices;
            for (int i = 0; i < uv.Length; i++)
                uv[i] = new Vector2(.5f+Mathf.Atan2(vertices[i].x,vertices[i].y)/(2*Mathf.PI),
                    BarrelHeatV(barrelOffset+vertices[i].z));
            mesh.uv = uv;
            mesh.RecalculateTangents();
        }

        static Vector3 V(float x,float y,float z) => new Vector3(x,y,z);
        static Transform Node(string name,Transform parent,Vector3 position)
        {
            var node = new GameObject(name).transform;
            node.gameObject.layer = parent.gameObject.layer; node.SetParent(parent,false); node.localPosition=position;
            return node;
        }
        static Transform Make(string name,Transform parent,Vector3 position,Mesh mesh,Material material)
        {
            var node = Node(name,parent,position);
            node.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            node.gameObject.AddComponent<MeshRenderer>().sharedMaterial=material;
            return node;
        }
        static void Quad(List<int> tris,int a,int b,int c,int d)
        {
            tris.Add(a); tris.Add(b); tris.Add(c);
            tris.Add(a); tris.Add(c); tris.Add(d);
        }
        static Mesh PersistMesh(string name,List<Vector3> v,List<int> tris,List<Vector3> normals=null,bool projectUv=true)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(v); mesh.SetTriangles(tris,0);
            if (normals==null) mesh.RecalculateNormals(); else mesh.SetNormals(normals);
            if (projectUv) AddSurfaceUv(mesh);
            return mesh;
        }
        Transform Box(string name,Transform parent,Vector3 p,Vector3 size,float bevel,Material m) =>
            Make(name,parent,p,BoxMesh(size,bevel),m);

        static float[] BoxAxis(float outer, float inner, float bevel)
        {
            float wear = Mathf.Min(.45f*inner,.65f*bevel);
            return new[] { -outer,-inner,-inner+wear,inner-wear,inner,outer };
        }

        Mesh BoxMesh(Vector3 size,float bevel)
        {
            // Keep the bevel's inner planes ordered even on thin armor plates.
            bevel = Mathf.Min(bevel, Mathf.Min(size.x, Mathf.Min(size.y,size.z)) * .49f);
            var key = new Vector4(size.x,size.y,size.z,bevel);
            if (boxes.TryGetValue(key,out var cached)) return cached;
            var pts = new List<Vector3>(); var norms = new List<Vector3>(); var tris = new List<int>();
            var colors = new List<Color>();
            var uv = new List<Vector2>();
            var tangents = new List<Vector4>();
            Vector3 outer = size*.5f, inner = outer-Vector3.one*bevel;
            Vector3[] faces = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            float[] edgeLight = { 1.15f,1.34f,.93f,.93f,1.34f,1.15f };
            foreach (Vector3 n in faces)
            {
                Vector3 u = Vector3.Cross(Mathf.Abs(n.y)>.9f?Vector3.forward:Vector3.up,n);
                Vector3 v = Vector3.Cross(n,u);
                float U(Vector3 axis,Vector3 bound) => Vector3.Dot(new Vector3(Mathf.Abs(axis.x),Mathf.Abs(axis.y),Mathf.Abs(axis.z)),bound);
                float[] h=BoxAxis(U(u,outer),U(u,inner),bevel);
                float[] k=BoxAxis(U(v,outer),U(v,inner),bevel);
                int first=pts.Count;
                for (int y=0;y<k.Length;y++)
                for (int x=0;x<h.Length;x++)
                {
                    Vector3 p=n*U(n,outer)+u*h[x]+v*k[y];
                    Vector3 inside=V(Mathf.Clamp(p.x,-inner.x,inner.x),Mathf.Clamp(p.y,-inner.y,inner.y),Mathf.Clamp(p.z,-inner.z,inner.z));
                    Vector3 normal=(p-inside).normalized;
                    Vector3 vertex = inside+normal*bevel;
                    pts.Add(vertex); norms.Add(normal);
                    // Keep a single projection across each plate and its bevels.
                    uv.Add(new Vector2(Vector3.Dot(vertex,u),Vector3.Dot(vertex,v))*.72f);
                    Vector3 tangent = Vector3.ProjectOnPlane(u,normal).normalized;
                    tangents.Add(new Vector4(tangent.x,tangent.y,tangent.z,1));
                    float wear = Mathf.Max(edgeLight[x],edgeLight[y]);
                    colors.Add(new Color(wear,wear,wear,1));
                }
                for (int y=0;y<k.Length-1;y++)
                for (int x=0;x<h.Length-1;x++)
                {
                    int a=first+y*h.Length+x; Quad(tris,a,a+1,a+1+h.Length,a+h.Length);
                }
            }
            var result=PersistMesh("BeveledBox"+boxes.Count,pts,tris,norms,projectUv:false);
            result.SetColors(colors);
            result.SetUVs(0,uv);
            result.SetTangents(tangents);
            boxes.Add(key,result);
            return result;
        }

        readonly Dictionary<(Vector4, float), Mesh> tubes = new();
        Transform Tube(string name,Transform parent,Vector3 p,Vector3 axis,float depth,float outer,float inner,Material m,int sides=16,bool heated=false)
        {
            var key=(new Vector4(depth,outer,inner,sides),heated ? p.z : 0f);
            if (!tubes.TryGetValue(key,out var mesh))
            {
                var pts=new List<Vector3>(); var tris=new List<int>();
                for (int i=0;i<sides;i++)
                {
                    float angle=i*2*Mathf.PI/sides, a=Mathf.Cos(angle), b=Mathf.Sin(angle);
                    pts.Add(V(a*outer,b*outer,-depth*.5f)); pts.Add(V(a*outer,b*outer,depth*.5f));
                    pts.Add(V(a*inner,b*inner,-depth*.5f)); pts.Add(V(a*inner,b*inner,depth*.5f));
                }
                for (int i=0;i<sides;i++)
                {
                    int a=i*4,b=(i+1)%sides*4;
                    Quad(tris,a,b,b+1,a+1);
                    Quad(tris,a+1,b+1,b+3,a+3);
                    Quad(tris,a+2,b+2,b,a);
                    if (inner>0) Quad(tris,a+3,b+3,b+2,a+2);
                }
                mesh=PersistMesh("Tube"+tubes.Count,pts,tris);
                if (heated) SetBarrelUv(mesh,p.z);
                tubes.Add(key,mesh);
            }
            var node=Make(name,parent,p,mesh,m);
            if (heated) heatedBarrelParts.Add(node.GetComponent<MeshRenderer>());
            node.localRotation=Quaternion.FromToRotation(Vector3.forward,axis.normalized);
            return node;
        }
        void Bolt(Transform parent,Vector3 p,Vector3 axis) => Tube("Hex bolt",parent,p,axis,.036f,.038f,0,armorEdge,6);
        void Pipe(string name,Transform parent,Material m,float radius,params Vector3[] points)
        {
            var node=Node(name,parent,Vector3.zero);
            for (int i=0;i<points.Length-1;i++)
            {
                Vector3 segment=points[i+1]-points[i];
                Tube("Pipe segment",node,(points[i]+points[i+1])*.5f,segment,segment.magnitude+radius*.65f,radius,0,m,14);
                if (i>0) Tube("Pipe joint",node,points[i],segment,radius*.55f,radius*1.08f,0,m,14);
            }
        }


    }
}
