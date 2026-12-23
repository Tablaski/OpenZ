// OpenZ. Bake the kit's hardware-size animation frames once, under the Windows graphics backend.
using System;
using System.IO;
using System.Text;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace OpenZ
{
    public sealed class OzCursorBake96 : IPreprocessBuildWithReport
    {
        const string Folder = "Assets/OpenZ/Resources/";
        const string Output = Folder + OzCursorFrames.Resource + ".bytes";
        static string Source(string art, int frame) =>
            Folder + "OpenZ/Kit/" + OzSoftCursor.HdPrefix + art + "_" + OzSoftCursor.HdSize + "_" + frame + ".png";

        public int callbackOrder => -300;
        public void OnPreprocessBuild(BuildReport report)
        {
            if (report.summary.platform != BuildTarget.StandaloneWindows64 || !File.Exists(Output)) return;
            // Do not ship an old set after editing the sprites or changing the importer.
            if (OzCursorFrames.Valid(File.ReadAllBytes(Output), Fingerprint())) return;
            Debug.Log("[OzCursor] HD art or bake settings changed. Regenerating the Windows cursor set.");
            Bake();
        }

        static string Fingerprint()
        {
            var text = new StringBuilder(OzCursorFrames.Recipe);
            foreach (var n in OzCursorFrames.Sizes()) text.Append('/').Append(n);
            foreach (string art in OzCursorFrames.Art())
                for (int i = 0; i < 4; ++i)
                {
                    string path = Source(art, i);
                    text.Append('\n').Append(path).Append('|').Append(AssetDatabase.GetAssetDependencyHash(path));
                }
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(text.ToString()))).Replace("-", "");
        }

        static byte[] ReadTile(Texture2D src, int n, string key)
        {
            Texture2D tile = null;
            try
            {
                if (!src || src.width != OzSoftCursor.HdSize || src.height != OzSoftCursor.HdSize ||
                    src.mipmapCount < 4 || src.filterMode != FilterMode.Trilinear)
                    throw new InvalidDataException("Expected 256px trilinear HD cursor with mips at " + key);
                tile = OzSoftCursor.FilterHardwareTile(src, n, key);
                if (!tile || !tile.isReadable || tile.width != n || tile.height != n || tile.mipmapCount != 1)
                    throw new InvalidDataException("Cursor readback failed at " + key);
                var rgba = tile.GetRawTextureData();
                if (rgba.Length != n * n * 4) throw new InvalidDataException("Unexpected RGBA length at " + key);
                int clear = 0, solid = 0;
                for (int a = 3; a < rgba.Length; a += 4)
                {
                    if (rgba[a] == 0) ++clear;
                    if (rgba[a] >= 128) ++solid;
                }
                if (clear == 0 || solid == 0) throw new InvalidDataException("Empty or opaque cursor at " + key);
                return rgba;
            }
            finally { if (tile) Object.DestroyImmediate(tile); }
        }

        [MenuItem("OpenZ/Art/Bake HD hardware cursors")]
        public static void Bake()
        {
            if (Application.isPlaying || EditorUserBuildSettings.activeBuildTarget != BuildTarget.StandaloneWindows64 ||
                (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Direct3D11 && SystemInfo.graphicsDeviceType != GraphicsDeviceType.Direct3D12))
                throw new InvalidOperationException("Run the Windows cursor bake in the D3D editor outside Play Mode.");

            string fingerprint = Fingerprint();
            byte[] data;
            int count = 0;
            using (var stream = new MemoryStream(2600000))
            using (var writer = new BinaryWriter(stream))
            {
                writer.Write(OzCursorFrames.Recipe);
                writer.Write(fingerprint);
                foreach (string art in OzCursorFrames.Art()) writer.Write(art);
                foreach (string art in OzCursorFrames.Art())
                    for (int frame = 0; frame < 4; ++frame)
                    {
                        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(Source(art, frame));
                        foreach (int side in OzCursorFrames.Sizes())
                        {
                            writer.Write(ReadTile(tex, side, art + "_" + frame + "_" + side));
                            ++count;
                        }
                    }
                writer.Flush();
                using (var sha = SHA256.Create())
                    writer.Write(sha.ComputeHash(stream.GetBuffer(), 0, (int)stream.Length));
                writer.Flush();
                data = stream.ToArray();
            }
            if (!OzCursorFrames.Valid(data, fingerprint) || fingerprint != Fingerprint())
                throw new InvalidDataException("HD art changed during bake, leaving original pack intact.");

            Install(data);
            Debug.Log($"[OzCursor] Baked {count} HD frames, {data.Length} bytes, {OzCursorFrames.Recipe} {SystemInfo.graphicsDeviceType} sources={fingerprint}");
        }


        public static string SourceHash()
        {
            string value = Fingerprint();
            Debug.Log($"[OzCursor] {OzCursorFrames.Recipe} source hash {value}");
            return value;
        }

        public static void ImportChecked(string path)
        {
            if (Application.isPlaying || EditorUserBuildSettings.activeBuildTarget != BuildTarget.StandaloneWindows64)
                throw new InvalidOperationException("Run the Windows cursor import outside Play Mode.");
            var file = new FileInfo(path);
            if (!file.Exists || file.Length <= 100 || file.Length > (4 << 20) ||
                file.Name != "HDFrames.bytes" || file.Directory?.Parent?.Name != "checks" ||
                !System.Text.RegularExpressions.Regex.IsMatch(file.Directory.Name, @"\A[0-9]{8}-[0-9]{6}\z") ||
                (file.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new IOException("Expected a checked HDFrames.bytes in a QA result directory.");
            byte[] data = File.ReadAllBytes(file.FullName);
            string hash = Fingerprint();
            if (!OzCursorFrames.Valid(data, hash))
                throw new InvalidDataException("Stale, damaged or incompatible HD cursor pack. Expected " + OzCursorFrames.Recipe + " and " + hash);
            Install(data);
            Debug.Log($"[OzCursor] Imported verified QA hardware frames {data.Length} bytes, {OzCursorFrames.Recipe} sources={hash}");
        }

        static void Install(byte[] data)
        {
            if (!File.Exists(Output) || !Same(data, File.ReadAllBytes(Output)))
            {
                string draft = FileUtil.GetUniqueTempPathInProject();
                File.WriteAllBytes(draft, data);
                if (File.Exists(Output)) File.Replace(draft, Output, null);
                else File.Move(draft, Output);
                AssetDatabase.ImportAsset(Output, ImportAssetOptions.ForceSynchronousImport);
            }
            var packed = AssetDatabase.LoadAssetAtPath<TextAsset>(Output);
            if (!packed || !Same(data, packed.bytes)) throw new InvalidDataException("HD cursor import differed from the GPU bake.");
        }

        static bool Same(byte[] a, byte[] b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; ++i) if (a[i] != b[i]) return false;
            return true;
        }

        [MenuItem("OpenZ/Art/Check HD hardware cursors")]
        public static void Check()
        {
            var pack = AssetDatabase.LoadAssetAtPath<TextAsset>(Output);
            var data = pack ? pack.bytes : null;
            if (!OzCursorFrames.Valid(data, Fingerprint())) throw new InvalidDataException("Missing, broken, or stale cursor pack");
            int at = OzCursorFrames.FirstTile(data), compared = 0;
            foreach (string art in OzCursorFrames.Art())
                for (int i = 0; i < 4; ++i)
                {
                    var src = AssetDatabase.LoadAssetAtPath<Texture2D>(Source(art, i));
                    foreach (int n in OzCursorFrames.Sizes())
                    {
                        string key = art + "_" + i + "_" + n;
                        byte[] raw = ReadTile(src, n, key);
                        for (int k = 0; k < raw.Length; ++k)
                            if (raw[k] != data[at++])
                                throw new InvalidDataException("Pixel mismatch at " + key + ", byte " + k);
                        compared += n * n;
                    }
                }
            if (at + 32 != data.Length) throw new InvalidDataException("Cursor length mismatch");
            Debug.Log($"[OzCursor] {compared} RGBA pixels identical to source GPU filtering in all 3 output sizes and both teams");
        }
    }
}
