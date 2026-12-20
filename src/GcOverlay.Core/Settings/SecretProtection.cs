using System.Security.Cryptography;
using System.Text;

namespace GcOverlay.Core.Settings;

/// <summary>Encrypts keys for the settings file.</summary>
public interface ISecretProtector
{
    string Protect(string plain);

    /// <summary>The plain text, or null when the text can't be decrypted (e.g. it was saved by another Windows user).</summary>
    string? Unprotect(string protectedText);
}

/// <summary>Windows DPAPI for the current user: only this Windows account can read the keys back.</summary>
public sealed class DpapiSecretProtector : ISecretProtector
{
    private static readonly byte[] Entropy = "GcOverlay.v1"u8.ToArray();

    public string Protect(string plain) =>
        Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(plain), Entropy, DataProtectionScope.CurrentUser));

    public string? Unprotect(string protectedText)
    {
        try
        {
            return Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(protectedText), Entropy, DataProtectionScope.CurrentUser));
        }
        catch (Exception e) when (e is CryptographicException or FormatException)
        {
            return null;
        }
    }
}
