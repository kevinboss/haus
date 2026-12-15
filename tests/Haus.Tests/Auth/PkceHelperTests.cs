using Haus.Auth;

namespace Haus.Tests.Auth;

public sealed class PkceHelperTests
{
    [Fact]
    public void Code_challenge_matches_the_rfc_7636_example()
    {
        var challenge = PkceHelper.ComputeCodeChallenge(
            "dBjftJeZ4CVP-mB92K27uhbUJU1p1r_wW1gFWFOEjXk"
        );

        Assert.Equal("E9Melhoa2OwvFrEMTJguCHaoeK1t8URWbuGJSstw-cM", challenge);
    }

    [Fact]
    public void Code_verifier_is_url_safe_and_long_enough_for_pkce()
    {
        var verifier = PkceHelper.GenerateCodeVerifier();

        Assert.Matches("^[A-Za-z0-9_-]{43}$", verifier);
        Assert.NotEqual(verifier, PkceHelper.GenerateCodeVerifier());
    }
}
