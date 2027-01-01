using System.IO;
using System.IO.Compression;
using UnityEngine;

namespace OpenZ
{
    public sealed partial class OzCaldera
    {

        // One map at a time. No additional road objects, shadow casters or per-frame CPU work.
        void RouteAtlas()
        {
            ground.SetTexture("_RoadProfiles",Profile(level,W*8,H*8,TextureWrapMode.Clamp));
            scoria=Profile("Scoria",768,768,TextureWrapMode.Repeat);
            ground.SetTexture("_Strata",scoria);
            ground.SetTexture("_Clinker",Profile("Clinker",768,768,TextureWrapMode.Repeat));
            ground.SetTexture("_District",Profile(level+"_district",W*4,H*4,TextureWrapMode.Clamp));
        }
        Texture2D scoria;
        Texture2D Profile(string key,int x,int y,TextureWrapMode wrap)
        {
            var surface = Own(ReadProfile(key,x,y,wrap,out var pixels));
            if(key==level)circulation=pixels;
            else if(key==level+"_district")
            {
                dressing=pixels;
                if(RoundedBanks)
                {
                    coast=new byte[x*y];
                    for(int k=0;k<coast.Length;k++)coast[k]=pixels[4*k+3];
                }
            }
            return surface;
        }

        internal static Texture2D ReadProfile(string key,int x,int y,TextureWrapMode wrap,out byte[] pixels)
        {
            var data=Resources.Load<TextAsset>("OpenZ/Maps/"+key+"_route");
            if (!data) throw new InvalidDataException("Missing road profile "+key);
            using (var stream=new MemoryStream(data.bytes,false))
            using (var reader=new BinaryReader(stream))
            {
                if(reader.ReadUInt32()!=0x32525a4f || reader.ReadInt32()!=x || reader.ReadInt32()!=y)
                    throw new InvalidDataException("Unexpected road dimensions "+key);
                pixels=new byte[x*y*4];
                using(var packed=new DeflateStream(stream,CompressionMode.Decompress))
                {
                    for(int i=0;i<pixels.Length;)
                    {
                        int n=packed.Read(pixels,i,pixels.Length-i);
                        if(n==0) throw new EndOfStreamException("Short road profile "+key);
                        i+=n;
                    }
                    if(packed.ReadByte()>=0) throw new InvalidDataException("Extra road data "+key);
                }
                var surface=new Texture2D(x,y,TextureFormat.RGBA32,true,true)
                    {name=key+" land profiles",wrapMode=wrap,anisoLevel=4,filterMode=FilterMode.Trilinear};
                surface.SetPixelData(pixels,0);
                surface.Apply(true,true);
                return surface;
            }
        }
        bool NearRamp(int x,int y)
        {
            if(span==null)return false;
            for(int j=y-3;j<=y+3;j++)
            for(int i=x-3;i<=x+3;i++)
                if(Deck(i,j)!=0) return true;
            return false;
        }
    }
}
