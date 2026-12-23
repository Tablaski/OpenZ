// Visual-only pose sampler shared with the stand-alone verification tool.
// Define UNITY_5_3_OR_NEWER only when compiling against real UnityEngine types.
// The console runner compiles the same interpolation path against System.Numerics.
using System;
using System.IO;
using System.Collections.Generic;
#if UNITY_5_3_OR_NEWER
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
#else
using V=System.Numerics.Vector3;
using Q=System.Numerics.Quaternion;
#endif

namespace OzPoseStudy {
    internal sealed class TrackBank {
        public const int BoneCount=8;
        public readonly string Name;
        public readonly V[] ChildRest=new V[BoneCount];
        public readonly string[] RigNames=new string[BoneCount];
        public readonly Track[] Series;
        public readonly string[] Keys;
        readonly Dictionary<int,Track> index;
        internal TrackBank(byte[] data,string actor,Func<string,int> stateHash) {
            if(data==null || data.Length<32 || data.Length>1024*1024)throw new InvalidDataException("Size");
            using(var src=new MemoryStream(data,false))
            using(var r=new BinaryReader(src)) {
                if(r.ReadUInt32()!=0x504C5A4Fu || r.ReadUInt16()!=2)throw new InvalidDataException("Header");
                int count=r.ReadUInt16();
                Name=r.ReadString();
                if(Name!=actor || count<1 || count>128)throw new InvalidDataException("Rig");
                var names=new HashSet<string>();
                for(int i=0;i<BoneCount;i++) {
                    RigNames[i]=r.ReadString();
                    if(!names.Add(RigNames[i]))throw new InvalidDataException("Duplicate bone");
                    float x=r.ReadSingle(), y=r.ReadSingle(), z=r.ReadSingle();
                    if(!(x*x+y*y+z*z<4f))throw new InvalidDataException("Length");
                    ChildRest[i]=new V(x,y,z);
                }
                Series=new Track[count]; Keys=new string[count];
                index=new Dictionary<int,Track>(count);
                for(int j=0;j<count;j++) {
                    string key=Keys[j]=r.ReadString();
                    var t=Series[j]=new Track(r);
                    index.Add(stateHash(key),t);
                }
                if(src.Position!=src.Length)throw new InvalidDataException("Tail");
            }
        }
        public bool Find(int stateHash,out Track track) {return index.TryGetValue(stateHash,out track);}
        internal sealed class Track {
            public readonly int Frames, ClassTag, LengthMask;
            public readonly float Seconds;
            readonly Q[] samples;
            readonly float[] widths;
            internal Track(BinaryReader r) {
                Frames=r.ReadUInt16(); ClassTag=r.ReadUInt16(); LengthMask=r.ReadByte(); Seconds=r.ReadSingle();
                if(Frames<2 || Frames>1024 || ClassTag>2 || !(Seconds>0 && Seconds<120) || (LengthMask&17)!=0)
                    throw new InvalidDataException("State");
                int num=Frames*BoneCount;
                if(r.BaseStream.Length-r.BaseStream.Position<8*num)throw new EndOfStreamException();
                samples=new Q[num];
                for(int i=0;i<num;i++) {
                    const float u=1f/32767f;
                    var q=new Q(r.ReadInt16()*u,r.ReadInt16()*u,r.ReadInt16()*u,r.ReadInt16()*u);
                    if(Math.Abs(Dot(q,q)-1f)>.00025f)throw new InvalidDataException("Encoding");
                    samples[i]=Normalized(q);
                }
                if(ClassTag==1) {
                    widths=new float[Frames*2];
                    for(int i=0;i<widths.Length;i++) {
                        widths[i]=r.ReadInt16()*.0001f;
                        if(Math.Abs(widths[i])>1.9f)throw new InvalidDataException("Gait width");
                    }
                }
            }
            public float Width(int leg,float phase) {
                if(widths==null)return 0;
                float p=(phase-(float)Math.Floor(phase))*(Frames-1);
                int i=(int)p;if(i>Frames-2)i=Frames-2;
                float alpha=p-i;
                i=i*2+leg;
                return widths[i]+alpha*(widths[i+2]-widths[i]);
            }
            public void Sample(float normalizedTime,bool looping,Q[] pose) {
                // Animation frame zero and the included clip-end sample both exist.
                // Never wrap a one-shot death back onto frame zero after the clip ends.
                float p=looping ? normalizedTime-(float)Math.Floor(normalizedTime) : (normalizedTime<0f?0f:normalizedTime>1f?1f:normalizedTime);
                p*=Frames-1;
                int a=(int)p;
                if(a>Frames-2)a=Frames-2;
                float alpha=p-a;
                a*=BoneCount;
                for(int i=0;i<BoneCount;i++,a++)pose[i]=Between(samples[a],samples[a+BoneCount],alpha);
            }
        }
        public static Q Between(Q u,Q v,float w) {
            // Shortest normalized chord between adjacent samples. Unity and .NET
            // both normalize their quaternion lerp and handle negative quaternion signs.
#if UNITY_5_3_OR_NEWER
            return Q.LerpUnclamped(u,v,w);
#else
            return Q.Lerp(u,v,w);
#endif
        }
        static float Dot(Q a,Q b) {return Q.Dot(a,b);}
        static Q Normalized(Q x) {
#if UNITY_5_3_OR_NEWER
            return x.normalized;
#else
            return Q.Normalize(x);
#endif
        }
    }
}
