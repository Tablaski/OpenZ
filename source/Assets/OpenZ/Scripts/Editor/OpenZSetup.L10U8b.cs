                                                                                                                                        
                                                                                                                                            
                                                                                                                                       
                                                                                                                                         
                                                                                                                                         
                                                                                                                                     
                                                                                                                                        
                                                                                                 
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace OpenZ.EditorTools
{
    public static partial class OpenZSetup
    {
        const string L10LifeRes = Root + "/Resources/OpenZ/FX/Winter/Life";

        [MenuItem("OpenZ/L10 The Wall/10b U7U8 round 3: igloo block lines and dark door")]
        public static string L10IglooBlocks()
        {
            const string fbx = Root + "/Models/L10/Meshy/WIN_igloo.fbx", albedoPath = Root + "/Textures/L10/Meshy/WIN_igloo_albedo.png", normalPath = Root + "/Textures/L10/Meshy/WIN_igloo_normal.png";
            var mesh = AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<Mesh>().FirstOrDefault();
            var guid = AssetDatabase.FindAssets("M_WIN_igloo t:Material").FirstOrDefault();
            var baseMat = guid != null ? AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid)) : null;
            if (!mesh || !baseMat || !File.Exists(albedoPath) || !File.Exists(normalPath)) { string why = $"[OpenZ] L10 igloo blocks: MISSING (mesh {(bool)mesh}, M_WIN_igloo {(bool)baseMat})"; Debug.LogError(why); return why; }
            Directory.CreateDirectory(L10LifeRes);

            var A = new Texture2D(2, 2, TextureFormat.RGBA32, false, false); A.LoadImage(File.ReadAllBytes(albedoPath));
            var Nm = new Texture2D(2, 2, TextureFormat.RGBA32, false, true); Nm.LoadImage(File.ReadAllBytes(normalPath));
            const int S = 2048;
            var a32 = A.GetPixels32(); var n32 = Nm.GetPixels32();
            var outA = L10U8bDown(a32, A.width, A.height, S); var outN = L10U8bDown(n32, Nm.width, Nm.height, S);
            Object.DestroyImmediate(A); Object.DestroyImmediate(Nm);

            var V = mesh.vertices; var UV = mesh.uv; var NR = mesh.normals; var TG = mesh.tangents; var T = mesh.triangles;
            bool hasT = TG != null && TG.Length == V.Length && NR != null && NR.Length == V.Length;
            var b = mesh.bounds; float R = b.extents.x; float cx = b.center.x, cz = b.min.z + R, y0 = b.min.y;
            if (b.max.z - b.min.z < 2f * R) cz = b.center.z;   // no tunnel: the middle
            int lined = 0, dark = 0;
            for (int t = 0; t < T.Length; t += 3)
            {
                int i0 = T[t], i1 = T[t + 1], i2 = T[t + 2];
                Vector2 p0 = UV[i0] * S, p1 = UV[i1] * S, p2 = UV[i2] * S;
                int xa = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(p0.x, Mathf.Min(p1.x, p2.x)) - 1)), xb = Mathf.Min(S - 1, Mathf.CeilToInt(Mathf.Max(p0.x, Mathf.Max(p1.x, p2.x)) + 1));
                int ya = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(p0.y, Mathf.Min(p1.y, p2.y)) - 1)), yb = Mathf.Min(S - 1, Mathf.CeilToInt(Mathf.Max(p0.y, Mathf.Max(p1.y, p2.y)) + 1));
                float den = (p1.y - p2.y) * (p0.x - p2.x) + (p2.x - p1.x) * (p0.y - p2.y);
                if (Mathf.Abs(den) < 1e-9f) continue;
                for (int y = ya; y <= yb; y++)
                    for (int x = xa; x <= xb; x++)
                    {
                        float px = x + 0.5f, py = y + 0.5f;
                        float w0 = ((p1.y - p2.y) * (px - p2.x) + (p2.x - p1.x) * (py - p2.y)) / den, w1 = ((p2.y - p0.y) * (px - p2.x) + (p0.x - p2.x) * (py - p2.y)) / den, w2 = 1f - w0 - w1;
                        const float e = -0.02f;
                        if (w0 < e || w1 < e || w2 < e) continue;
                        Vector3 P = V[i0] * w0 + V[i1] * w1 + V[i2] * w2;
                        Vector3 N = hasT ? (NR[i0] * w0 + NR[i1] * w1 + NR[i2] * w2).normalized : Vector3.up;
                        Vector3 rel = new Vector3(P.x - cx, P.y - y0, P.z - cz);
                        int k = y * S + x;
                        // the inside (what the door shows): faces looking at the dome's middle, or at the tunnel's axis
                        bool tunnel = rel.z > R * 0.75f && Mathf.Abs(rel.x) < 0.6f && rel.y < 1.05f;
                        Vector3 radial = tunnel ? new Vector3(rel.x, rel.y - 0.45f, 0f) : new Vector3(rel.x, rel.y * 0.9f, rel.z);
                        if (hasT && radial.sqrMagnitude > 1e-4f && Vector3.Dot(N, radial.normalized) < -0.25f)
                        {
                            outA[k] = new Color32(14, 17, 23, 255); dark++;
                            continue;
                        }
                        float rh = Mathf.Sqrt(rel.x * rel.x + rel.z * rel.z);
                        if (hasT && rel.y < 0.18f && N.y > 0.5f && rh < R * 0.88f) { outA[k] = new Color32(14, 17, 23, 255); dark++; continue; }   // the floor inside
                        if (tunnel || rh < 0.05f || rel.y < 0.08f || N.y < -0.3f) continue;                                                     // no joints on the base ring or under it
                        float phi = Mathf.Atan2(Mathf.Max(rel.y, 0f), rh), s = R * phi;
                        const float rowH = 0.30f, blockL = 0.48f, half = 0.022f;
                        float rowF = s / rowH; int row = Mathf.FloorToInt(rowF); float fr = rowF - row;
                        float dH = Mathf.Min(fr, 1f - fr) * rowH;
                        float circ = 2f * Mathf.PI * rh; int nB = Mathf.Max(4, Mathf.RoundToInt(circ / blockL));
                        float th = Mathf.Atan2(rel.z, rel.x);
                        float colF = (th / (2f * Mathf.PI) + 0.5f) * nB + (row % 2) * 0.5f; float fc = colF - Mathf.Floor(colF);
                        float dV = rh > 0.35f ? Mathf.Min(fc, 1f - fc) * circ / nB : 99f;
                        bool horiz = dH <= dV; float line = horiz ? dH : dV;
                        float g = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(half * 0.5f, half * 1.7f, line));
                        if (g <= 0.001f) continue;
                        lined++;
                        var c = outA[k]; float kA = g * 0.85f;
                        outA[k] = new Color32((byte)(c.r * Mathf.Lerp(1f, 0.58f, kA)), (byte)(c.g * Mathf.Lerp(1f, 0.64f, kA)), (byte)(c.b * Mathf.Lerp(1f, 0.78f, kA)), c.a);
                        if (!hasT) continue;
                        Vector3 up = Vector3.up, rad = new Vector3(rel.x, 0f, rel.z) / rh;
                        Vector3 across = horiz ? (-Mathf.Sin(phi) * rad + Mathf.Cos(phi) * up) : new Vector3(-Mathf.Sin(th), 0f, Mathf.Cos(th));
                        float side = horiz ? (fr < 0.5f ? -1f : 1f) : (fc < 0.5f ? -1f : 1f);
                        Vector3 nObj = (N + across * (side * 0.75f * g)).normalized;
                        Vector4 tg = TG[i0] * w0 + TG[i1] * w1 + TG[i2] * w2; Vector3 Tt = ((Vector3)tg).normalized; Vector3 Bt = Vector3.Cross(N, Tt) * (TG[i0].w < 0f ? -1f : 1f);
                        Vector2 dxy = new Vector2(Vector3.Dot(nObj, Tt), Vector3.Dot(nObj, Bt));
                        var n0 = outN[k]; Vector3 tn = new Vector3(n0.r / 255f * 2f - 1f, n0.g / 255f * 2f - 1f, n0.b / 255f * 2f - 1f);
                        tn = new Vector3(tn.x + dxy.x, tn.y + dxy.y, Mathf.Max(tn.z, 0.2f)).normalized;
                        outN[k] = new Color32((byte)Mathf.RoundToInt((tn.x * 0.5f + 0.5f) * 255f), (byte)Mathf.RoundToInt((tn.y * 0.5f + 0.5f) * 255f), (byte)Mathf.RoundToInt((tn.z * 0.5f + 0.5f) * 255f), 255);
                    }
            }
            string aOut = $"{L10LifeRes}/T_L10_Igloo_Blocks_A.png", nOut = $"{L10LifeRes}/T_L10_Igloo_Blocks_N.png";
            L10U8bSave(outA, S, aOut, false); L10U8bSave(outN, S, nOut, true);
            string mp = $"{L10LifeRes}/M_L10_IglooBlocks.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(mp);
            if (!mat) { mat = new Material(baseMat); AssetDatabase.CreateAsset(mat, mp); } else mat.CopyPropertiesFromMaterial(baseMat);
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(aOut)); mat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(nOut));
            EditorUtility.SetDirty(mat); AssetDatabase.SaveAssets();
            string r = $"[OpenZ] L10 igloo blocks: {lined} joint texels, {dark} inside texels (tangents {(hasT ? "yes" : "no")}), dome R {R:0.00} m; {mp}";
            Debug.Log(r);
            return r;
        }

        static Color32[] L10U8bDown(Color32[] src, int w, int h, int S)
        {
            var o = new Color32[S * S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    int sx = Mathf.Min(w - 1, x * w / S), sy = Mathf.Min(h - 1, y * h / S);
                    if (w == 2 * S && h == 2 * S)
                    {
                        var a = src[sy * w + sx]; var b2 = src[sy * w + sx + 1]; var c = src[(sy + 1) * w + sx]; var d = src[(sy + 1) * w + sx + 1];
                        o[y * S + x] = new Color32((byte)((a.r + b2.r + c.r + d.r) / 4), (byte)((a.g + b2.g + c.g + d.g) / 4), (byte)((a.b + b2.b + c.b + d.b) / 4), (byte)((a.a + b2.a + c.a + d.a) / 4));
                    }
                    else o[y * S + x] = src[sy * w + sx];
                }
            return o;
        }

        static void L10U8bSave(Color32[] px, int S, string path, bool normal)
        {
            var t = new Texture2D(S, S, TextureFormat.RGBA32, false, normal); t.SetPixels32(px); t.Apply(false);
            File.WriteAllBytes(path, t.EncodeToPNG()); Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            ti.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default; ti.sRGBTexture = !normal;
            ti.mipmapEnabled = true; ti.maxTextureSize = 2048; ti.textureCompression = TextureImporterCompression.CompressedHQ; ti.anisoLevel = 4;
            ti.SaveAndReimport();
        }
    }
}
