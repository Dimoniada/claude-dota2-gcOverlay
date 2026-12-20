using System.Security.Cryptography;
using GcOverlay.Core.Settings;

namespace GcOverlay.Core.Tests.Settings;

public class DpapiSecretProtectorTests
{
    private readonly DpapiSecretProtector _protector = new();

    [Fact]
    public void Dpapi_round_trip()
    {
        var protectedText = _protector.Protect("my-secret-key");

        Assert.NotEqual("my-secret-key", protectedText);
        Assert.DoesNotContain("my-secret-key", protectedText);
        Assert.Equal("my-secret-key", _protector.Unprotect(protectedText));
    }

    [Fact]
    public void Dpapi_rejects_foreign_blob()
    {
        var otherEntropy = Convert.ToBase64String(ProtectedData.Protect(
            "x"u8.ToArray(), "someone-else"u8.ToArray(), DataProtectionScope.CurrentUser));

        Assert.Null(_protector.Unprotect("not base64 at all!"));
        Assert.Null(_protector.Unprotect(Convert.ToBase64String(RandomNumberGenerator.GetBytes(64))));
        Assert.Null(_protector.Unprotect(otherEntropy));
    }
}
