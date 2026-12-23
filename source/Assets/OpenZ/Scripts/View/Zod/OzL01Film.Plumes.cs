using UnityEngine;
using UnityEngine.Rendering;

namespace OpenZ
{
    public sealed partial class OzL01Film
    {
        OzPlayableShuttle filmGear;
        FilmJet[] filmJets;
        Material plumeSkin;
        OzShuttleLights filmLamps;
        Renderer turbineGlass;
        MaterialPropertyBlock turbineLight;
        static readonly int TurbineEmission = Shader.PropertyToID("_EmissionMapColor");
        static readonly int TurbineGlass = Shader.PropertyToID("_BaseColor");
        static readonly int BurnId = Shader.PropertyToID("_Burn");

        // One independent rotating nacelle at each of the two measured lift outlets.
        // The small volume contains no screen-aligned sprites or world-space particles.
        sealed class FilmJet
        {
            public Transform gimbal, volume;
            public MeshRenderer renderer;
            public Light spill, housing;
            public Renderer iris, halo;
            public readonly MaterialPropertyBlock radiance = new MaterialPropertyBlock();
            public MaterialPropertyBlock block = new MaterialPropertyBlock();
        }

        void FitFilmJets()
        {
            if (filmJets != null) return;
            jets?.Out();
            if (exhaust) exhaust.enabled = false;
            filmLamps = ship.GetComponent<OzShuttleLights>();
            // Both recessed faces are one distinct renderer on the film instance.
            // Keep the original emission map, normals and concentric metal rims. Only
            // this renderer leaves the gameplay lamp clock during the cinematic.
            if (filmLamps && filmLamps.engineGlow)
            {
                turbineGlass = filmLamps.engineGlow;
                turbineLight = new MaterialPropertyBlock();
                filmLamps.engineGlow = null;
            }
            filmGear = OzPlayableShuttle.StageRig(ship.gameObject);
            if (!filmGear || !filmGear.StageLegsReady)
                throw new System.InvalidOperationException("The L01 shuttle did not fit its folding gear.");
            var sh = Need<Shader>("OpenZ/Shaders/OzFilmPlume");
            if (!sh.isSupported) throw new System.InvalidOperationException("Unsupported L01 plume shader");
            plumeSkin = new Material(sh) { hideFlags = HideFlags.DontSave };
            filmJets = new FilmJet[2];
            for (int i = 0; i < 2; ++i)
            {
                var j = filmJets[i] = new FilmJet();
                var glow = i == 0 ? ramp.NozzleGlowL : ramp.NozzleGlowR;
                Vector3 mouth = i == 0 ? ramp.NozzleL : ramp.NozzleR;
                var nozzle = glow.transform.parent.Find(i == 0 ? "SH_LiftNozzle_L" : "SH_LiftNozzle_R");
                if (!nozzle) throw new System.InvalidOperationException("Missing L01 lift nozzle");
                j.gimbal = new GameObject("Thrust vector").transform;
                j.gimbal.SetParent(ship, false);
                j.gimbal.localPosition = mouth + Vector3.up * .39f;
                nozzle.SetParent(j.gimbal, true);
                glow.transform.SetParent(j.gimbal, true);
                var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cube.name = "Jet column";
                cube.GetComponent<Collider>().enabled = false;
                cube.layer = ship.gameObject.layer;
                j.volume = cube.transform;
                j.volume.SetParent(j.gimbal, false);
                j.volume.localRotation = Quaternion.Euler(90f, 0f, 0f);
                j.renderer = cube.GetComponent<MeshRenderer>();
                j.renderer.sharedMaterial = plumeSkin;
                j.renderer.shadowCastingMode = ShadowCastingMode.Off;
                j.renderer.receiveShadows = false;
                j.renderer.allowOcclusionWhenDynamic = false;
                j.renderer.lightProbeUsage = LightProbeUsage.Off;
                j.renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
                j.renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
                j.spill = new GameObject("Valve light").AddComponent<Light>();
                j.spill.transform.SetParent(j.gimbal, false);
                j.spill.transform.localPosition = Vector3.down * .81f;
                j.spill.type = LightType.Point;
                j.spill.shadows = LightShadows.None;
                j.spill.range = 4.7f;
                j.spill.color = new Color(1f, .52f, .21f);
                if (turbineGlass)
                {
                    // Local engine-axis centres from SH_EngineGlow. The light stays
                    // in the fixed housing as the separate lift valve vectors.
                    j.housing = FlightLight("Nacelle rim", new Color(.075f,.44f,1f));
                    j.housing.transform.SetParent(ship,false);
                    j.housing.transform.localPosition = new Vector3(i == 0 ? -3.48f : 3.48f,3.448f,.06f);
                    j.housing.range = 1.53f;
                    // Align the hot centre with the actual base of the recess. The
                    // metal barrel occludes this lens naturally at grazing angles.
                    float side = i == 0 ? -1f : 1f;
                    Vector3 axis = ship.InverseTransformPoint(turbineGlass.transform.TransformPoint(turbineGlass.localBounds.center));
                    axis.x = 2.54f*side;
                    var iris = NightMeshes.Part("Induction core",ship,NightMeshes.Disc(),NightMeshes.Lens(),false,
                        axis,Quaternion.Euler(0,90f*side,0),new Vector3(.488f,.298f,1f));
                    axis.x = 3.04f*side;
                    var halo = NightMeshes.Part("Lens scatter",ship,NightMeshes.Quad(),NightMeshes.Halo(),false,
                        axis,Quaternion.identity,Vector3.one*1.94f);
                    iris.layer = halo.layer = ship.gameObject.layer;
                    j.iris = iris.GetComponent<MeshRenderer>();
                    j.halo = halo.GetComponent<MeshRenderer>();
                    j.iris.motionVectorGenerationMode = j.halo.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
                }
            }
        }

