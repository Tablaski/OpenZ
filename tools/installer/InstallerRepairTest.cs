using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace OpenZVK.Update
{
    internal static class InstallerRepairTest
    {
        static void Assert(bool condition, string message)
        {
            if (!condition) throw new Exception(message);
        }

        static readonly string PackName = "OpenZ-VK-payload-001.pack";
        static Manifest Fixture(Dictionary<string, byte[]> files)
        {
            var manifest = new Manifest {
                version = "1.7.7", channel = "dev", sourceBranch = "dev",
                commit = new string('a', 40), releaseTag = "v1.7.7-dev"
            };
            long offset = 0;
            foreach (var pair in files)
            {
                string hash = Format.Hash(pair.Value);
                var file = new PlayerFile { path = pair.Key, length = pair.Value.Length, sha256 = hash };
                file.chunks.Add(new Chunk { hash = hash, asset = PackName, offset = offset,
                    length = pair.Value.Length, packedLength = pair.Value.Length });
                manifest.files.Add(file);
                offset += pair.Value.Length;
            }
            manifest.packs.Add(new Pack { name = PackName, length = offset, sha256 = new string('a', 64) });
            Format.Validate(manifest);
            return manifest;
        }

        public static int Main()
        {
            string root = Path.Combine(Path.GetTempPath(), "OpenZVK-RepairTest-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
                var files = new Dictionary<string, byte[]> {
                    {"openz-vk.exe", Encoding.UTF8.GetBytes("player")},
                    {"FORK_BUILD.json", Encoding.UTF8.GetBytes("stamp")},
                    {"data/large-resource.bin", Enumerable.Repeat((byte)42, 2 * 1024 * 1024).ToArray()},
                    {"data/missing.bin", Encoding.UTF8.GetBytes("repair me")},
                    {"data/obsolete.bin", Encoding.UTF8.GetBytes("obsolete")}
                };
                int downloads = 0;
                var installer = new Installer((m, c, t) => {
                    t.ThrowIfCancellationRequested(); downloads++;
                    return Task.FromResult(files.Values.First(bytes => Format.Hash(bytes) == c.hash));
                });
                var progress = new System.Progress<Progress>(_ => {});
                Manifest first = Fixture(files);
                installer.Install(first, root, null, progress, CancellationToken.None).GetAwaiter().GetResult();
                string intact = Format.SafePath(root, "data/large-resource.bin");
                string missing = Format.SafePath(root, "data/missing.bin");
                string obsolete = Format.SafePath(root, "data/obsolete.bin");
                File.SetLastWriteTimeUtc(intact, new DateTime(2015, 1, 1, 0, 0, 0, DateTimeKind.Utc));
                var before = File.GetLastWriteTimeUtc(intact);
                File.Delete(missing);
                File.WriteAllText(Format.SafePath(root, "personal.txt"), "preserve");
                files.Remove("data/obsolete.bin");
                Manifest second = Fixture(files);
                downloads = 0;
                // An open read handle without delete sharing prevents replacing this
                // intact Windows file, but allows the installer to hash it.
                using (var locked = File.Open(intact, FileMode.Open, FileAccess.Read, FileShare.Read))
                    installer.Install(second, root, null, progress, CancellationToken.None).GetAwaiter().GetResult();
                Assert(downloads == 1, "Only the missing block should download.");
                Assert(File.GetLastWriteTimeUtc(intact) == before, "Verified files must remain untouched.");
                Assert(File.Exists(missing) && Format.FileHash(missing) == Format.Hash(files["data/missing.bin"]), "Missing data was not restored.");
                Assert(!File.Exists(obsolete), "Obsolete managed file was not removed.");
                Assert(File.ReadAllText(Format.SafePath(root, "personal.txt")) == "preserve", "Personal file was lost.");
                Assert(!Installer.NeedsRepair(second, root, CancellationToken.None, null), "Repair left damaged files.");
                downloads = 0;
                installer.Install(second, root, null, progress, CancellationToken.None).GetAwaiter().GetResult();
                Assert(downloads == 0 && File.GetLastWriteTimeUtc(intact) == before, "Healthy repair should not rewrite player data.");
                Assert(Installer.RequiredRepairSpace(1024, 512) == 1024 + 512 + 3L * Blocks.Maximum, "Space estimate must exclude verified data.");
                Assert(new Release { name = "OpenZ-VK 1.7.7_repair" }.ToString() == "OpenZ-VK 1.7.7 (repair)", "Repair label should be readable.");
                Console.WriteLine("PASS: missing file repaired; unchanged files untouched; obsolete files removed; personal files preserved; no redundant download.");
                return 0;
            }
            catch (Exception error) { Console.Error.WriteLine(error); return 1; }
            finally { Directory.Delete(root, true); }
        }
    }
}
