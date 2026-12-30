namespace ClipFlow.Core;

/// <summary>Transforms content on its way to and from disk.</summary>
public interface IProtector
{
    string Protect(string plain);
    string Unprotect(string stored);
    byte[] Protect(byte[] plain);
    byte[] Unprotect(byte[] stored);
}

public sealed class PlainProtector : IProtector
{
    public string Protect(string plain) => plain;
    public string Unprotect(string stored) => stored;
    public byte[] Protect(byte[] plain) => plain;
    public byte[] Unprotect(byte[] stored) => stored;
}
