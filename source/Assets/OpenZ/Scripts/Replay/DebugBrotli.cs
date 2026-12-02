using System;
using System.IO;
using System.Runtime.InteropServices;

namespace OpenZ.Replay
{
    public static class DebugBrotli
    {
        public const string FolderName = "DebugBrotli";
        public const string EncoderName = "brotlienc.dll";

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        delegate UIntPtr MaxCompressedSize(UIntPtr length);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        delegate int Compress(int quality, int window, int mode, UIntPtr inputLength, byte[] input,
            ref UIntPtr outputLength, [Out] byte[] output);

        [DllImport("kernel32", CharSet = CharSet.Unicode, ExactSpelling = true)]
        static extern IntPtr LoadLibraryExW(string file, IntPtr reserved, uint flags);

        [DllImport("kernel32", ExactSpelling = true)]
        static extern IntPtr GetProcAddress(IntPtr module, string symbol);

        [DllImport("kernel32", ExactSpelling = true)]
        static extern bool FreeLibrary(IntPtr module);

        internal static bool TryCompress(string directory, byte[] input, int length, out ArraySegment<byte> packed)
        {
            packed = default;
            if (string.IsNullOrEmpty(directory) || !RuntimeInformation.IsOSPlatform(OSPlatform.Windows)) return false;
            string path = Path.Combine(directory, EncoderName);
            if (!File.Exists(path)) return false;
            // Resolve the encoder's dependencies from its own directory and Windows' standard library paths.
            IntPtr library = LoadLibraryExW(path, IntPtr.Zero, 0x100 | 0x1000);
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
    }
}
