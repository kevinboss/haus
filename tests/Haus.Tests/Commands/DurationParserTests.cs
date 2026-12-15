using Haus.Commands;

namespace Haus.Tests.Commands;

public sealed class DurationParserTests
{
    [Theory]
    [InlineData("45s", 45)]
    [InlineData("30m", 30 * 60)]
    [InlineData("2h", 2 * 3600)]
    [InlineData("1d", 86400)]
    [InlineData("1.5h", 5400)]
    [InlineData(" 30M ", 30 * 60)]
    [InlineData("0s", 0)]
    public void Parses_a_number_with_a_unit(string input, double expectedSeconds)
    {
        Assert.Equal(TimeSpan.FromSeconds(expectedSeconds), DurationParser.Parse(input));
    }

    [Theory]
    [InlineData("", "Duration cannot be empty.")]
    [InlineData("   ", "Duration cannot be empty.")]
    [InlineData("30", "Duration '30' must end with s/m/h/d (e.g. 30m, 2h, 1d).")]
    [InlineData("5w", "Unknown duration unit 'w'. Use s/m/h/d.")]
    [InlineData("h", "Duration 'h' has an invalid number.")]
    [InlineData("abch", "Duration 'abch' has an invalid number.")]
    [InlineData("-5m", "Duration '-5m' has an invalid number.")]
    [InlineData("1,5h", "Duration '1,5h' has an invalid number.")]
    [InlineData("NaNs", "Duration 'NaNs' has an invalid number.")]
    [InlineData("Infinityd", "Duration 'Infinityd' has an invalid number.")]
    [InlineData("1e400h", "Duration '1e400h' has an invalid number.")]
    [InlineData("99999999999d", "Duration '99999999999d' is too long.")]
    public void Rejects_bad_input_with_a_format_error(string input, string expectedMessage)
    {
        var ex = Assert.Throws<FormatException>(() => DurationParser.Parse(input));

        Assert.Equal(expectedMessage, ex.Message);
    }
}
