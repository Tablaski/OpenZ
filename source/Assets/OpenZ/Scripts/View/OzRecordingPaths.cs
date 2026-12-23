// Desktop movie destinations. Native code rechecks at exclusive file creation.
#if (UNITY_STANDALONE_WIN || UNITY_STANDALONE_OSX || UNITY_STANDALONE_LINUX) && !UNITY_EDITOR
using System;
using System.IO;
using System.Collections.Generic;

namespace OpenZ
{
    internal static class OzRecordingPaths
    {
        internal const string PersonalFolder = @"D:\GAME_RECORDINGS_PC1";
        internal const long Reserve = 8L * 1024 * 1024 * 1024;

#if UNITY_STANDALONE_WIN
        // Mono and IL2CPP disagree on DriveInfo for some Windows volumes.
        [System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet=System.Runtime.InteropServices.CharSet.Unicode, ExactSpelling=true)]
        static extern uint GetDriveTypeW(string path);
        internal static bool HasPersonalFolder()
        {
            try { return GetDriveTypeW(@"D:\") == (uint)DriveType.Fixed && Directory.Exists(PersonalFolder); }
            catch (Exception) { return false; }
        }
#endif
                                                                       
        internal static string Videos(string home, string config)
        {
            if (string.IsNullOrEmpty(home) || !home.StartsWith("/",StringComparison.Ordinal)) return null;
            try
            {
                if (string.IsNullOrEmpty(config) || !config.StartsWith("/",StringComparison.Ordinal))
                    config = Path.Combine(home,".config");
                var f = new FileInfo(Path.Combine(config,"user-dirs.dirs"));
                if (!f.Exists || f.Length > 65536) return null;
                foreach (string raw in File.ReadLines(f.FullName))
                {
                    var line = raw.Trim();
                    int equals = line.IndexOf('=');
                    if (equals < 0 || line.Substring(0,equals).TrimEnd() != "XDG_VIDEOS_DIR") continue;
                    string value = line.Substring(equals+1).TrimStart();
                    if (value.Length < 3 || value[0] != '"') continue;
                    var decoded = new System.Text.StringBuilder();
                    bool complete = false;
                    for (int i=1;i<value.Length;i++)
                    {
                        char c = value[i];
                        if (c == '"')
                        {
                            string tail = value.Substring(i+1).TrimStart();
                            complete = tail.Length == 0 || tail[0] == '#';
                            break;
                        }
                        if (c == '\\' && i+1<value.Length) c = value[++i];
                        if (c == '\0' || c == (char)96) return null;
                        decoded.Append(c);
                    }
                    if (!complete) return null;
                    string v=decoded.ToString();
                    if (v.StartsWith("$HOME/",StringComparison.Ordinal)) v=home+v.Substring(5);
                    else if (v.StartsWith("${HOME}/",StringComparison.Ordinal)) v=home+v.Substring(7);
                    if (v.Length<2 || v[0]!='/' || v.Contains("$") || v.Contains("/../") || v.EndsWith("/..",StringComparison.Ordinal)) return null;
                    return v;
                }
            }
            catch (Exception) { }
            return null;
        }

        internal static string[] Candidates(string personal,string videos,string home,string standard,string persistent)
        {
            var result=new List<string>();
            void Add(string parent,string leaf)
            {
                if (string.IsNullOrWhiteSpace(parent)) return;
                try
                {
                    if (!Path.IsPathRooted(parent)) return;
                    string path=Path.GetFullPath(Path.Combine(parent,leaf));
                    if (!result.Contains(path)) result.Add(path);
                }
                catch (Exception) { }
            }
            Add(personal,"");
            Add(videos,"OpenZ");
            if (!string.IsNullOrWhiteSpace(home)) Add(home,Path.Combine(standard,"OpenZ"));
            Add(persistent,"Recordings");
            return result.ToArray();
        }

        internal static string[] ForPlayer(string persistent)
        {
            string special=null,home=null,library=null,standard="Videos";
#if UNITY_STANDALONE_WIN
            // Retain a dedicated folder only if already present. Do not create
            // D: directories or touch optical/remapped drives on other machines.
            if (HasPersonalFolder()) special=PersonalFolder;
            try {library=Environment.GetFolderPath(Environment.SpecialFolder.MyVideos);} catch (Exception) { }
            home=Environment.GetEnvironmentVariable("USERPROFILE");
#else
            home=Environment.GetEnvironmentVariable("HOME");
#if UNITY_STANDALONE_OSX
            standard="Movies";
#else
            library=Videos(home,Environment.GetEnvironmentVariable("XDG_CONFIG_HOME"));
#endif
#endif
            if (string.IsNullOrEmpty(home))
                try {home=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);} catch (Exception) { }
            return Candidates(special,library,home,standard,persistent);
        }

        // Test actual write access. Never delete someone else's file.
        internal static string Choose(string[] roots, Func<string,long> free, out bool low)
        {
            low=false;
            foreach (string root in roots)
            {
                try
                {
#if UNITY_STANDALONE_WIN
                    if (string.Equals(root,PersonalFolder,StringComparison.OrdinalIgnoreCase))
                    {
                        if (!HasPersonalFolder()) continue;
                    }
                    else
#endif
                        Directory.CreateDirectory(root);
                    long bytes=free(root);
                    if (bytes<0) continue;
                    if (bytes<Reserve){low=true;continue;}
                    string check=Path.Combine(root,".OpenZ-"+Guid.NewGuid().ToString("N")+".tmp");
                    using (var probe=new FileStream(check,FileMode.CreateNew,FileAccess.Write,FileShare.None,
                                                    1,FileOptions.DeleteOnClose))
                        probe.WriteByte(0);
                    return root;
                }
                catch (Exception) { }
            }
            return null;
        }
    }
}
#endif
