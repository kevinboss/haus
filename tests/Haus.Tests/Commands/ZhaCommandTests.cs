using Haus.Commands.Zha;
using Haus.HassClient;

namespace Haus.Tests.Commands;

public sealed class ZhaCommandTests
{
    [Fact]
    public void Member_parser_defaults_endpoint_to_one_and_normalizes_ieee()
    {
        var (members, error) = ZhaMemberParser.ParseAll(["00-0D-6F-00-05-7D-2D-34"]);

        Assert.Null(error);
        var member = Assert.Single(members);
        Assert.Equal(new ZhaGroupMemberRef("00:0d:6f:00:05:7d:2d:34", 1), member);
    }

    [Theory]
    [InlineData("00:0d:6f:00:05:7d:2d:34/11", "00:0d:6f:00:05:7d:2d:34", 11)]
    [InlineData("00:0d:6f:00:05:7d:2d:34:2", "00:0d:6f:00:05:7d:2d:34", 2)]
    public void Member_parser_reads_explicit_endpoint_id(
        string input,
        string expectedIeee,
        int expectedEndpoint
    )
    {
        var (members, error) = ZhaMemberParser.ParseAll([input]);

        Assert.Null(error);
        Assert.Equal(new ZhaGroupMemberRef(expectedIeee, expectedEndpoint), Assert.Single(members));
    }

    [Fact]
    public void Member_parser_splits_comma_separated_members()
    {
        var (members, error) = ZhaMemberParser.ParseAll([
            "00:0d:6f:00:05:7d:2d:34/1, 00:0d:6f:00:05:7d:2d:35/11",
        ]);

        Assert.Null(error);
        Assert.Equal(
            [
                new ZhaGroupMemberRef("00:0d:6f:00:05:7d:2d:34", 1),
                new ZhaGroupMemberRef("00:0d:6f:00:05:7d:2d:35", 11),
            ],
            members
        );
    }

    [Theory]
    [InlineData("not-an-ieee")]
    [InlineData("00:0d:6f:00:05:7d:2d")]
    [InlineData("00:0d:6f:00:05:7d:2d:zz")]
    [InlineData("00:0d:6f:00:05:7d:2d:34/0")]
    [InlineData("00:0d:6f:00:05:7d:2d:34/abc")]
    public void Member_parser_rejects_invalid_member_specs(string input)
    {
        var (members, error) = ZhaMemberParser.ParseAll([input]);

        Assert.NotNull(error);
        Assert.Empty(members);
    }

    [Theory]
    [InlineData("0s", 0)]
    [InlineData("60s", 60)]
    [InlineData("2m", 120)]
    [InlineData("254s", 254)]
    public void Permit_accepts_valid_durations(string duration, int expectedSeconds)
    {
        var settings = new ZhaPermitCommand.Settings { Duration = duration };

        Assert.Null(settings.Validate());
        Assert.Equal(expectedSeconds, settings.DurationSeconds);
    }

    [Theory]
    [InlineData("60")]
    [InlineData("-1s")]
    [InlineData("255s")]
    [InlineData("5m")]
    [InlineData("abc")]
    public void Permit_rejects_invalid_or_out_of_range_durations(string duration)
    {
        var error = new ZhaPermitCommand.Settings { Duration = duration }.Validate();

        Assert.NotNull(error);
    }

    [Fact]
    public void Permit_validates_ieee_when_provided()
    {
        Assert.Null(
            new ZhaPermitCommand.Settings
            {
                Duration = "60s",
                Ieee = "00:0d:6f:00:05:7d:2d:34",
            }.Validate()
        );
        Assert.NotNull(new ZhaPermitCommand.Settings { Duration = "60s", Ieee = "bad" }.Validate());
    }

    [Fact]
    public void Device_get_validates_ieee()
    {
        Assert.Null(
            new ZhaDeviceGetCommand.Settings { Ieee = "00:0d:6f:00:05:7d:2d:34" }.Validate()
        );
        Assert.NotNull(new ZhaDeviceGetCommand.Settings { Ieee = "bad" }.Validate());
    }

    [Fact]
    public void Group_get_requires_positive_group_id()
    {
        Assert.NotNull(new ZhaGroupGetCommand.Settings { GroupId = 0 }.Validate());
        Assert.Null(new ZhaGroupGetCommand.Settings { GroupId = 1 }.Validate());
    }

    [Fact]
    public void Group_create_validates_name_group_id_and_members()
    {
        Assert.NotNull(new ZhaGroupCreateCommand.Settings { Name = " " }.Validate());
        Assert.NotNull(
            new ZhaGroupCreateCommand.Settings { Name = "Kitchen", GroupId = 0 }.Validate()
        );
        Assert.NotNull(
            new ZhaGroupCreateCommand.Settings { Name = "Kitchen", Members = ["bad"] }.Validate()
        );
        Assert.Null(
            new ZhaGroupCreateCommand.Settings
            {
                Name = "Kitchen",
                GroupId = 2,
                Members = ["00:0d:6f:00:05:7d:2d:34/1"],
            }.Validate()
        );
    }

    [Fact]
    public void Group_delete_requires_positive_group_id()
    {
        Assert.NotNull(new ZhaGroupDeleteCommand.Settings { GroupId = 0 }.Validate());
        Assert.Null(new ZhaGroupDeleteCommand.Settings { GroupId = 3 }.Validate());
    }

    [Fact]
    public void Group_member_commands_validate_group_id_and_members()
    {
        Assert.NotNull(
            new ZhaGroupMemberCommand.Settings
            {
                GroupId = 0,
                Members = ["00:0d:6f:00:05:7d:2d:34"],
            }.Validate()
        );
        Assert.NotNull(new ZhaGroupMemberCommand.Settings { GroupId = 1, Members = [] }.Validate());
        Assert.Null(
            new ZhaGroupMemberCommand.Settings
            {
                GroupId = 1,
                Members = ["00:0d:6f:00:05:7d:2d:34/1"],
            }.Validate()
        );
    }
}
