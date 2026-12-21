using Haus.Commands.Helper;

namespace Haus.Tests.Commands;

public sealed class HelperCreatorTests
{
    [Fact]
    public void An_unregistered_helper_names_itself_and_where_to_look() =>
        Assert.Equal(
            "Created input_boolean helper 'Night', but Home Assistant registered no entity for it "
                + "within five seconds. Run `haus helper list` to find it.",
            HelperCreator.NotRegistered("input_boolean", "Night", null)
        );

    [Fact]
    public void An_unregistered_helper_says_its_object_id_was_not_applied() =>
        Assert.EndsWith(
            "within five seconds, so --object-id was not applied. Run `haus helper list` to find it.",
            HelperCreator.NotRegistered("input_boolean", "Night", "night_mode")
        );
}
