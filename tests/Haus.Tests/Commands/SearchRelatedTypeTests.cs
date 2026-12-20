using Haus.Commands.Search;

namespace Haus.Tests.Commands;

public sealed class SearchRelatedTypeTests
{
    [Theory]
    [InlineData("light.kitchen_ceiling", "entity")]
    [InlineData("automation.morning", "automation")]
    [InlineData("script.notify_all", "script")]
    [InlineData("scene.movies", "scene")]
    [InlineData("group.downstairs", "group")]
    [InlineData("person.alex", "person")]
    [InlineData("automations.x", "entity")]
    [InlineData("01KT9AGS11SDW000CWVVDKQGJG", "config_entry")]
    [InlineData("36260f3e6bfd66a11aaeefb2b87bca36", "device")]
    [InlineData("living_room", null)]
    [InlineData("1718283941234", null)]
    [InlineData("01kt9ags11sdw000cwvvdkqgjg", null)]
    public void Type_is_detected_from_the_shape_of_the_ID(string itemId, string? expected) =>
        Assert.Equal(expected, SearchRelatedCommand.DetectType(itemId));
}
