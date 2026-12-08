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
