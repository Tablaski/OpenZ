#if (UNITY_STANDALONE_WIN || UNITY_STANDALONE_OSX || UNITY_STANDALONE_LINUX) && !UNITY_EDITOR
using System;
using System.Runtime.InteropServices;
using System.Threading;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;

namespace OpenZ
{
    // Single producer. Keep the readback alive until the synchronous native call returns.
    public static class OzFrameTransfer
    {
        [DllImport("OpenZCapture",CallingConvention=CallingConvention.Cdecl)]
        static extern int OzVideo(IntPtr packet, int copies);
#if UNITY_STANDALONE_WIN
                                                                               
        // Begin, Finish or Dispose. After Begin it holds the persistent slot
        // until Finish reports its result, or until Dispose joins the worker.
        public sealed class CopyWorker : IDisposable
        {
            readonly AutoResetEvent wake=new AutoResetEvent(false);
            readonly Thread worker;
            int state; // 0 idle, 1 copying, 2 completed
            volatile bool stop;
            IntPtr pixels;
            int ticks,result;
            long time;

            public CopyWorker()
            {
                try
                {
                    worker=new Thread(Run){Name="OpenZ frame copy",IsBackground=true};
                    worker.Start();
                }
                catch {wake.Dispose();throw;}
            }
            public bool Pending=>Volatile.Read(ref state)!=0;
            public unsafe void Begin(NativeArray<byte> bytes,int copies)
            {
                if(Pending || stop || bytes.Length!=3840*2160*3/2 || copies<1)
                    throw new InvalidOperationException("Bad recorder slot");
                pixels=(IntPtr)NativeArrayUnsafeUtility.GetUnsafeReadOnlyPtr(bytes);
                ticks=copies;
                Volatile.Write(ref state,1);
                wake.Set();
            }
            public bool Finish(out int copies,out int code,out long elapsed)
            {
                copies=code=0;elapsed=0;
                if(Volatile.Read(ref state)!=2)return false;
                copies=ticks;code=result;elapsed=time;
                pixels=IntPtr.Zero;
                Volatile.Write(ref state,0);
                return true;
            }
            void Run()
            {
                for(;;)
                {
                    wake.WaitOne();
                    if(stop)return;
                    if(Volatile.Read(ref state)!=1)continue;
                    long start=System.Diagnostics.Stopwatch.GetTimestamp();
                    // OzVideo only tries a slot and copies the bytes. It never
                    // waits for a pipe or for encoder progress.
                    try {result=OzVideo(pixels,ticks);}
                    catch(Exception){result=-1;}
                    time=System.Diagnostics.Stopwatch.GetTimestamp()-start;
                    Volatile.Write(ref state,2);
                }
            }
            public void Dispose()
            {
                if(stop)return;
                stop=true;
                wake.Set();
                worker.Join();
                pixels=IntPtr.Zero;
                wake.Dispose();
            }
        }
#endif
        public static unsafe int Send(NativeArray<byte> bytes,int copies)
        {
            if(bytes.Length!=3840*2160*3/2 || copies<1)return -1;
            return OzVideo((IntPtr)NativeArrayUnsafeUtility.GetUnsafeReadOnlyPtr(bytes),copies);
        }
    }
}
#endif