        // Fold, leg extension and vector angle are local to the film copy. The original
        // live ship and every shared game jet, material, light and physics rule stay intact.
        void PoseFilmJets(float t, float fold, float stroke, float tilt, float power)
        {
            if (filmJets == null) FitFilmJets();
            filmGear.StageLegs(fold, stroke, stroke, stroke, stroke);
            if (filmLamps) filmLamps.groundGlowScale = 1f - power;
            if (turbineGlass)
            {
                // Linear HDR on the original textured glass. The saturated centre
                // remains above the daylight bloom threshold even at idle.
                float ripple = OzMotion.Reduced ? 1f : 1f + .047f*Mathf.Sin(3.64f*t) + .016f*Mathf.Sin(8.17f*t);
                float drive = Mathf.Lerp(.68f,1f,power)*ripple;
                turbineGlass.GetPropertyBlock(turbineLight,0);
                turbineLight.SetVector(TurbineGlass,new Vector4(.047f,.24f,.68f,1f));
                turbineLight.SetVector(TurbineEmission,new Vector4(.014f*drive,.52f*drive,8.95f*drive,1f));
                turbineGlass.SetPropertyBlock(turbineLight,0);
                for (int i=0;i<filmJets.Length;i++)
                {
                    var j = filmJets[i];
                    j.housing.intensity = .95f*drive;
                    var light = j.radiance;
                    light.SetFloat("_Falloff",4.35f);
                    light.SetVector(NightMeshes.ColorId,new Vector4(.88f,1.96f,3.3f,1f)*drive);
                    j.iris.SetPropertyBlock(light);
                    // Use the existing depth-faded optical scatter only while
                    // looking into this intake. No glow through the hull.
                    Vector3 eye = lens ? (lens.transform.position-j.halo.transform.position).normalized : Vector3.zero;
                    float facing = Vector3.Dot(eye,ship.right)*(i==0 ? -1f : 1f);
                    float scatter = Ease(.04f,.72f,facing)*drive;
                    j.halo.enabled = scatter>.0001f;
                    if (!j.halo.enabled) continue;
                    light.SetFloat("_Falloff",2.84f);
                    light.SetFloat("_Core",.24f);
                    light.SetFloat("_ZPull",.67f);
                    light.SetFloat("_DepthFade",.43f);
                    light.SetVector(NightMeshes.ColorId,new Vector4(.011f,.175f,1.46f,1f)*scatter);
                    j.halo.SetPropertyBlock(light);
                }
            }
            for (int i = 0; i < 2; ++i)
            {
                var j = filmJets[i];
                Vector3 mouth = i == 0 ? ramp.NozzleL : ramp.NozzleR;
                j.gimbal.localPosition = mouth + Vector3.up * .39f + Vector3.back * (.32f * Ease(5f, 74f, tilt));
                j.gimbal.localRotation = Quaternion.Euler(tilt, 0f, 0f);
                bool on = power > .001f;
                j.renderer.enabled = on;
                j.spill.enabled = on;
                if (!on) continue;
                float phase = t * 9.6f + 2.67f * i;
                float ripple = 1f + .029f * Mathf.Sin(phase) + .019f * Mathf.Sin(phase * 2.3f);
                float wanted = (.28f + (2.59f + .95f * tilt / 80f) * power) * ripple;
                Vector3 origin = j.gimbal.TransformPoint(Vector3.down * .35f);
                float floor = tilt > 32f ? wanted : Mathf.Max(.12f, origin.y - Ground(origin) - .07f);
                float length = Mathf.Min(wanted, floor);
                j.volume.localPosition = Vector3.down * (.35f + .5f * length);
                j.volume.localScale = new Vector3(1.34f, 1.34f, length);
                j.block.SetVector(BurnId, new Vector4(power, t, i * 2.31f, length));
                j.renderer.SetPropertyBlock(j.block);
                j.spill.intensity = power * ripple * (2.6f + 2f * Ease(35f, 77f, tilt));
            }
        }
    }
}
