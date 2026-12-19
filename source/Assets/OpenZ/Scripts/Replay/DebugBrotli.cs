using System;
using System.IO;
using System.Runtime.InteropServices;

namespace OpenZ.Replay
{
    public static class DebugBrotli
    {
        public const string FolderName = "DebugBrotli";
        public const string EncoderName = "brotlienc.dll";
        public const string DecoderName = "brotlidec.dll";

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        delegate UIntPtr MaxCompressedSize(UIntPtr length);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        delegate int Compress(int quality, int window, int mode, UIntPtr inputLength, byte[] input,
            ref UIntPtr outputLength, [Out] byte[] output);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        delegate int Decompress(UIntPtr inputLength, byte[] input, ref UIntPtr outputLength, [Out] byte[] output);

        [DllImport("kernel32", CharSet = CharSet.Unicode, ExactSpelling = true)]
        static extern IntPtr LoadLibraryExW(string file, IntPtr reserved, uint flags);

        [DllImport("kernel32", ExactSpelling = true)]
        static extern IntPtr GetProcAddress(IntPtr module, string symbol);

        [DllImport("kernel32", ExactSpelling = true)]
        static extern bool FreeLibrary(IntPtr module);

        // One stream per match. Feed batches from a single background writer, without a
        // full-size uncompressed staging file or a separate Brotli dictionary per batch.
        internal sealed class Encoder : IDisposable
        {
            [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
            delegate IntPtr Create(IntPtr alloc, IntPtr free, IntPtr opaque);
            [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
            delegate int Parameter(IntPtr state, int key, uint value);
            [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
            delegate int Process(IntPtr state, int operation, ref UIntPtr available, ref IntPtr input,
                ref UIntPtr room, ref IntPtr output, IntPtr total);
            [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
            delegate int Finished(IntPtr state);
            [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
            delegate void Destroy(IntPtr state);

            readonly Stream destination;
            readonly System.IO.Compression.BrotliStream managed;
            readonly byte[] buffer = new byte[65536];
            readonly Process process;
            readonly Finished finished;
            readonly Destroy destroy;
            IntPtr library, state;

            internal Encoder(string directory, Stream destination)
            {
                this.destination = destination;
                library = Load(directory, EncoderName);
                if (library == IntPtr.Zero)
                {
                    managed = new System.IO.Compression.BrotliStream(destination, System.IO.Compression.CompressionLevel.Optimal, true);
                    return;
                }
                try
                {
                    T Function<T>(string name) where T : Delegate =>
                        Marshal.GetDelegateForFunctionPointer<T>(GetProcAddress(library, "BrotliEncoder" + name));
                    process = Function<Process>("CompressStream");
                    finished = Function<Finished>("IsFinished");
                    destroy = Function<Destroy>("DestroyInstance");
                    state = Function<Create>("CreateInstance")(IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
                    if (state == IntPtr.Zero || Function<Parameter>("SetParameter")(state, 1, 6) == 0)
                        throw new IOException("Unable to initialize the Debug Brotli encoder.");
                }
                catch { Dispose(); throw; }
            }

            internal void Append(MemoryStream block, bool last)
            {
                var bytes = block.GetBuffer();
                if (managed != null)
                {
                    managed.Write(bytes, 0, (int)block.Length);
                    return;
                }
                var source = GCHandle.Alloc(bytes, GCHandleType.Pinned);
                var target = GCHandle.Alloc(buffer, GCHandleType.Pinned);
                try
                {
                    var input = source.AddrOfPinnedObject();
                    var available = (UIntPtr)(uint)block.Length;
                    do
                    {
                        var output = target.AddrOfPinnedObject();
                        var room = (UIntPtr)(uint)buffer.Length;
                        if (process(state, last ? 2 : 0, ref available, ref input, ref room, ref output, IntPtr.Zero) == 0)
                            throw new IOException("Debug match compression failed.");
                        destination.Write(buffer, 0, buffer.Length - (int)room.ToUInt32());
                    } while (available != UIntPtr.Zero || last && finished(state) == 0);
                }
                finally { target.Free(); source.Free(); }
            }

            public void Dispose()
            {
                managed?.Dispose();
                if (state != IntPtr.Zero) { destroy(state); state = IntPtr.Zero; }
                if (library != IntPtr.Zero) { FreeLibrary(library); library = IntPtr.Zero; }
            }
        }

        internal static bool TryCompress(string directory, byte[] input, int length, out ArraySegment<byte> packed)
        {
            packed = default;
            IntPtr library = Load(directory, EncoderName);
            if (library == IntPtr.Zero) return false;
            try
            {
                IntPtr sizeAddress = GetProcAddress(library, "BrotliEncoderMaxCompressedSize");
                IntPtr compressAddress = GetProcAddress(library, "BrotliEncoderCompress");
                if (sizeAddress == IntPtr.Zero || compressAddress == IntPtr.Zero) return false;
                var inputLength = (UIntPtr)(uint)length;
                var size = Marshal.GetDelegateForFunctionPointer<MaxCompressedSize>(sizeAddress);
                var limit = size(inputLength);
                if (limit == UIntPtr.Zero || limit.ToUInt64() > int.MaxValue) return false;
                var output = new byte[(int)limit.ToUInt64()];
                var compress = Marshal.GetDelegateForFunctionPointer<Compress>(compressAddress);
                if (compress(6, 22, 0, inputLength, input, ref limit, output) == 0) return false;
                packed = new ArraySegment<byte>(output, 0, (int)limit.ToUInt64());
                return true;
            }
            finally { FreeLibrary(library); }
        }

        internal static Stream OpenAnalysis(string directory, byte[] packed)
        {
            IntPtr library = Load(directory, DecoderName);
            if (library == IntPtr.Zero)
                return new System.IO.Compression.BrotliStream(new MemoryStream(packed), System.IO.Compression.CompressionMode.Decompress);
            try
            {
                var address = GetProcAddress(library, "BrotliDecoderDecompress");
                if (address == IntPtr.Zero) throw new InvalidDataException("Missing Brotli decoder.");
                var decode = Marshal.GetDelegateForFunctionPointer<Decompress>(address);
                for (int size = 1 << 20; size <= 128 << 20; size *= 2)
                {
                    var buffer = new byte[size];
                    var length = (UIntPtr)(uint)size;
                    if (decode((UIntPtr)(uint)packed.Length, packed, ref length, buffer) == 1)
                        return new MemoryStream(buffer, 0, (int)length, false);
                }
                throw new InvalidDataException("Invalid or oversized recording.");
            }
            finally { FreeLibrary(library); }
        }

        internal static bool TryDecompress(string directory, byte[] packed, byte[] raw)
        {
            IntPtr library = Load(directory, DecoderName);
            if (library == IntPtr.Zero) return false;
            try
            {
                IntPtr address = GetProcAddress(library, "BrotliDecoderDecompress");
                if (address == IntPtr.Zero) return false;
                var decode = Marshal.GetDelegateForFunctionPointer<Decompress>(address);
                var length = (UIntPtr)(uint)raw.Length;
                if (decode((UIntPtr)(uint)packed.Length, packed, ref length, raw) != 1 ||
                    length.ToUInt64() != (ulong)raw.Length)
                    throw new InvalidDataException("Invalid replay Brotli payload.");
                return true;
            }
            finally { FreeLibrary(library); }
        }

        static IntPtr Load(string directory, string name)
        {
            if (string.IsNullOrEmpty(directory) || !RuntimeInformation.IsOSPlatform(OSPlatform.Windows)) return IntPtr.Zero;
            string path = Path.GetFullPath(Path.Combine(directory, name));
            // Resolve dependencies from the library's own directory and Windows' standard library paths.
            return File.Exists(path) ? LoadLibraryExW(path, IntPtr.Zero, 0x100 | 0x1000) : IntPtr.Zero;
        }
    }
}
