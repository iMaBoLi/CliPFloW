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
        new(Rfc2898DeriveBytes.Pbkdf2(password, salt, 600_000, HashAlgorithmName.SHA256, 32));

    public static AesProtector Open(string directory)
    {
        var path = Path.Combine(directory, "key.bin");
        if (File.Exists(path))
            return new(ProtectedData.Unprotect(File.ReadAllBytes(path), null, DataProtectionScope.CurrentUser));
        var key = RandomNumberGenerator.GetBytes(32);
        Directory.CreateDirectory(directory);
        File.WriteAllBytes(path, ProtectedData.Protect(key, null, DataProtectionScope.CurrentUser));
        return new(key);
    }

    public string Protect(string plain) => Convert.ToBase64String(Protect(Encoding.UTF8.GetBytes(plain)));
    public string Unprotect(string stored) => Encoding.UTF8.GetString(Unprotect(Convert.FromBase64String(stored)));

    public byte[] Protect(byte[] plain)
    {
        var output = new byte[NonceSize + TagSize + plain.Length];
        RandomNumberGenerator.Fill(output.AsSpan(0, NonceSize));
        using var aes = new AesGcm(_key, TagSize);
        aes.Encrypt(output.AsSpan(0, NonceSize), plain, output.AsSpan(NonceSize + TagSize), output.AsSpan(NonceSize, TagSize));
        return output;
    }

    public byte[] Unprotect(byte[] stored)
    {
        if (stored.Length < NonceSize + TagSize) throw new CryptographicException("data too short");
        var plain = new byte[stored.Length - NonceSize - TagSize];
        using var aes = new AesGcm(_key, TagSize);
        aes.Decrypt(stored.AsSpan(0, NonceSize), stored.AsSpan(NonceSize + TagSize), stored.AsSpan(NonceSize, TagSize), plain);
        return plain;
    }
}
