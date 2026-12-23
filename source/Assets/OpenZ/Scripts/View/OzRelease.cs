using System;
using System.IO;

namespace OpenZ
{
                 
                                                                                                                                    
                                                                                                                             
                                                                                                                                    
                                                                                 
                                                                                                                                 
                                                                                                                        
                                                                                                                    
                                                                                                                               
                  
    public static class OzRelease
    {
#if OZ_RELEASE
        public const bool On = true;
#else
        public const bool On = false;
#endif
                                                                                                                                      
        public static bool IsRelease => On;
        static string devRoot;

                                                                                                                                         
                                                                                                                                     
                                                                                                                          
        public static string DevRoot
        {
            get
            {
                if (devRoot != null) return devRoot;
                string r = null;
                try
                {
#if OZ_RELEASE
                    r = Path.Combine(Path.GetTempPath(), "OpenZ");
#elif UNITY_EDITOR
                    r = Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), "..", "..", ".."));
#else
                    string exe = null;
                    try { exe = System.Diagnostics.Process.GetCurrentProcess().MainModule.FileName; } catch (Exception) { }
                    if (string.IsNullOrEmpty(exe)) exe = Path.GetFullPath(Environment.GetCommandLineArgs()[0]);
                    r = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(exe), "..", ".."));
#endif
                }
                catch (Exception) { }
                if (string.IsNullOrEmpty(r)) r = Path.Combine(Path.GetTempPath(), "OpenZ");
                return devRoot = r.Replace('\\', '/');
            }
        }

                                                                                                                          
#if OZ_RELEASE
        public static string Milestones(string sub) => DevRoot + "/checks/" + sub;
#else
        public static string Milestones(string sub) => DevRoot + "/work/records/milestones/" + sub;
#endif
    }

    /// <summary>
    /// prebuilt_release_exe_kit: THE version source. The release build stamps PlayerSettings.bundleVersion = Tag(build day) for the
    /// build only (restored afterwards), so Application.version, the release folder release\OpenZ_&lt;Tag&gt;, SHA256SUMS.txt and the
    /// player README all come from Number + the build date.
    /// </summary>
    public static class OzVersion
    {
        public const string Product = "OpenZ";
        public const string Number = "1.7";

                                                                                               
        public static string Tag(DateTime d) => Number + "_" + d.ToString("yyyyMMdd", System.Globalization.CultureInfo.InvariantCulture);

                                                        
        public static string Display(DateTime d) => Product + " " + Number + " (" + d.ToString("d MMM yyyy", System.Globalization.CultureInfo.InvariantCulture) + ")";

                                                                                                                                        
        public static string Current
        {
            get
            {
                string v = UnityEngine.Application.version ?? "";
                int u = v.IndexOf('_');
                if (u > 0 && DateTime.TryParseExact(v.Substring(u + 1), "yyyyMMdd", System.Globalization.CultureInfo.InvariantCulture,
                        System.Globalization.DateTimeStyles.None, out var d))
                    return Display(d);
                return Product + " " + Number + " (dev)";
            }
        }

                                                                                                                                
                                                                                                                                
                                                                                                                               
                                                                                                                                     
                                                                                                     
        [Serializable] sealed class BuildInfo { public int build = 61320; public string ddmm = ""; }
        static BuildInfo info;
        public const string BuildInfoResource = "OpenZ/Menu/build_info";

        static BuildInfo Info
        {
            get
            {
                if (info != null) return info;
                BuildInfo bi = null;
                try
                {
                    var ta = UnityEngine.Resources.Load<UnityEngine.TextAsset>(BuildInfoResource);
                    if (ta != null) bi = UnityEngine.JsonUtility.FromJson<BuildInfo>(ta.text);
                }
                catch (Exception) { }
                return info = bi ?? new BuildInfo();
            }
        }

                                                                                            
        public static int Build => Info.build;

                                                                                                                      
        public static string Label
        {
            get
            {
                string ddmm = Info.ddmm;
#if UNITY_EDITOR
                ddmm = DateTime.Now.ToString("ddMM", System.Globalization.CultureInfo.InvariantCulture);
#endif
                if (string.IsNullOrEmpty(ddmm) || ddmm.Length != 4) ddmm = DateTime.Now.ToString("ddMM", System.Globalization.CultureInfo.InvariantCulture);
                return "R" + Math.Max(0, Info.build).ToString("00000", System.Globalization.CultureInfo.InvariantCulture) + "." + ddmm;
            }
        }

                                                                                                      
        public static void ResetInfo() { info = null; }
    }
}
