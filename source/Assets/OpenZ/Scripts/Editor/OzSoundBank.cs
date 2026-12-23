// OpenZ, Unity 6 desktop. Keep FMOD's entire input file below the 32-bit file limit.
// The VideoPlayer reads the original stream. Nothing is re-encoded or downsampled.
using System;
using System.IO;
using System.Text;
using System.Collections.Generic;
using System.Security.Cryptography;

namespace OpenZ.EditorTools
{
    internal static class OzSoundBank
    {
        const string Original = "resources.resource", Dedicated = "ozsounds1.resource";
        const long Limit = 1L << 31;
        static void Check(bool good, string why)
        {
            if (!good) throw new InvalidDataException("OpenZ sound bank: " + why);
        }
        static long Big(BinaryReader r, int width)
        {
            long n = 0;
            while (width-- > 0) n = checked(n * 256 + r.ReadByte());
            return n;
        }
        static long Align(long n, int by) => (n + by - 1) & ~(by - 1L);
        static byte[] HashPrefix(Stream s, long count)
        {
            s.Position = 0;
            byte[] buf = new byte[1<<20];
            using (var h = SHA256.Create())
            {
                while (count > 0)
                {
                    int n = s.Read(buf, 0, (int)Math.Min(buf.Length, count));
                    Check(n > 0, "truncated audio");
                    h.TransformBlock(buf, 0, n, buf, 0);
                    count -= n;
                }
                h.TransformFinalBlock(buf, 0, 0);
                return h.Hash;
            }
        }

        // Parse just the object table and class 83 payloads. Refuse an unfamiliar
        // layout instead of blindly replacing path strings inside unrelated objects.
        static List<long> Inspect(string path, FileStream payload, string source, out long end)
        {
            var names = new HashSet<string>();
            var paths = new List<long>();
            var spans = new SortedDictionary<long,long>();
            using (var f = File.OpenRead(path))
            using (var r = new BinaryReader(f))
            using (var bank = new BinaryReader(payload, Encoding.UTF8, true))
            {
                f.Position = 8;
                Check(Big(r,4)==22, "unexpected serialization version");
                f.Position=16;
                Check(r.ReadByte()==0, "expected little endian");
                f.Position=20;
                long length=Big(r,4), size=Big(r,8), data=Big(r,8);
                Check(size==f.Length && length>0 && data>=48+length && data<size, "header");
                f.Position=48;
                while (r.ReadByte()!=0) Check(f.Position<140, "engine version");
                int platform=r.ReadInt32();
                Check((platform==19 || platform==24 || platform==2) && !r.ReadBoolean(), "unexpected target or type tree");
                int typeCount=r.ReadInt32();
                Check(typeCount>0 && typeCount<2048, "type count");
                var types=new int[typeCount];
                for(int i=0;i<types.Length;i++)
                {
                    types[i]=r.ReadInt32();
                    f.Position+=19+(types[i]==114?16:0);
                }
                int count=r.ReadInt32();
                Check(count>0 && count<=length/24, "object count");
                long entry=Align(f.Position,4);
                for (int i=0;i<count;i++,entry+=24)
                {
                    f.Position=entry+8;
                    long at=checked(data+r.ReadInt64());
                    long until=checked(at+r.ReadUInt32());
                    int type=r.ReadInt32();
                    Check(at>=data && until<=size && type>=0 && type<types.Length, "object bounds");
                    if (types[type]!=83) continue;
                    f.Position=at;
                    int len=r.ReadInt32();
                    Check(len>0 && len<4096 && at+len+4<until, "audio name");
                    string name=Encoding.UTF8.GetString(r.ReadBytes(len));
                    names.Add(name);
                    f.Position=Align(f.Position,4)+32;
                    Check(r.ReadInt32()==source.Length && Align(f.Position+source.Length,4)+20==until, "unexpected stream layout "+name);
                    paths.Add(f.Position);
                    Check(Encoding.ASCII.GetString(r.ReadBytes(source.Length))==source, "unexpected stream "+name);
                    f.Position=until-20;
                    long offset=r.ReadInt64(), bytes=r.ReadInt64();
                    Check(bytes>=60 && offset>=0 && offset<=payload.Length-bytes && offset+bytes<Limit, "audio range "+name);
                    payload.Position=offset;
                    Check(bank.ReadUInt32()==0x35425346, "missing FSB5 "+name);
                    int version=bank.ReadInt32();
                    Check(version==1 && bank.ReadInt32()==1, "unexpected bank "+name);
                    long stored=60L+bank.ReadUInt32()+bank.ReadUInt32()+bank.ReadUInt32();
                    Check(stored==bytes, "bad FSB5 length "+name);
                    if (spans.TryGetValue(offset,out long old)) Check(old==bytes, "overlap");
                    spans[offset]=bytes;
                }
            }
            end=0;
            foreach(var pair in spans)
            {
                Check(pair.Key==Align(end,16), "audio and video interleaved or clip missing");
                end=pair.Key+pair.Value;
            }
            Check(paths.Count>=3626, "OpenZ 1.7 audio inventory incomplete");
            foreach(string name in new[]{"M1_menu_Servo_Sergeant","M1_menu_Brass_Tactics","zod_menu_greeting","sd_ui_hover","sd_ui_click_a"})
                Check(names.Contains(name), "required clip absent "+name);
            return paths;
        }

