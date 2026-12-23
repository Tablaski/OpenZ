using System;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace OpenZ.EditorTools
{
    // Native plug-ins use Unity's normal platform importers. The encoder is
    // separate, never linked or imported as a game asset. Fail a build that
    // could otherwise look fine until the first time someone presses F1.
    public sealed class OzRecorderBuild : BuildPlayerProcessor, IPostprocessBuildWithReport
    {
        public override int callbackOrder => 880;
        static string Root => Path.GetFullPath(Path.Combine(Application.dataPath,"..","RecorderKit"));
        static string MacTarget()
        {
            foreach(var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                var t=assembly.GetType("UnityEditor.OSXStandalone.UserBuildSettings",false);
                var prop=t?.GetProperty("architecture",BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static);
                if(prop!=null)return prop.GetValue(null)?.ToString();
            }
            return EditorUserBuildSettings.GetPlatformSettings("OSXUniversal","Architecture");
        }
        static string Variant(BuildTarget target)
        {
            if(target==BuildTarget.StandaloneWindows64)return "windows-x64";
            if(target==BuildTarget.StandaloneLinux64)return "linux-x64";
            if(target!=BuildTarget.StandaloneOSX)return null;
            switch(MacTarget())
            {
                case "ARM64":return "mac-arm64";
                case "x64":return "mac-x64";
                default:return "mac-universal";
            }
        }
        static string Encoder(string variant)=>variant=="windows-x64"?"ffmpeg.exe":"ffmpeg";
        static string Digest(string variant)
        {
            switch(variant)
            {
                case "windows-x64":return "74DB6C184A03DBA2BDFE23E1A1F41CF5A8385BC1DE6A7A1B26DB1DC541ABEF93";
                case "linux-x64":return "0D709A0BED1A43F24CD2C420878C63AFEA4580671B6949AD19ED124572F3BC3D";
                case "mac-arm64":return "591260C945D0EEF150E3BF82B0EF988BD36A9CECC18FF05D6679617159F0A95E";
                case "mac-x64":return "7002549D5E7DE55A4E493609CE7D9EECBF94233281AFF12BDBC0D4B607DC1E05";
                case "mac-universal":return "B0C6F2E0A66DC58CD3860392868F7EDCC779E85D502F5EEF32D83888A7457CA3";
                default:throw new BuildFailedException("Unrecognised capture platform");
            }
        }
        static void Validate(string path,string hash)
        {
            if(!File.Exists(path))throw new BuildFailedException("Missing OpenZ recorder component "+path);
            using(var src=File.OpenRead(path))
            using(var sha=SHA256.Create())
                if(hash!=BitConverter.ToString(sha.ComputeHash(src)).Replace("-",""))
                    throw new BuildFailedException("Incorrect recorder binary "+path);
        }
        public override void PrepareForBuild(BuildPlayerContext context)
        {
            string v=Variant(context.BuildPlayerOptions.target);
            if(v==null)return;
            string file=Encoder(v);
            string source=Path.Combine(Root,v,file);
            Validate(source,Digest(v));
            context.AddAdditionalPathToStreamingAssets(source,"Recorder/"+file);
            foreach(string note in new[]{"COPYING.txt","NOTICE.txt","IMAGEIO.txt"})
                context.AddAdditionalPathToStreamingAssets(Path.Combine(Root,note),"Recorder/"+note);
        }
        public void OnPostprocessBuild(BuildReport report)
        {
            var target=report.summary.platform;
            string v=Variant(target);
            if(v==null)return;
            string output=Path.GetFullPath(report.summary.outputPath);
            bool mac=target==BuildTarget.StandaloneOSX;
            string data=mac ? Path.Combine(output,"Contents","Resources","Data")
                            : Path.Combine(Path.GetDirectoryName(output),Path.GetFileNameWithoutExtension(output)+"_Data");
            string kit=Path.Combine(data,"StreamingAssets","Recorder");
            Validate(Path.Combine(kit,Encoder(v)),Digest(v));
            if(mac)
            {
                string plugins=Path.Combine(output,"Contents","PlugIns");
                if(!Directory.Exists(plugins))plugins=Path.Combine(output,"Contents","Plugins");
                if(!Directory.Exists(plugins)||Directory.GetFiles(plugins,"libOpenZCapture.dylib",SearchOption.AllDirectories).Length!=1)
                    throw new BuildFailedException("Missing Mac recorder plug-in");
            }
            else
            {
                string native=Path.Combine(data,"Plugins","x86_64");
                if(target==BuildTarget.StandaloneWindows64)
                    Validate(Path.Combine(native,"OpenZCapture.dll"),"6436FE23DEFABCFA5DFB7CEBB5CAC25E550DFD960A46642F654593E18A5D031F");
                else Validate(Path.Combine(native,"libOpenZCapture.so"),"254E93E5F7B3B6887C0A5D7E3AB7A01231F28E94F7AFB5995C636E413F1FBD24");
            }
            Debug.Log("[OZRec] Recorder and encoder verified for "+v);
        }
    }
}
