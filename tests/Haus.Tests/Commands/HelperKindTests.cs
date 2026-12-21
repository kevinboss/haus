using Haus.Commands.Helper;

namespace Haus.Tests.Commands;

public sealed class HelperKindTests
{
    [Theory]
    [InlineData("input_boolean.bedtime")]
    [InlineData("input_select.mode")]
    [InlineData("counter.visits")]
    [InlineData("timer.laundry")]
    public void Helper_domains_pass(string entityId) => Assert.Null(HelperKinds.Validate(entityId));

    [Theory]
    [InlineData("light.kitchen")]
    [InlineData("sun.sun")]
    public void Other_domains_are_not_helpers(string entityId) =>
        Assert.Equal(
            $"{entityId} is not a helper. Run `haus helper list` to see them.",
            HelperKinds.Validate(entityId)
        );

    [Fact]
    public void A_domain_alone_is_not_an_entity_id() =>
        Assert.Equal(
            "input_boolean is not an entity ID. Entity IDs look like light.kitchen.",
            HelperKinds.Validate("input_boolean")
        );
}
