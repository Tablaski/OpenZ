// Trusted desktop encoders. Probe with two generated frames, outside the
// rendering and mixer threads. Never shell out, scan PATH or open a device.
#if (UNITY_STANDALONE_WIN || UNITY_STANDALONE_OSX || UNITY_STANDALONE_LINUX) && !UNITY_EDITOR
using System;
using System.IO;
using System.Threading;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using UnityEngine;

namespace OpenZ
{
    public sealed partial class OzGameRecorder
    {
#if UNITY_STANDALONE_WIN
        const CharSet Strings=CharSet.Unicode;
        // Hardware detection does not prove sustained 2160p throughput.
        // Prefer NVENC on hybrid laptops. Keep the existing fallback probes.
        static readonly int[] Modes={2,1,3,0};
        [DllImport(Native,CallingConvention=CallingConvention.Cdecl)]
        static extern long OzPictures();
#elif UNITY_STANDALONE_OSX
        const CharSet Strings=CharSet.Ansi;
        static readonly int[] Modes={4,0};
#else
        const CharSet Strings=CharSet.Ansi;
        static readonly int[] Modes={2,5,0};
#endif
        [DllImport(Native,CallingConvention=CallingConvention.Cdecl,CharSet=Strings,ExactSpelling=true)]
        static extern int OzStartMode(string file,string movie,int mode);
        [DllImport(Native,CallingConvention=CallingConvention.Cdecl,CharSet=Strings,ExactSpelling=true)]
        static extern int OzProbe(string file,int mode);
        [DllImport(Native,CallingConvention=CallingConvention.Cdecl,CharSet=Strings,ExactSpelling=true)]
        static extern long OzFree(string folder);
#if !UNITY_STANDALONE_WIN
        [DllImport(Native,CallingConvention=CallingConvention.Cdecl,CharSet=Strings,ExactSpelling=true)]
        static extern int OzExecutable(string path);
#endif
        sealed class Backend
        {
            public readonly string file;
            public readonly int mode;
            public readonly DateTime stamp;
            public readonly long length;
            public Backend(string source,int codec)
            {
                file=source;mode=codec;
                var info=new FileInfo(source);
                stamp=info.LastWriteTimeUtc;length=info.Length;
            }
            public bool Unchanged()
            {
                try
                {
                    var info=new FileInfo(file);
                    return info.Exists && info.Length==length && info.LastWriteTimeUtc==stamp;
                }
                catch(Exception){return false;}
            }
        }
        volatile Backend encoder;
        volatile bool checking;
        volatile string checkError;
        volatile string[] roots;
        bool requested,quitting,recover,manualStop;
        int skipModes;
        string folder,reasonForStop;
        internal static bool Waiting=>self && self.requested;
        internal static bool Saving=>self && self.draining;
        internal static bool Supported=>self && self.capable;
        internal static string Destination=>self ? self.folder : null;
        static string ModeName(int mode)
        {
            switch(mode)
            {
                case 1:return "Intel QSV";
                case 2:return "NVIDIA NVENC";
                case 3:return "AMD AMF";
                case 4:return "VideoToolbox";
                case 5:return "VAAPI";
                default:return "CPU x264";
            }
        }
        static bool Verified(string file,string wanted)
        {
            if (!File.Exists(file) || (File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0) return false;
            using(var input=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read,131072,FileOptions.SequentialScan))
            using(var sha=SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(input)).Replace("-","")==wanted;
        }
        bool Inspect(string source,string hash,string persistent,int skip)
        {
            try
            {
                if(!Verified(source,hash))return false;
#if !UNITY_STANDALONE_WIN
                if(OzExecutable(source)==0)
                {
                    // A read-only archive may have lost its mode bits. Cache only
                    // this exact verified binary in the player's data directory.
                    string dir=Path.Combine(persistent,"OpenZRecorder",hash);
                    Directory.CreateDirectory(dir);
                    string copy=Path.Combine(dir,Path.GetFileName(source));
                    if(!File.Exists(copy))File.Copy(source,copy,false);
                    if(!Verified(copy,hash) || OzExecutable(copy)==0)return false;
                    source=copy;
                }
#endif
                checkError="No usable video encoder";
                foreach(int mode in Modes)
                {
                    if((skip&(1<<mode))!=0)continue;
                    if(OzProbe(source,mode)!=1)continue;
                    encoder=new Backend(source,mode);
                    checkError=null;
                    return true;
                }
            }
            catch(Exception e){checkError="Recorder check failed ("+e.GetType().Name+")";}
            return false;
        }
        void Resolve(string data,string streaming,string persistent,int skip,bool proof,bool cpu)
        {
            try
            {
                roots=OzRecordingPaths.ForPlayer(persistent);
                checkError="Recorder files missing or damaged";
#if UNITY_STANDALONE_WIN
                const string digest="74DB6C184A03DBA2BDFE23E1A1F41CF5A8385BC1DE6A7A1B26DB1DC541ABEF93";
                if(Inspect(Path.Combine(streaming,"Recorder","ffmpeg.exe"),digest,persistent,skip))return;
                                                                                   
                string local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                if(!string.IsNullOrEmpty(local))
                    Inspect(Path.Combine(local,@"Microsoft\WinGet\Packages\Gyan.FFmpeg_Microsoft.Winget.Source_8wekyb3d8bbwe\ffmpeg-8.0.1-full_build\bin\ffmpeg.exe"),digest,persistent,skip);
#elif UNITY_STANDALONE_OSX
                string source=Path.Combine(streaming,"Recorder","ffmpeg");
                switch(new FileInfo(source).Length)
                {
                    case 133548008:Inspect(source,"B0C6F2E0A66DC58CD3860392868F7EDCC779E85D502F5EEF32D83888A7457CA3",persistent,skip);break;
                    case 52070376:Inspect(source,"591260C945D0EEF150E3BF82B0EF988BD36A9CECC18FF05D6679617159F0A95E",persistent,skip);break;
                    case 81459440:Inspect(source,"7002549D5E7DE55A4E493609CE7D9EECBF94233281AFF12BDBC0D4B607DC1E05",persistent,skip);break;
                }
#else
                Inspect(Path.Combine(streaming,"Recorder","ffmpeg"),
                    "0D709A0BED1A43F24CD2C420878C63AFEA4580671B6949AD19ED124572F3BC3D",persistent,skip);
#endif
            }
            catch(Exception e){checkError="Recorder unavailable ("+e.GetType().Name+")";}
            finally {checking=false;}
        }
        void Prepare(int skip=0)
        {
            if(checking || quitting)return;
            encoder=null;checking=true;checkError=null;
            try
            {
                string data=Application.dataPath, streaming=Application.streamingAssetsPath, persistent=Application.persistentDataPath;
                bool proof=false,cpu=false;
                var job=new Thread(()=>Resolve(data,streaming,persistent,skip,proof,cpu))
                    {IsBackground=true,Name="Capture encoder check"};
                job.Start();
            }
            catch(Exception){checking=false;checkError="Recorder could not initialise";}
        }
        bool Reject(string message)
        {
            requested=false;
            OzRecordControls.Notice(message);
            Debug.LogWarning("[OZRec] "+message);
            return false;
        }
        bool Request()
        {
            if(quitting)return false;
            if(requested){requested=false;return true;}
            if(!capable)return Reject("Recording unavailable on this graphics device");
            if(draining || checking){requested=true;return true;}
            if(encoder==null || !encoder.Unchanged())
            {
                requested=true;
                Prepare();
                return true;
            }
            return StartSession();
        }
        bool HaveRoom()
        {
            try{return OzFree(folder)>=OzRecordingPaths.Reserve;}
            catch(Exception){return false;}
        }
        static string MoviePath(string dir)
        {
            var id=DateTime.Now;
            string name="OpenZ_"+OzVersion.Tag(id)+"_"+id.ToString("HHmmss_fff",System.Globalization.CultureInfo.InvariantCulture);
            string file=Path.Combine(dir,name+".mp4");
            if(File.Exists(file))file=Path.Combine(dir,name+"_"+Guid.NewGuid().ToString("N").Substring(0,8)+".mp4");
            return file;
        }
    }
}
#endif
