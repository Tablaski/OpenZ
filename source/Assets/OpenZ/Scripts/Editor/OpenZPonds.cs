using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace OpenZ.EditorTools
{
                                                                                       
                                                                                
    public static class OpenZPonds
    {
        const string Base = "Assets/OpenZ/";
        const string Generated = Base + "Models/Generated/";
        const string MaterialDir = Base + "Materials/Env/WaterV4/";
        const string Template = Base + "Materials/Env/M_Water.mat";
        const string WetTemplate = MaterialDir + "M_Water_L02_v4_Wet.mat";
        static void Check(bool good, string note)
        {
            if (!good) throw new InvalidDataException("Desert water: " + note);
        }

        public static string RebuildOpenLevel() => Open(true);
        public static string ValidateOpenLevel() => Open(false);
        static string Open(bool rebuild)
        {
            var scene = SceneManager.GetActiveScene();
            string level = scene.name == "L03_DeathValley" ? "L03" : scene.name == "L04_DesertIslands" ? "L04" : "L01";
            Check(scene.path == Base + "Scenes/" + (level == "L01" ? "L01_VirginSoldiers" : scene.name) + ".unity" && SceneManager.sceneCount == 1 &&
                !EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling && (!rebuild || !scene.isDirty),
                "open just L01, L03 or L04, stop play and save any edits first");
            var roots = scene.GetRootGameObjects();
            Check(roots.Single(o => o.name == "ZGame").GetComponent<ZGame>().level == level, "game level");
            string message = Build(roots.Single(o => o.name == "Environment"), !rebuild, level);
            if (rebuild)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                Check(EditorSceneManager.SaveScene(scene), "could not save scene");
            }
            return message;
        }

        internal static string Build(GameObject environment, bool validateOnly = false, string level = "L01")
        {
            Check(level == "L01" || OzDesert.IsNew(level), "level");
            string Surface = MaterialDir + "M_Water_" + level + "_v4.mat", BandMat = MaterialDir + "M_Water_" + level + "_v4_Wet.mat";
            string Bed = Generated + level + "_WaterBed.asset", Flow = Generated + level + "_WaterFlow.asset";
            string Band = level + "_ShoreWetBand", Proxy = Generated + Band + ".asset";
            string Source = Base + "Models/Environment/" + level + "_environment.fbx", Fields = Base + "Scripts/Editor/" + level + "_PondData.bytes";
            int W = level == "L03" ? 800 : level == "L04" ? 880 : 704;
            int H = level == "L03" ? 976 : level == "L04" ? 1072 : 880;
            int cells = level == "L03" ? 6386 : level == "L04" ? 7575 : 1836;
            var Rect = new Vector4(-24f,24f-H*.25f,W*.25f,H*.25f);
            var scene = environment.scene;
            Check(scene == SceneManager.GetActiveScene() && PrefabUtility.GetCorrespondingObjectFromSource(environment) ==
                AssetDatabase.LoadAssetAtPath<GameObject>(Source), "unexpected environment");
            var renderer = environment.GetComponentsInChildren<MeshRenderer>().Single(r => r.name == "WAT_Water");
            float waterY = renderer.bounds.min.y;
            Check(renderer.enabled && Mathf.Abs(waterY + 0.35f) < 0.001f && renderer.bounds.size.y < 0.001f, "surface height");
            var original = AssetDatabase.LoadAssetAtPath<Material>(Template);
            var wetOriginal = AssetDatabase.LoadAssetAtPath<Material>(WetTemplate);
            Check(original && original.shader.name == "OpenZ/WaterV4" && wetOriginal && wetOriginal.shader.name == "OpenZ/WaterV4Wet", "L02 profiles");
            Check(renderer.sharedMaterial && (renderer.sharedMaterial == original || AssetDatabase.GetAssetPath(renderer.sharedMaterial) == Surface), "unexpected water material");
            var band = scene.GetRootGameObjects().SingleOrDefault(o => o.name == Band);
            if (band) Check(band.GetComponent<MeshFilter>() && band.GetComponent<MeshRenderer>() && !band.GetComponent<Collider>(), "unexpected shore proxy");

            byte[] bedBytes, flowBytes;
            using (var sha = SHA256.Create())
            using (var source = File.OpenRead(Source))
            using (var stream = File.OpenRead(Fields))
            using (var zip = new GZipStream(stream, CompressionMode.Decompress))
            using (var reader = new BinaryReader(zip))
            {
                Check(reader.ReadUInt32() == 0x31505a4f && reader.ReadBytes(32).SequenceEqual(sha.ComputeHash(source)), "stale or corrupt terrain fields");
                var rect = new Vector4(reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32());
                Check(rect == Rect && Mathf.Abs(reader.ReadSingle() - waterY) < 0.001f, "field extent");
                bedBytes = reader.ReadBytes(W * H * 4);
                flowBytes = reader.ReadBytes(W * H);
                Check(bedBytes.Length == W * H * 4 && flowBytes.Length == W * H && zip.ReadByte() == -1, "field byte count");
            }

            Texture2D Data(string path, int width, int height, byte[] raw)
            {
                var field = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                if (!validateOnly)
                {
                    if (!field)
                    {
                        field = new Texture2D(width, height, TextureFormat.RGBA32, false, true);
                        field.name = Path.GetFileNameWithoutExtension(path);
                        field.LoadRawTextureData(raw);
                        field.Apply(false, false);
                        AssetDatabase.CreateAsset(field, path);
                    }
                    else if (!field.GetRawTextureData().SequenceEqual(raw))
                    {
                        field.LoadRawTextureData(raw);
                        field.Apply(false, false);
                    }
                    field.wrapMode = TextureWrapMode.Clamp;
                    field.filterMode = FilterMode.Bilinear;
                    EditorUtility.SetDirty(field);
                    AssetDatabase.SaveAssetIfDirty(field);
                }
                Check(field && field.width == width && field.height == height && field.format == TextureFormat.RGBA32 &&
                    field.mipmapCount == 1 && field.filterMode == FilterMode.Bilinear && field.wrapMode == TextureWrapMode.Clamp &&
                    !field.isDataSRGB && field.GetRawTextureData().SequenceEqual(raw), "invalid field " + path);
                return field;
            }
            var bed = Data(Bed, W, H, bedBytes);
            var flow = Data(Flow, W/2, H/2, flowBytes);

            Material Profile(string path, Material template, bool wet)
            {
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (!validateOnly)
                {
                    if (!mat)
                    {
                        mat = new Material(template) { name = Path.GetFileNameWithoutExtension(path) };
                        AssetDatabase.CreateAsset(mat, path);
                    }
                    else
                    {
                        mat.shader = template.shader;
                        mat.CopyPropertiesFromMaterial(template);
                    }
                    mat.SetTexture("_BedMap", bed);
                    mat.SetVector("_BedRect", Rect);
                    if (wet) mat.SetFloat("_WaterLevel", waterY);
                    else
                    {
                        mat.SetTexture("_FlowMap", flow);
                        mat.SetVector("_FlowRect", Rect);
                    }
                    EditorUtility.SetDirty(mat);
                    AssetDatabase.SaveAssetIfDirty(mat);
                }
                Check(mat && mat != template && mat.shader == template.shader && mat.GetTexture("_BedMap") == bed &&
                    mat.GetVector("_BedRect") == Rect && mat.GetVector("_BedEncode") == template.GetVector("_BedEncode") &&
                    mat.GetVector("_BedEncodeY") == template.GetVector("_BedEncodeY"), "material binding " + path);
                if (wet) Check(Mathf.Abs(mat.GetFloat("_WaterLevel") - waterY) < .001f && mat.GetFloat("_WetWidth") == .5f, "wet band profile");
                else Check(mat.GetTexture("_FlowMap") == flow && mat.GetVector("_FlowRect") == Rect &&
                    mat.IsKeywordEnabled("_WATER_BEDMAP") && mat.IsKeywordEnabled("_WATER_FLOWMAP") && mat.IsKeywordEnabled("_WATER_BED_DETAIL") &&
                    mat.GetTexture("_BedAlbedo") == template.GetTexture("_BedAlbedo") && mat.GetTexture("_RippleNormal") == template.GetTexture("_RippleNormal"),
                    "surface profile");
                return mat;
            }
            var surface = Profile(Surface, original, false);
            var wetMat = Profile(BandMat, wetOriginal, true);
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(Proxy);
            if (!validateOnly)
            {
                var built = WetMesh(bed, wetMat, waterY, W, H, Rect, Band, cells);
                if (!mesh) { mesh = built; AssetDatabase.CreateAsset(mesh, Proxy); }
                else
                {
                    EditorUtility.CopySerialized(built, mesh);
                    Object.DestroyImmediate(built);
                    EditorUtility.SetDirty(mesh);
                }
                AssetDatabase.SaveAssetIfDirty(mesh);
                renderer.sharedMaterial = surface;
                PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
                if (!band) band = new GameObject(Band, typeof(MeshFilter), typeof(MeshRenderer));
                band.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                band.transform.localScale = Vector3.one;
                band.GetComponent<MeshFilter>().sharedMesh = mesh;
                var mr = band.GetComponent<MeshRenderer>();
                mr.sharedMaterial = wetMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                mr.lightProbeUsage = LightProbeUsage.Off;
                mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
                mr.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
                mr.allowOcclusionWhenDynamic = false;
            }
            Check(renderer.sharedMaterial == surface && mesh && mesh.GetIndexCount(0) == cells * 6 &&
                band && band.activeInHierarchy && band.GetComponent<MeshFilter>().sharedMesh == mesh &&
                band.GetComponent<MeshRenderer>().enabled && band.GetComponent<MeshRenderer>().sharedMaterial == wetMat &&
                !band.GetComponent<Collider>() && band.transform.position == Vector3.zero && band.transform.rotation == Quaternion.identity &&
                band.transform.localScale == Vector3.one, "shore mesh or material");
            return $"{level} WaterV4: {bed.width}x{bed.height} terrain, {flow.width}x{flow.height} flow, {mesh.GetIndexCount(0)/6} shore cells.";
        }

        // Same 0.5 m cells, lift and parallax margins as OpenZWaterV4.BuildWetMesh.
        // Coordinates are at two-texel boundaries. Average the exact four contributing linear texels.
        static Mesh WetMesh(Texture2D bed, Material material, float waterY, int W, int H, Vector4 Rect, string Band, int cells)
        {
            var data = bed.GetPixels32();
            var enc = material.GetVector("_BedEncode");
            float range = material.GetVector("_BedEncodeY").x, width = material.GetFloat("_WetWidth");
            int nx = W/2, nz = H/2;
            var ids = new Dictionary<int, int>();
            var verts = new List<Vector3>();
            var tris = new List<int>();
            int V(int i, int j)
            {
                int key = j * (nx + 1) + i;
                if (ids.TryGetValue(key, out int id)) return id;
                float x = Rect.x + i * .5f, z = Rect.y + j * .5f;
                float y = enc.w + bed.GetPixelBilinear((float)i/nx, (float)j/nz).b * range;
                ids[key] = id = verts.Count;
                verts.Add(new Vector3(x, Mathf.Max(waterY + .62f, y + .25f), z));
                return id;
            }
            for (int j = 0; j < nz; j++)
            for (int i = 0; i < nx; i++)
            {
                int k = j * 2 * W + i * 2;
                float sd = enc.y + (data[k].g + data[k+1].g + data[k+W].g + data[k+W+1].g) / 1020f * enc.z;
                if (sd < -(width + .9f) || sd > .9f) continue;
                int a = V(i,j), b = V(i+1,j), c = V(i+1,j+1), d = V(i,j+1);
                tris.Add(a); tris.Add(c); tris.Add(b); tris.Add(a); tris.Add(d); tris.Add(c);
            }
            Check(tris.Count == cells * 6, "unexpected wet band extent");
            var mesh = new Mesh { name = Band };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.SetNormals(Enumerable.Repeat(Vector3.up, verts.Count).ToList());
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}

