using System.Security.Cryptography;
using System.Text;

namespace ClipFlow.Core;

/// <summary>AES-256-GCM. The key is stored wrapped by Windows DPAPI for the current user.</summary>
public sealed class AesProtector : IProtector
{
    private const int NonceSize = 12, TagSize = 16;
    private readonly byte[] _key;

    private AesProtector(byte[] key) => _key = key;

    /// <summary>Key from a password, for backup files that must open on another computer.</summary>
    public static AesProtector FromPassword(string password, byte[] salt) =>
        new(Derive(password, salt));

    public static AesProtector Open(string directory)
    {
        var path = Path.Combine(directory, "key.bin");
        if (File.Exists(path))
            return new(ProtectedData.Unprotect(File.ReadAllBytes(path), null, DataProtectionScope.CurrentUser));
        var key = Compat.Random(32);
        Directory.CreateDirectory(directory);
        File.WriteAllBytes(path, ProtectedData.Protect(key, null, DataProtectionScope.CurrentUser));
        return new(key);
    }

    public string Protect(string plain) => Convert.ToBase64String(Protect(Encoding.UTF8.GetBytes(plain)));
    public string Unprotect(string stored) => Encoding.UTF8.GetString(Unprotect(Convert.FromBase64String(stored)));

    public byte[] Protect(byte[] plain)
    {
        var nonce = Compat.Random(NonceSize);
        var tag = new byte[TagSize];
        var cipher = AesGcm.Run(_key, nonce, plain, tag, encrypt: true);
        var output = new byte[NonceSize + TagSize + plain.Length];
        nonce.CopyTo(output, 0);
        tag.CopyTo(output, NonceSize);
        cipher.CopyTo(output, NonceSize + TagSize);
        return output;
    }

    public byte[] Unprotect(byte[] stored)
    {
        if (stored.Length < NonceSize + TagSize) throw new CryptographicException("data too short");
        return AesGcm.Run(_key, stored.Slice(0, NonceSize), stored.Slice(NonceSize + TagSize), stored.Slice(NonceSize, TagSize), encrypt: false);
    }

    private static byte[] Derive(string password, byte[] salt)
    {
        using var kdf = new Rfc2898DeriveBytes(password, salt, 600_000, HashAlgorithmName.SHA256);
        return kdf.GetBytes(32);
    }
}
