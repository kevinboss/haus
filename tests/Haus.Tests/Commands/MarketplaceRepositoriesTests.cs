using Haus.Commands.Marketplace;
using Haus.HassClient;

namespace Haus.Tests.Commands;

public sealed class MarketplaceRepositoriesTests
{
    private static MarketplaceRepository Repository(string id, string fullName) =>
        new(
            Id: id,
            FullName: fullName,
            Name: null,
            Category: "integration",
            Description: null,
            Domain: null,
            Installed: true,
            InstalledVersion: "v1.0.0",
            AvailableVersion: "v1.0.0",
            PendingUpgrade: false,
            Custom: false,
            Stars: 0,
            Status: "installed"
        );

    private static readonly MarketplaceRepository[] All =
    [
        Repository("605635573", "frenck/spook"),
        Repository("1158625807", "Lextum/hacs_wwz"),
    ];

    [Theory]
    [InlineData("frenck/spook", "605635573")]
    [InlineData("lextum/HACS_WWZ", "1158625807")]
    [InlineData("1158625807", "1158625807")]
    [InlineData("frenck/nothing", null)]
    public void Find_takes_the_full_name_in_any_case_or_the_ID(string repository, string? id) =>
        Assert.Equal(id, MarketplaceRepositories.Find(All, repository)?.Id);

    [Theory]
    [InlineData("https://github.com/frenck/spook", "frenck/spook")]
    [InlineData("https://github.com/frenck/spook/", "frenck/spook")]
    [InlineData("https://github.com/frenck/spook.git", "frenck/spook")]
    [InlineData("https://github.com/frenck", null)]
    [InlineData("https://github.com/frenck/spook/tree/main", null)]
    [InlineData("https://gitlab.com/frenck/spook", null)]
    [InlineData("frenck/spook", null)]
    public void Full_name_from_url_accepts_GitHub_repository_URLs_only(
        string url,
        string? expected
    ) => Assert.Equal(expected, MarketplaceRepositories.FullNameFromUrl(url));
}
