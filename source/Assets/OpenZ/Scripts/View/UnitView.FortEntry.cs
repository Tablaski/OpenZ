using OpenZ.Sim;
using UnityEngine;

namespace OpenZ
{
                                                                                  
                                                                                   
    internal readonly struct FortEntryDeck
    {
        readonly Vector3 door, perMetre;
        readonly float scale, gain;
        readonly FactoryView building;
        public bool Active => gain > 0f;

        FortEntryDeck(FactoryView site, Vector3 marker, float lateral)
        {
            building = site;
            handoff = 0;
            var root = site.Building;
            door = root.TransformPoint(marker);
            perMetre = root.forward / Mathf.Max(.001f, root.lossyScale.z);
            scale = root.lossyScale.y;
            gain = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.95f, 3f, lateral));
        }

                                                                                  
                                                                              
                                                                              
                                                                              
        readonly int handoff;
        FortEntryDeck(FortEntryDeck occupied, float lateral)
        {
            building = occupied.building;
            door = occupied.door;
            perMetre = occupied.perMetre;
            scale = occupied.scale;
            gain = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.95f, 3f, lateral));
            handoff = occupied.handoff != 0 ? occupied.handoff : Time.frameCount;
        }

        public FortEntryDeck Next(ZObject actor, Vector3 pos)
        {
            if (Active && building && building.B != null && building.B.Destroyed)
            {
                if (!OpenZNukeStrike.Enabled ||
                    (OpenZNukeStrike.SecondsToImpact < 0f && handoff != 0 && handoff != Time.frameCount))
                    return default;
                Vector3 p = pos - this.door;
                float z = Vector3.Dot(p, perMetre), x = Mathf.Abs(p.x * perMetre.z - p.z * perMetre.x);
                return z < -4f || z > 8.5f || x >= 3f ? default : new FortEntryDeck(this, x);
            }
            if (actor.Waypoints.Count == 0 || actor.Waypoints[0].mode != WpMode.EnterFort)
                return default;
            if (!FactoryViews.I || !FactoryViews.I.stageExits) return default;
            var fort = FactoryViews.I.For(actor.Waypoints[0].refId);
            if (!fort || !fort.Building || !fort.Gate || fort.Gate.Key != "fort" ||
                fort.B == null || !fort.B.CanEnterFort(actor.Owner)) return default;
            var door = fort.Gate.DoorPoint;
            if (door.y <= 0f || door.z <= 0f) return default;
            var offset = fort.Building.InverseTransformPoint(pos) - door;
            if (offset.z < -4f || offset.z > 8.5f || Mathf.Abs(offset.x) >= 3f) return default;
            return new FortEntryDeck(fort, door, Mathf.Abs(offset.x));
        }

        // Fort_Gate.glb, FortBase + gate_hall after Z_fort/Model's transform.
        // Top of the walkable strip in metres, bridging only the recessed seam.
        // The small rounded lead-in keeps the bevel from making a 44 cm step.
        internal static float Profile(float z)
        {
            if (z <= 5.9f) return 1.295f;
            if (z < 6.5f) return 1.295f + (z - 5.9f) * .03f;
            if (z < 7.12f) return 1.313f;
            if (z < 7.45f) return 1.313f - (z - 7.12f) * .12f;
            if (z < 7.6f) return 1.2734f - (z - 7.45f) * .19f;
            return 1.2449f - (z - 7.6f) * .3775f;
        }

        // Additional lift only where the actual support plane enters a rigid
        // boot. This uses the same profile as At without querying the terrain
        // again for every outline point. Negative clearance means free air.
        public float SoleError(Vector3 point) => Mathf.Max(0f,SignedError(point));
        public float SignedError(Vector3 point)
        {
            float depth = 6.353f + (point.x - door.x) * perMetre.x + (point.z - door.z) * perMetre.z;
            if (!Active || depth < 1.75f || depth > 11f) return float.NegativeInfinity;
            float y = door.y + (Profile(depth) - 1.29f) * scale;
            return (y - point.y) * gain;
        }

        public float At(float x, float z, float terrain)
        {
            if (!Active) return terrain;
            float depth = 6.353f + (x - door.x) * perMetre.x + (z - door.z) * perMetre.z;
            float gap = door.y + (Profile(depth) - 1.29f) * scale - terrain;
            if (depth > 9.75f)
            {
                if (depth > 11.6f) return terrain;
                // Continue the slope down to the actual local terrain on either bank.
                if (gap < .065f * scale)
                {
                    float d = Mathf.Max(0f, gap + .065f * scale);
                    gap = d * d / (.26f * scale);
                }
                gap *= 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(11f, 11.6f, depth));
            }
            return terrain + Mathf.Max(0f, gap) * gain;
        }
    }

    public partial class UnitView
    {
        internal FortEntryDeck EntryDeck { get; private set; }

        internal float DeckY(Vector3 p) => EntryDeck.At(p.x, p.z, game.UnitGroundY(p.x, p.z));

        // Use the same contact surface at both axles. Interpolate the support
        // through the actual axle spacing of the Jeep rather than a centred base.
        void EntryAxles(Vector3 p, Vector3 fwd, Vector3 side, ref float hc,
                        ref float hf, ref float hb, ref float hr, ref float hl)
        {
            float ground = hc;
            hc = EntryDeck.At(p.x, p.z, hc);
            if (Obj.Type == OzMech.Type)
            {
                // Legs pitch independently. Keep the walker body level.
                hf = hb = hr = hl = hc;
                return;
            }
            bool jeep = Obj.Type == "jeep";
            float s = Mathf.Abs(transform.lossyScale.x);
            float front = jeep ? 1.0053f * s : 1.5f, rear = jeep ? .6659f * s : 1.5f;
            float width = jeep ? 1.0262f * s : 1.1f;
            if (front < .001f || width < .001f) return;
            float high = DeckY(p + fwd * front), low = DeckY(p - fwd * rear);
            float right = DeckY(p + side * width), left = DeckY(p - side * width);
            if (hc <= ground && Mathf.Max(high, low) <= ground && Mathf.Max(left, right) <= ground) return;
            float rise = (high - low) / (front + rear), roll = (right - left) / (width * 2f);
            float y = Mathf.Max(hc, Mathf.Max(high - front * rise, (right + left) * .5f));
            // An oblique crossing can put a corner on the ramp before the centreline.
            float Support(float a, float b) => DeckY(p + fwd * a + side * b) - a * rise - b * roll;
            y = Mathf.Max(y, Mathf.Max(Support(front, width), Support(front, -width)));
            y = Mathf.Max(y, Mathf.Max(Support(-rear, width), Support(-rear, -width)));
            hc = y;
            hf = y + rise * 1.5f; hb = y - rise * 1.5f;
            hr = y + roll * 1.1f; hl = y - roll * 1.1f;
        }

        // The jeep's model root is not the wheel plane. Work from the live
        // pivots, including steering, local scale and the offset of that root.
        struct EntryWheel
        {
            public Transform pivot;
            public Vector3 centre, axle;
            public float scale;
        }
        EntryWheel[] entryWheels;
        bool EntryWheelFrame()
        {
            if (entryWheels == null)
            {
                entryWheels = new EntryWheel[4];
                var frame = transform.Find("Model/JeepRoot");
                if (!frame && motion) frame = motion.transform.Find("Model/JeepRoot");
                if (!frame) return false;
                entryWheels[0].pivot = frame.Find("Steer_FL");
                entryWheels[1].pivot = frame.Find("Steer_FR");
                entryWheels[2].pivot = frame.Find("Wheel_RL");
                entryWheels[3].pivot = frame.Find("Wheel_RR");
            }
            var inv = Quaternion.Inverse(transform.rotation);
            Vector3 at = transform.position;
            for (int i = 0; i < 4; ++i)
            {
                var h = entryWheels[i].pivot;
                if (!h) return false;
                entryWheels[i].centre = inv * (h.position - at);
                entryWheels[i].axle = inv * h.right;
                entryWheels[i].scale = Mathf.Abs(h.lossyScale.x);
            }
            return true;
        }

        // The hull jolt runs after the broad chassis fit. Seat the live hubs
        // only after that final displacement and preserve the spring animation.
        void EntryTyres()
        {
            float s = Mathf.Abs(transform.lossyScale.x);
            if (s < .01f || !EntryWheelFrame()) return;
            var p = transform.position;
            var fwd = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
            var right = Vector3.Cross(Vector3.up, fwd);
            var heading = transform.rotation;
            Vector3 at = new Vector3(p.x, 0f, p.z);
            bool onDeck = false;
            float Contact(Vector3 point)
            {
                float under = game.UnitGroundY(point.x, point.z);
                float y = EntryDeck.At(point.x, point.z, under);
                if (y > under + .0001f) onDeck = true;
                return y - point.y;
            }
            Quaternion pose = Quaternion.identity;
            for (int pass = 0; pass < 4; pass++)
            {
                Quaternion q = pose * heading;
                float Wheel(int i)
                {
                    EntryWheel wheel = entryWheels[i];
                    Vector3 hub = at + q * wheel.centre, axle = q * wheel.axle;
                    Vector3 down = (axle * axle.y - Vector3.up).normalized * wheel.scale;
                    Vector3 along = Vector3.Cross(axle, Vector3.up).normalized * wheel.scale;
                    float Strip(Vector3 mid, float r, float r1, float r2)
                    {
                        Vector3 a = mid + down * r1, b = mid + down * r2;
                        float high = Contact(mid + down * r);
                        high = Mathf.Max(high, Mathf.Max(Contact(a + along * .154f), Contact(a - along * .154f)));
                        return Mathf.Max(high, Mathf.Max(Contact(b + along * .305f), Contact(b - along * .305f)));
                    }
                    float value = Strip(hub, .686f, .6685f, .6145f);
                    if (pass < 2) return value;
                    var shoulder = axle * (.23f * wheel.scale);
                    value = Mathf.Max(value, Strip(hub + shoulder, .661f, .64282f, .58642f));
                    return Mathf.Max(value, Strip(hub - shoulder, .661f, .64282f, .58642f));
                }
                float fl = Wheel(0), fr = Wheel(1), bl = Wheel(2), br = Wheel(3);
                if (!onDeck) return;
                float up = ((fl + fr) - (bl + br)) / (3.3424f * s);
                float across = ((fr + br) - (fl + bl)) / (4.1048f * s);
                if (pass == 3 || (pass == 2 && Mathf.Max(Mathf.Abs(up), Mathf.Abs(across)) < .0008f))
                {
                    p.y = Mathf.Max(Mathf.Max(fl, fr), Mathf.Max(bl, br));
                    transform.SetPositionAndRotation(p, q);
                    return;
                }
                float Degrees(float v) => Mathf.Asin(Mathf.Clamp(v, -.25f, .25f)) * Mathf.Rad2Deg;
                // The actual left/right assignment can be mirrored by the imported root.
                float sign = Vector3.Dot(q * (entryWheels[1].centre - entryWheels[0].centre), right) < 0f ? -1f : 1f;
                pose = Quaternion.AngleAxis(-Degrees(up), right) *
                       Quaternion.AngleAxis(sign * Degrees(across), fwd) * pose;
            }
        }
    }

    public partial class RobotLegIK
    {
        float StepY(float x, float z)
        {
            float y = game.UnitGroundY(x, z);
            return view is null ? y : view.EntryDeck.At(x, z, y);
        }

        // Prevent the front of a long rigid boot cutting through the crown of the ramp.
        float EntryBoot(Vector3 ankle, Quaternion pose, float scale, float sole, float length, float width)
        {
            Vector3 basePoint = ankle - pose * Vector3.up * (sole * scale);
            Vector3 toe = pose * Vector3.back * scale, side = pose * Vector3.right * (width * scale);
            float gap = 0f;
            void Touch(Vector3 p) { gap = Mathf.Max(gap, StepY(p.x, p.z) - p.y); }
            void Row(float reach)
            {
                var point = basePoint + toe * reach;
                Touch(point); Touch(point + side); Touch(point - side);
            }
            Row(-.18f); Row(.18f); Row(length);
            return Mathf.Min(gap, .18f * scale);
        }
    }

    public sealed partial class OzHeroLegs
    {
        // These boots are skinned to the shin, ankle AND toe. An outline baked
        // in one pose goes stale on the next step. Each point below stores the
        // three weighted bind-frame offsets from the ankle pivot. They were
        // reduced from the shipped HeroSquad meshes against all poses and eight
        // slope directions. No access to mesh vertices or runtime mesh baking.
        readonly struct BootPoint
        {
            readonly Vector3 shin, ankle, toe;
            public BootPoint(float sx,float sy,float sz, float ax,float ay,float az, float tx,float ty,float tz)
            {
                shin = new Vector3(sx,sy,sz);
                ankle = new Vector3(ax,ay,az);
                toe = new Vector3(tx,ty,tz);
            }
            public Vector3 Offset(Quaternion s, Quaternion a, Quaternion t) => s * shin + a * ankle + t * toe;
        }

        // Local metres in each bone before the character scale is applied.
        static class EntrySoles
        {
            internal static readonly BootPoint[] AlanL = {
                new BootPoint(0f,0f,0f,  -0.004249f,0.202889f,-0.005521f,  0.014012f,0.103535f,-0.054226f),
                new BootPoint(0.019201f,0.041774f,0.018492f,  0.164308f,0.053014f,0.139695f,  0f,0f,0f),
                new BootPoint(-0.010729f,0.034075f,0.015171f,  0.034664f,0.08629f,0.203473f,  0.000079f,-0.00022f,-0.000059f),
                new BootPoint(0f,0f,0f,  0.133935f,0.226247f,-0.058089f,  -0.024203f,0.002417f,-0.009278f),
                new BootPoint(0f,0f,0f,  0.086885f,0.255888f,-0.082559f,  -0.03448f,0.020742f,-0.014674f),
                new BootPoint(0f,0f,0f,  -0.029887f,0.241378f,0.029679f,  0.016828f,0.008604f,-0.016664f),
                new BootPoint(0f,0f,0f,  0.161842f,0.20985f,-0.047318f,  -0.01254f,-0.001096f,-0.004463f),
                new BootPoint(0f,0f,0f,  -0.01269f,0.204093f,0.10715f,  0.002481f,-0.00216f,-0.002157f),
                new BootPoint(-0.012238f,0.030226f,0.005616f,  0.011471f,0.120933f,0.167712f,  0.000153f,-0.000296f,-0.000108f),
                new BootPoint(0.020913f,0.038609f,0.007142f,  0.165119f,0.080344f,0.096159f,  0f,0f,0f),
            };
            internal static readonly BootPoint[] AlanR = {
                new BootPoint(-0.013986f,0.041204f,0.019012f,  -0.171363f,0.056551f,0.128693f,  0f,0f,0f),
                new BootPoint(0f,0f,0f,  0.00557f,0.208311f,-0.005308f,  -0.008462f,0.107368f,-0.052309f),
                new BootPoint(0.014179f,0.031537f,0.014963f,  -0.047365f,0.100844f,0.211999f,  -0.000399f,-0.000662f,-0.000187f),
                new BootPoint(0f,0f,0f,  -0.147172f,0.208582f,-0.061419f,  0.011391f,-0.002583f,-0.00469f),
                new BootPoint(0f,0f,0f,  -0.070359f,0.249955f,-0.086826f,  0.039549f,0.017878f,-0.016817f),
                new BootPoint(0f,0f,0f,  0.031257f,0.257848f,0.039406f,  -0.013651f,0.008441f,-0.012864f),
                new BootPoint(0.014096f,0.027036f,0.005266f,  -0.023759f,0.139107f,0.174499f,  -0.00056f,-0.000701f,-0.000293f),
                new BootPoint(0f,0f,0f,  0.005218f,0.208441f,-0.004704f,  -0.009804f,0.104234f,-0.055755f),
                new BootPoint(0.010709f,0.031919f,0.014683f,  -0.066385f,0.097337f,0.200622f,  -0.000308f,-0.00065f,-0.000186f),
            };
            internal static readonly BootPoint[] BradL = {
                new BootPoint(0f,0f,0f,  -0.031411f,0.648576f,-0.068052f,  0f,0f,0f),
                new BootPoint(0f,0f,0f,  0.30581f,-0.058281f,0.066484f,  0f,0f,0f),
                new BootPoint(0f,0f,0f,  0.160129f,0.567697f,-0.284375f,  0f,0f,0f),
                new BootPoint(0f,0f,0f,  0.135671f,0.006011f,0.256017f,  0f,0f,0f),
                new BootPoint(0f,0f,0f,  0.305126f,0.047927f,-0.038103f,  0f,0f,0f),
                new BootPoint(0f,0f,0f,  0.050307f,0.221184f,0.181973f,  0f,0f,0f),
                new BootPoint(0f,0f,0f,  0.322416f,-0.060081f,0.03454f,  0f,0f,0f),
                new BootPoint(0f,0f,0f,  0.130395f,0.595177f,-0.258743f,  0f,0f,0f),
                new BootPoint(0f,0f,0f,  -0.008795f,0.647458f,-0.101477f,  0f,0f,0f),
                new BootPoint(0f,0f,0f,  0.141367f,0.590624f,-0.277177f,  0f,0f,0f),
                new BootPoint(0f,0f,0f,  -0.024525f,0.579926f,-0.020286f,  0f,0f,0f),
            };
            internal static readonly BootPoint[] BradR = {
                new BootPoint(0f,0f,0f, -.1118999f,.5759353f,-.2677745f, 0f,0f,0f),
                new BootPoint(0f,0f,0f,  -0.309643f,-0.063531f,0.072126f,  0f,0f,0f),
                new BootPoint(0f,0f,0f,  0.01656f,0.634942f,-0.103895f,  0f,0f,0f),
                new BootPoint(0f,0f,0f,  -0.15244f,0.008868f,0.269735f,  0f,0f,0f),
                new BootPoint(0f,0f,0f,  -0.139899f,0.547367f,-0.29416f,  0f,0f,0f),
                new BootPoint(0f,0f,0f,  0.036895f,0.637489f,-0.069112f,  0f,0f,0f),
                new BootPoint(0f,0f,0f,  -0.301814f,0.038199f,-0.036544f,  0f,0f,0f),
                new BootPoint(0f,0f,0f,  -0.061992f,0.220855f,0.192599f,  0f,0f,0f),
                new BootPoint(0f,0f,0f,  -0.324083f,-0.066689f,0.039248f,  0f,0f,0f),
                new BootPoint(0f,0f,0f,  -0.121624f,0.5706f,-0.286693f,  0f,0f,0f),
            };
            internal static readonly BootPoint[] EvilZodL = {
                // Inboard sole at the change of slope, sampled on the turning foot.
                new BootPoint(-.0120288f,.0169281f,-.0137963f, -.1288356f,.2396971f,.0189799f, .0189398f,.003316f,-.0076624f),
                // Inside ankle at the changing deck pitch during the capture turn.
                new BootPoint(.0841381f,.144825f,.075828f,  .0307403f,.0203307f,.1058101f,  0f,0f,0f),
                new BootPoint(0f,0f,0f,  0.016296f,0.253555f,-0.01235f,  -0.025401f,0.054286f,-0.035345f),
                new BootPoint(0.031468f,0.180525f,0.199664f,  -0.010092f,-0.018648f,0.12361f,  0f,0f,0f),
                new BootPoint(-0.035514f,0.059537f,-0.011926f,  -0.122209f,0.137339f,0.087749f,  0.003173f,-0.001876f,-0.001226f),
                new BootPoint(0.153278f,0.153152f,0.144531f,  0.051734f,-0.006755f,0.112618f,  0f,0f,0f),
                new BootPoint(0f,0f,0f,  -0.128112f,0.275051f,-0.002525f,  0.029245f,0.011845f,-0.01192f),
                new BootPoint(0.046114f,0.068666f,-0.013707f,  0.070257f,0.107026f,0.102823f,  -0.000548f,-0.000805f,-0.000354f),
                new BootPoint(-0.02958f,0.170056f,0.117026f,  -0.039351f,0.009408f,0.110075f,  0f,0f,0f),
                new BootPoint(0f,0f,0f,  -0.100821f,0.282959f,-0.039465f,  0.040389f,0.034283f,-0.013186f),
                new BootPoint(0f,0f,0f,  0.000837f,0.219478f,-0.00676f,  -0.013891f,0.129039f,-0.040706f),
                new BootPoint(-0.002741f,0.181741f,0.194593f,  -0.025834f,-0.016844f,0.12142f,  0f,0f,0f),
                new BootPoint(0.112655f,0.166696f,0.179188f,  0.02898f,-0.015181f,0.120735f,  0f,0f,0f),
                new BootPoint(0.022386f,0.038787f,-0.024513f,  0.072961f,0.172984f,0.072389f,  -0.001573f,-0.00113f,-0.001122f),
                new BootPoint(0.101695f,0.124889f,0.026646f,  0.055193f,0.042394f,0.09454f,  0f,0f,0f),
                new BootPoint(-0.033677f,0.085276f,0.013467f,  -0.088651f,0.081626f,0.122326f,  0.001227f,-0.001655f,-0.000576f),
                new BootPoint(-0.02879f,0.043925f,-0.020248f,  -0.128226f,0.178194f,0.058931f,  0.006738f,-0.001707f,-0.002627f),
                new BootPoint(0.136533f,0.161378f,0.16624f,  0.041277f,-0.012112f,0.118233f,  0f,0f,0f),
                new BootPoint(-0.036201f,0.157513f,0.075407f,  -0.045327f,0.026758f,0.10383f,  0f,0f,0f),
                new BootPoint(0.005052f,0.010325f,-0.008914f,  0.072018f,0.230603f,0.053979f,  -0.004057f,-0.001126f,-0.003327f),
                new BootPoint(0.023696f,0.075574f,-0.010114f,  0.023621f,0.106058f,0.105039f,  -0.000153f,-0.000711f,-0.000336f),
                new BootPoint(0.121654f,0.135729f,0.057436f,  0.05479f,0.025371f,0.098139f,  0f,0f,0f),
                new BootPoint(-0.021923f,0.089798f,0.006263f,  -0.060575f,0.087564f,0.112558f,  0.000657f,-0.001145f,-0.000459f),
                new BootPoint(-0.013125f,0.180528f,0.169299f,  -0.029995f,-0.008266f,0.116132f,  0f,0f,0f),
            };
            internal static readonly BootPoint[] EvilZodR = {
                new BootPoint(-0.042933f,0.193003f,0.284461f,  -0.035577f,-0.013278f,0.07365f,  0f,0f,0f),
                new BootPoint(0f,0f,0f,  0.02898f,0.243088f,-0.005309f,  -0.014996f,0.06186f,-0.02644f),
                new BootPoint(-0.035076f,0.060458f,-0.031693f,  -0.110764f,0.121328f,-0.003455f,  0.001384f,-0.001323f,-0.000776f),
                new BootPoint(0.047853f,0.079947f,-0.005921f,  0.021378f,0.128135f,0.097994f,  -0.002364f,-0.000831f,-0.001022f),
                new BootPoint(-0.178239f,0.171874f,0.227584f,  -0.060888f,-0.01548f,0.049049f,  0f,0f,0f),
                new BootPoint(0f,0f,0f,  -0.09091f,0.248f,-0.061977f,  0.011806f,0.001167f,-0.0061f),
                new BootPoint(0.010269f,0.195668f,0.270702f,  -0.024387f,-0.007879f,0.077552f,  0f,0f,0f),
                new BootPoint(0f,0f,0f,  0.040304f,0.256579f,0.031087f,  -0.020732f,0.022184f,-0.019308f),
                new BootPoint(0f,0f,0f,  -0.048514f,0.262997f,-0.080311f,  0.019073f,0.010866f,-0.007921f),
                new BootPoint(0.039927f,0.183135f,0.169177f,  -0.01691f,0.00955f,0.073663f,  0f,0f,0f),
                new BootPoint(-0.058876f,0.09112f,-0.012076f,  -0.101935f,0.069968f,0.025681f,  0.00035f,-0.000726f,-0.000254f),
                new BootPoint(-0.132153f,0.182159f,0.263535f,  -0.052297f,-0.016524f,0.059869f,  0f,0f,0f),
                new BootPoint(0.048189f,0.121399f,0.047261f,  -0.008223f,0.057601f,0.100453f,  -0.00061f,-0.000616f,-0.000218f),
                new BootPoint(0.042674f,0.071201f,-0.012295f,  0.024194f,0.145233f,0.092271f,  -0.003242f,-0.000776f,-0.001577f),
                new BootPoint(-0.008864f,0.022028f,-0.018864f,  -0.106262f,0.197772f,-0.034443f,  0.004848f,-0.001478f,-0.002732f),
                new BootPoint(-0.150154f,0.159789f,0.122692f,  -0.060105f,0.000201f,0.036725f,  0f,0f,0f),
                new BootPoint(0.051269f,0.098568f,0.011908f,  0.00756f,0.095093f,0.101801f,  -0.001268f,-0.000802f,-0.000504f),
                new BootPoint(0f,0f,0f,  0.033177f,0.250629f,0.007334f,  -0.0198f,0.043052f,-0.02559f),
            };
        }

        BootPoint[] EntryFoot(int index)
        {
            bool left = index == 1;
            switch (data.J.hero)
            {
                case "alan": return left ? EntrySoles.AlanL : EntrySoles.AlanR;
                case "brad": return left ? EntrySoles.BradL : EntrySoles.BradR;
                case "evilzod": return left ? EntrySoles.EvilZodL : EntrySoles.EvilZodR;
                default: return null;
            }
        }

        float entryRelief;
        float BootError(int i, Vector3 centre, Quaternion shin, Quaternion ankle, Quaternion toe, float scale)
        {
            var sole = EntryFoot(i);
            if (sole == null) return 0f;
            // Hero_Brad's sole points are in FBX coordinates, before its importer scale.
            if (data.J.hero == "brad") scale *= 1.0142411f;
            float error = -.34f;
            var deck = view.EntryDeck;
            foreach (var point in sole)
            {
                Vector3 p = centre + point.Offset(shin,ankle,toe) * scale;
                error = Mathf.Max(error, deck.SignedError(p));
            }
            return Mathf.Min(error, .34f);
        }

        void EntryBoots170(Vector3 root,float scale)
        {
            EntryStepAt(1,root,scale);
            EntryStepAt(5,root,scale);
            // Only account for actual residuals after the two leg solves.
            float Error(int i) => BootError(i, bones[i+2].position, bones[i+1].rotation, bones[i+2].rotation, bones[i+3].rotation, scale);
            float dy = Mathf.Max(0f,Mathf.Max(Error(1),Error(5)));
            entryRelief = Mathf.Max(dy, entryRelief - Time.deltaTime * 1.45f);
            if (entryRelief > .0001f) hips.position += Vector3.up * entryRelief;
        }

        // Keep the gait's animated lift, foot pitch and knee pole. Recheck
        // the toe after bending the shin, retaining the best of up to 3 passes.
        void EntryStepAt(int i, Vector3 root, float scale)
        {
            Transform a = bones[i], b = bones[i + 1], foot = bones[i + 2], toe = bones[i + 3];
            Vector3 h = a.position, k = b.position, p = foot.position;
            float rise = view.DeckY(p) - view.DeckY(root);
            var u = Vector3.right * (.18f * scale);
            var v = Vector3.forward * (.18f * scale);
            var normal = new Vector3(view.DeckY(p - u) - view.DeckY(p + u), 2f * u.x,
                                     view.DeckY(p - v) - view.DeckY(p + v));
            var pitch = Quaternion.FromToRotation(Vector3.up, normal.normalized);
            var plate = pitch * foot.rotation;
            var tip = pitch * toe.rotation;
            var shank = b.rotation;
            float extra = Mathf.Max(0f,BootError(i,p+Vector3.up*rise,shank,plate,tip,scale));
            if (Mathf.Abs(rise+extra) < .0001f && normal.x*normal.x+normal.z*normal.z < .000001f) return;
            Vector3 thigh = k - h, shin = p - k;
            float l = thigh.magnitude, r = shin.magnitude;
            if (l < .001f || r < .001f) return;
            Vector3 hinge = Vector3.ProjectOnPlane(thigh, (p - h).normalized);
            if (hinge.sqrMagnitude < .00001f) hinge = -view.transform.forward;
            var upper = Quaternion.identity;
            var lower = Quaternion.identity;
            float best = float.PositiveInfinity;
            for (int pass = 0; pass < 3; pass++)
            {
                var reach = p + Vector3.up * (rise + extra) - h;
                if (reach.sqrMagnitude < 1e-6f) return;
                float d = Mathf.Clamp(reach.magnitude, Mathf.Abs(l-r)+.0001f, l+r-.0001f);
                Vector3 axis = reach.normalized, pole = Vector3.ProjectOnPlane(hinge, axis).normalized;
                float along = (l*l-r*r+d*d) / (2f*d);
                var knee = axis*along + pole*Mathf.Sqrt(Mathf.Max(0f, l*l-along*along));
                var turn = Quaternion.FromToRotation(thigh,knee);
                var bent = Quaternion.FromToRotation(turn*shin,axis*d-knee) * turn * shank;
                float error = BootError(i,h+axis*d,bent,plate,tip,scale);
                float next = Mathf.Clamp(extra+error,0f,.34f);
                float miss = Mathf.Abs(next-extra);
                if (miss >= best) break;
                upper = turn;
                lower = bent;
                best = miss;
                if (miss < .0025f) break;
                extra = next;
            }
            a.rotation = upper * a.rotation;
            b.rotation = lower;
            foot.rotation = plate;
        }
    }

    public partial class MechWalk
    {
        // Cache the real contact vertices in foot-local space. The regular
        // toe outline samples are for ground tracking. Here both the edge
        // and the underside can meet the convex entrance as the plate turns.
        struct EntryFoot
        {
            public Transform part;
            public Vector3[] points;
        }
        EntryFoot[] entryFeet;
        void EntryMesh()
        {
            // No persistent footprint on ordinary map mechs. Bind once when
            // this unit first reaches an enemy door and retain the local soles.
            entryFeet = new EntryFoot[2];
            foreach (var filter in GetComponentsInChildren<MeshFilter>(true))
            {
                string key = filter.name;
                if (key != "Mech_footL" && key != "Mech_footR") continue;
                var mesh = filter.sharedMesh;
                if (!mesh || !mesh.isReadable) continue;
                int index = legs[0].left == (key == "Mech_footL") ? 0 : 1;
                entryFeet[index] = new EntryFoot { part = filter.transform, points = mesh.vertices };
            }
        }

        float EntryPlateGap(Leg l)
        {
            int index=Ix(l);
            if (entryFeet == null) EntryMesh();
            if (!entryFeet[index].part) return 0f;
            var foot = entryFeet[index];
            var deck = view.EntryDeck;
            var tr = foot.part.localToWorldMatrix;
            float dy=0f;
            foreach (var p in foot.points)
                dy = Mathf.Max(dy, deck.SoleError(tr.MultiplyPoint3x4(p)));
            return dy;
        }

        void EntryPlate170(Leg l,float bodyYaw)
        {
            if (!view || !view.EntryDeck.Active) return;
            Vector3 goal=l.foot;
            for (int pass=0; pass<3; pass++)
            {
                float dy = EntryPlateGap(l);
                if (dy < .001f) break;
                l.foot.y += Mathf.Min(.23f, dy + .002f);
                Solve(l,bodyYaw);
            }
            l.foot=goal;
        }

        // If a leg is at the reach limit, keep the linked pelvis and both
        // feet together. This frame's displacement is rebuilt, not accumulated.
        void EntryPelvis170()
        {
            if (!view || !view.EntryDeck.Active || !pelvis || legs.Length < 2) return;
            float correction = 0f;
            foreach (var l in legs) correction = Mathf.Max(correction,EntryPlateGap(l));
            if (correction > .001f) pelvis.position += Vector3.up * Mathf.Min(.24f,correction);
        }

        float StepY(ZGame g, float x, float z)
        {
            float y = g.GroundY(x, z);
            return view is null ? y : view.EntryDeck.At(x, z, y);
        }
    }
}