        public static string Pack(string data, string evidence)
        {
            string table=Path.Combine(data,"resources.assets"), original=Path.Combine(data,Original);
            string audio=Path.Combine(data,Dedicated);
            Check(Original.Length==Dedicated.Length && !File.Exists(audio), "unexpected bank destination");
            Directory.CreateDirectory(evidence);
            string backup=Path.Combine(evidence,"resources.assets.before");
            string next=table+".banktmp";
            Check(!File.Exists(backup) && !File.Exists(next), "already processed");
            using(var src=File.OpenRead(original))
            {
                var fields=Inspect(table,src,Original,out long bytes);
                var hash=HashPrefix(src,bytes);
                using(var output=new FileStream(audio,FileMode.CreateNew,FileAccess.Write))
                {
                    src.Position=0;
                    var buf=new byte[1<<20];
                    while(output.Position<bytes)
                    {
                        int n=src.Read(buf,0,(int)Math.Min(bytes-output.Position,buf.Length));
                        Check(n>0,"source truncated");
                        output.Write(buf,0,n);
                    }
                    output.Flush(true);
                }
                // Never edit Unity's incremental staging files through a hard link.
                File.Copy(table,next,false);
                using(var f=new FileStream(next,FileMode.Open,FileAccess.Write))
                {
                    var path=Encoding.ASCII.GetBytes(Dedicated);
                    foreach(long pos in fields) { f.Position=pos; f.Write(path,0,path.Length); }
                    f.Flush(true);
                }
                using(var dest=File.OpenRead(audio))
                {
                    Check(dest.Length==bytes && Convert.ToBase64String(HashPrefix(dest,bytes))==Convert.ToBase64String(hash),"payload mismatch");
                    var verified=Inspect(next,dest,Dedicated,out long end);
                    Check(verified.Count==fields.Count && end==bytes, "reference mismatch");
                }
                File.Replace(next,table,backup);
                return $"Audio: {fields.Count} verified FSB5 clips in {Dedicated} ({bytes} bytes, SHA256 {BitConverter.ToString(hash).Replace("-","")}). Video bytes unchanged.";
            }
        }
        public static string Preflight(string folder)
        {
            using(var f=File.OpenRead(Path.Combine(folder,Original)))
            {
                var fields=Inspect(Path.Combine(folder,"resources.assets"),f,Original,out long end);
                return fields.Count+" clips, "+end+" bytes";
            }
        }
    }
}
