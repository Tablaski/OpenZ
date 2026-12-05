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
        readonly List<(MeshRenderer renderer, float position)> hotSections = new();
        MaterialPropertyBlock paint;
        readonly List<Renderer> teamBands = new();
        Team paintedTeam = (Team)(-1);
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int Emission = Shader.PropertyToID("_EmissionColor");
        static Material armor, armorEdge, armorPanel, trim, chrome, teamPaint, rubber, shadow, bronze, yellow, badge, ivory;
        readonly Dictionary<Vector4, Mesh> boxes = new();
        ZObject unit;
        float lastPulse = -100, nextSmoke;
        Vector3 impact;
        Transform pivot;

        public static void Fit(UnitView view, ZObject owner)
        {
            if (owner.Type != ZFlameTank.Type) return;
            Transform pivot = null;
            foreach (var node in view.GetComponentsInChildren<Transform>(true))
                if (node.name == "TankTurretYaw") { pivot = node; break; }
            if (!pivot) return;
            foreach (var renderer in pivot.GetComponentsInChildren<Renderer>(true)) renderer.enabled = false;
            var visual = view.gameObject.AddComponent<OzFlameTankView>();
            visual.paint = new MaterialPropertyBlock();
            visual.unit = owner;
            visual.pivot = pivot;
            EnsureMaterials();
            visual.BuildTurret(pivot);
            visual.AddHullBands(view.transform);
            visual.PaintBands();
            visual.turret.localRotation = Quaternion.Euler(0, 180, 0);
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
                    var band = Box("Pyro Tank team band",space,V(x,bounds.center.y,bounds.center.z + (stripe-.5f)*.38f),
                        V(.032f,bounds.size.y*.67f,.25f),.012f,teamPaint);
                    band.localRotation = Quaternion.Euler(16,0,0);
                    teamBands.Add(band.GetComponent<Renderer>());
                }
            }
        }

        void PaintBands()
        {
            Team team = TeamColors.Shown(unit.Owner);
            if (team == paintedTeam) return;
            paintedTeam = team;
            Color color = TeamColors.OriginalPaint(team);
            foreach (var renderer in teamBands)
            {
                renderer.GetPropertyBlock(paint);
                paint.SetColor(BaseColor,color);
                renderer.SetPropertyBlock(paint);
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
            if (alive) PaintBands();
            var world = alive ? unit.World : null;
            bool firing = world != null && unit.FlameFiringAt(world.Time);
            float temperature = world != null ? (float)unit.FlameHeatAt(world.Time) : 0f;
            if (alive && !firing)
                for (int i=0;i<muzzles.Length;i++) OpenZPyroFire.DragonStop(-unit.Id * 2 - 2 - i);
            if (firing) AimBarrels();

            // TeamPaint uses material-slot blocks, which take precedence over renderer-wide blocks.
            // The hit flash owns this emission channel until it restores the previous color.
            if (!alive || !OpenZDamageStates.I || !OpenZDamageStates.I.IsFlashing(unit.Id))
            {
                float heatGlow = Mathf.Pow(temperature, 1.4f);
                foreach (var (renderer, position) in hotSections)
                {
                    renderer.GetPropertyBlock(paint, 0);
                    float glow = Mathf.Pow(position, 3f) * heatGlow;
                    paint.SetColor(Emission, new Color(5.5f, 1.35f, .085f) * glow);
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

        void HeatRenderer(float position, Transform part) => hotSections.Add((part.GetComponent<MeshRenderer>(),position));

        static void EnsureMaterials()
        {
            if (armor) return;
            armor = Surface("Sand armor",new Color32(179,137,95,255),.08f,.34f,bump:1f);
            armorEdge = Surface("Sand armor edges",new Color32(194,154,111,255),.08f,.34f,bump:1f);
            armorPanel = Surface("Sand armor panels",new Color32(166,123,83,255),.08f,.34f,bump:1f);
            trim = Surface("Gunmetal",new Color(.34f,.31f,.29f),.64f,.4f,bump:1f,wornSteel:true);
            rubber = Surface("Fuel hose",new Color(.10f,.094f,.084f),.03f,.27f);
            teamPaint = Surface("Team identification paint",Color.white,.22f,.43f);
            shadow = Surface("Dark bore",new Color(.055f,.042f,.032f),.15f,.22f);
            bronze = Surface("Copper pipe",new Color(.55f,.29f,.14f),.7f,.44f);
            chrome = Surface("Chrome-plated steel",new Color32(223,226,228,255),.68f,.70f,bump:.20f);
            yellow = Surface("Reservoir indicator",new Color(1f,.52f,.12f),.15f,.44f);
            badge = Surface("Warning red",new Color(.44f,.027f,.017f),.08f,.35f);
            ivory = Surface("Stencil ivory",new Color(.87f,.81f,.70f),.08f,.33f);
        }

        static Material Surface(string name, Color color, float metal, float smooth, float bump=0, bool wornSteel=false)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!shader) shader = Shader.Find("Standard");
            var m = new Material(shader) { name = name, color = color };
            m.SetFloat("_Metallic",metal);
            m.SetFloat("_Smoothness",smooth);
            m.EnableKeyword("_EMISSION");
            m.SetColor(Emission,Color.black);
            const string folder = "OpenZ/FlameTank/flame-tank-";
            if (bump > 0 && Resources.Load<Texture2D>(folder + "normal-4k") is Texture2D normal)
            {
                m.SetTexture("_BumpMap",normal);
                m.SetFloat("_BumpScale",bump);
                m.EnableKeyword("_NORMALMAP");
            }
            if (wornSteel)
            {
                m.mainTexture = Resources.Load<Texture2D>(folder + "steel-4k");
                var surface = Resources.Load<Texture2D>(folder + "surface-4k");
                if (surface)
                {
                    m.SetTexture("_MetallicGlossMap",surface);
                    m.SetFloat("_Smoothness",1);
                    m.EnableKeyword("_METALLICSPECGLOSSMAP");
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
            var marker = Tube("Antenna marker", t, V(.55f,1.48f,-.33f), Vector3.up, .12f, .040f, 0, teamPaint);
            teamBands.Add(marker.GetComponent<Renderer>());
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
                var band = Box("Reservoir armor band", tank, V(0,0,.002f), V(.15f,.744f,.675f), .045f, teamPaint);
                teamBands.Add(band.GetComponent<Renderer>());
                var plate = Box("Rear inspection plate", tank, V(0,0,-.355f), V(.66f,.57f,.078f), .055f, teamPaint);
                teamBands.Add(plate.GetComponent<Renderer>());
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
                Tube("Rear collar", t, V(x,.48f,.96f), Vector3.forward, .15f, .294f, .159f, chrome);
                Tube("Inner barrel", t, V(x,.48f,1.49f), Vector3.forward, 1.15f, .199f, .166f, shadow, 32);
                PerforatedJacket(t, V(x,.48f,1.00f));
                HeatRenderer(1f, Tube("Muzzle heat band", t, V(x,.48f,2.01f), Vector3.forward, .18f, .240f, .173f, chrome, 36));
                HeatRenderer(1f, Tube("Bright muzzle rim", t, V(x,.48f,2.104f), Vector3.forward, .037f, .241f, .170f, chrome, 36));
                Tube("Warm inner bore", t, V(x,.48f,2.083f), Vector3.forward, .061f, .174f, .160f, bronze, 36);
                float px = x + sign*.115f;
                Pipe("Pilot tube", t, bronze, .032f, V(px,.322f,2.052f), V(px,.29f,2.18f), V(px,.30f,2.26f),
                    V(px,.352f,2.31f), V(px,.415f,2.322f));
                Tube("Pilot head", t, V(px,.409f,2.322f), Vector3.up, .057f, .043f, .024f, chrome, 16);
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
            var v = new List<Vector3>(); var tris = new List<int>();
            const int rows = 7, sides = 10, sample = 12;
            const float pitch = .131f, radius = .229f, hole = .0375f;
            float step = 2*Mathf.PI/sides;
            Vector3 P(float a, float z, float r) => V(Mathf.Cos(a)*r, Mathf.Sin(a)*r, z);
            for (int row = 0; row < rows; row++)
            {
            v.Clear(); tris.Clear();
            for (int side = 0; side < sides; side++)
            {
                float middle = (side + .5f)*step, z = (row+.5f)*pitch;
                int start = v.Count;
                for (int k = 0; k < sample; k++)
                {
                    float a = k*2*Mathf.PI/sample + Mathf.PI/4;
                    float u = Mathf.Cos(a), w = Mathf.Sin(a);
                    float edge = Mathf.Max(Mathf.Abs(u),Mathf.Abs(w));
                    v.Add(P(middle + u/edge*step*.5f, z + w/edge*pitch*.5f, radius));
                    v.Add(P(middle + u*hole/radius, z + w*hole, radius));
                    v.Add(P(middle + u*hole/radius, z + w*hole, radius-.031f));
                }
                for (int k = 0; k < sample; k++)
                {
                    int a = start+k*3, b = start+(k+1)%sample*3;
                    Quad(tris,a,b,b+1,a+1);
                    Quad(tris,a+1,b+1,b+2,a+2);
                }
            }
            var jacket = Make("Perforated heat shield", parent, origin, PersistMesh("Perforated jacket",v,tris), chrome).GetComponent<MeshRenderer>(); hotSections.Add((jacket, (row + .7f) / rows));
            }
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
        static Mesh PersistMesh(string name,List<Vector3> v,List<int> tris,List<Vector3> normals=null)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(v); mesh.SetTriangles(tris,0);
            if (normals==null) mesh.RecalculateNormals(); else mesh.SetNormals(normals);
            AddSurfaceUv(mesh);
            return mesh;
        }
        Transform Box(string name,Transform parent,Vector3 p,Vector3 size,float bevel,Material m) =>
            Make(name,parent,p,BoxMesh(size,bevel),m);

        Mesh BoxMesh(Vector3 size,float bevel)
        {
            var key = new Vector4(size.x,size.y,size.z,bevel);
            if (boxes.TryGetValue(key,out var cached)) return cached;
            var pts = new List<Vector3>(); var norms = new List<Vector3>(); var tris = new List<int>();
            Vector3 outer = size*.5f, inner = outer-Vector3.one*bevel;
            Vector3[] faces = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            foreach (Vector3 n in faces)
            {
                Vector3 u = Vector3.Cross(Mathf.Abs(n.y)>.9f?Vector3.forward:Vector3.up,n);
                Vector3 v = Vector3.Cross(n,u);
                float U(Vector3 axis,Vector3 bound) => Vector3.Dot(new Vector3(Mathf.Abs(axis.x),Mathf.Abs(axis.y),Mathf.Abs(axis.z)),bound);
                float[] h={-U(u,outer),-U(u,inner),U(u,inner),U(u,outer)};
                float[] k={-U(v,outer),-U(v,inner),U(v,inner),U(v,outer)};
                int first=pts.Count;
                for (int y=0;y<4;y++)
                for (int x=0;x<4;x++)
                {
                    Vector3 p=n*U(n,outer)+u*h[x]+v*k[y];
                    Vector3 inside=V(Mathf.Clamp(p.x,-inner.x,inner.x),Mathf.Clamp(p.y,-inner.y,inner.y),Mathf.Clamp(p.z,-inner.z,inner.z));
                    Vector3 normal=(p-inside).normalized;
                    pts.Add(inside+normal*bevel); norms.Add(normal);
                }
                for (int y=0;y<3;y++)
                for (int x=0;x<3;x++)
                {
                    int a=first+y*4+x; Quad(tris,a,a+1,a+5,a+4);
                }
            }
            var result=PersistMesh("BeveledBox"+boxes.Count,pts,tris,norms);
            boxes.Add(key,result);
            return result;
        }

        readonly Dictionary<Vector4,Mesh> tubes = new Dictionary<Vector4,Mesh>();
        Transform Tube(string name,Transform parent,Vector3 p,Vector3 axis,float depth,float outer,float inner,Material m,int sides=16)
        {
            var key=new Vector4(depth,outer,inner,sides);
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
                tubes.Add(key,mesh);
            }
            var node=Make(name,parent,p,mesh,m);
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
