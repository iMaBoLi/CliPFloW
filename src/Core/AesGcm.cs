using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace ClipFlow.Core;

/// <summary>AES-GCM through Windows CNG; .NET Framework has no managed version.</summary>
internal static class AesGcm
{
    public static byte[] Run(byte[] key, byte[] nonce, byte[] input, byte[] tag, bool encrypt)
    {
        IntPtr algorithm = IntPtr.Zero, handle = IntPtr.Zero;
        var pins = new[] { GCHandle.Alloc(nonce, GCHandleType.Pinned), GCHandle.Alloc(tag, GCHandleType.Pinned) };
        try
        {
            Check(BCryptOpenAlgorithmProvider(out algorithm, "AES", null, 0));
            var mode = System.Text.Encoding.Unicode.GetBytes("ChainingModeGCM\0");
            Check(BCryptSetProperty(algorithm, "ChainingMode", mode, mode.Length, 0));
            Check(BCryptGenerateSymmetricKey(algorithm, out handle, IntPtr.Zero, 0, key, key.Length, 0));
            var info = new AuthInfo
            {
                Size = Marshal.SizeOf<AuthInfo>(), Version = 1,
                Nonce = pins[0].AddrOfPinnedObject(), NonceLength = nonce.Length,
                Tag = pins[1].AddrOfPinnedObject(), TagLength = tag.Length
            };
            var output = new byte[input.Length];
            // An empty array must still be a valid pointer, or CNG only reports the size.
            var target = output.Length == 0 ? new byte[1] : output;
            Check(encrypt
                ? BCryptEncrypt(handle, input, input.Length, ref info, null, 0, target, output.Length, out _, 0)
                : BCryptDecrypt(handle, input, input.Length, ref info, null, 0, target, output.Length, out _, 0));
            return output;
        }
        finally
        {
            if (handle != IntPtr.Zero) BCryptDestroyKey(handle);
            if (algorithm != IntPtr.Zero) BCryptCloseAlgorithmProvider(algorithm, 0);
            foreach (var pin in pins) pin.Free();
        }
    }

    private static void Check(uint status)
    {
        if (status != 0) throw new CryptographicException($"AES-GCM failed (0x{status:X8})");
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct AuthInfo
    {
        public int Size, Version;
        public IntPtr Nonce; public int NonceLength;
        public IntPtr AuthData; public int AuthDataLength;
        public IntPtr Tag; public int TagLength;
        public IntPtr MacContext; public int MacContextLength;
        public int AadLength;
        public long DataLength;
        public int Flags;
    }

    [DllImport("bcrypt.dll", CharSet = CharSet.Unicode)]
    private static extern uint BCryptOpenAlgorithmProvider(out IntPtr algorithm, string id, string? implementation, int flags);
    [DllImport("bcrypt.dll", CharSet = CharSet.Unicode)]
    private static extern uint BCryptSetProperty(IntPtr target, string property, byte[] value, int size, int flags);
    [DllImport("bcrypt.dll")]
    private static extern uint BCryptGenerateSymmetricKey(IntPtr algorithm, out IntPtr key, IntPtr keyObject, int objectSize, byte[] secret, int secretSize, int flags);
    [DllImport("bcrypt.dll")]
    private static extern uint BCryptEncrypt(IntPtr key, byte[] input, int inputSize, ref AuthInfo info, byte[]? iv, int ivSize, byte[] output, int outputSize, out int written, int flags);
    [DllImport("bcrypt.dll")]
    private static extern uint BCryptDecrypt(IntPtr key, byte[] input, int inputSize, ref AuthInfo info, byte[]? iv, int ivSize, byte[] output, int outputSize, out int written, int flags);
    [DllImport("bcrypt.dll")]
    private static extern uint BCryptDestroyKey(IntPtr key);
    [DllImport("bcrypt.dll")]
    private static extern uint BCryptCloseAlgorithmProvider(IntPtr algorithm, int flags);
}
