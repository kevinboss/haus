using System.Text.Json.Serialization;
using Haus.Commands;

namespace Haus.Tests.Commands;

public sealed class JsonInputTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("haus-json-input-").FullName;

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private string FileWith(string content)
    {
        var path = Path.Combine(_dir, $"{Guid.NewGuid():N}.json");
        File.WriteAllText(path, content);
        return path;
    }

    [Fact]
    public void A_missing_from_file_path_fails_validation_and_names_the_path()
    {
        var path = Path.Combine(_dir, "missing.json");

        Assert.Equal(
            $"--from-file path not found: {path}.",
            JsonInput.ValidateOptional(null, path)
        );
    }

    [Fact]
    public void An_existing_file_and_stdin_pass_validation()
    {
        Assert.Null(JsonInput.ValidateOptional(null, FileWith("{}")));
        Assert.Null(JsonInput.ValidateOptional(null, "-"));
    }

    [Fact]
    public void Read_parses_the_file_and_names_a_file_that_is_not_json()
    {
        Assert.Equal(5, JsonInput.Read(null, FileWith("""{"a":5}"""))?.GetProperty("a").GetInt32());

        var bad = FileWith("{oops");
        var ex = Assert.Throws<InvalidOperationException>(() => JsonInput.Read(null, bad));
        Assert.Equal($"--from-file {bad} is not valid JSON.", ex.Message);
    }

    [Fact]
    public void Invalid_json_is_reported_under_the_option_it_came_from() =>
        Assert.Equal(
            "--attributes must be valid JSON.",
            JsonInput.ValidateObject("{bad", "--attributes")
        );

    [Theory]
    [InlineData("[1]")]
    [InlineData("42")]
    [InlineData("\"text\"")]
    public void Json_that_is_not_an_object_is_reported_under_its_option(string json) =>
        Assert.Equal(
            """--attributes must be a JSON object, like {"key": "value"}.""",
            JsonInput.ValidateObject(json, "--attributes")
        );

    [Fact]
    public void Read_names_a_file_that_holds_no_object()
    {
        var list = FileWith("[1, 2]");

        var ex = Assert.Throws<InvalidOperationException>(() => JsonInput.Read(null, list));

        Assert.Equal(
            $$"""--from-file {{list}} must be a JSON object, like {"key": "value"}.""",
            ex.Message
        );
    }

    [Fact]
    public void Read_without_input_is_null() => Assert.Null(JsonInput.Read(null, null));

    private sealed record Sample(int Count);

    [Fact]
    public void ReadAs_deserializes_with_the_home_assistant_naming() =>
        Assert.Equal(3, JsonInput.ReadAs<Sample>("""{"count":3}""", null)?.Count);

    private sealed record Labelled
    {
        [JsonRequired]
        public required string Alias { get; init; }

        [JsonRequired]
        public required string[] Labels { get; init; }

        [JsonRequired]
        public required int Count { get; init; }
    }

    [Fact]
    public void ReadAs_names_the_file_and_the_path_of_a_value_of_the_wrong_type()
    {
        var file = FileWith("""{"count":"three"}""");

        var ex = Assert.Throws<InvalidOperationException>(() =>
            JsonInput.ReadAs<Sample>(null, file)
        );

        Assert.Equal($"--from-file {file} has a value of the wrong type at $.count.", ex.Message);
    }

    [Theory]
    [InlineData("""{"alias":"a","labels":[]}""", "--data is missing count.")]
    [InlineData("""{"labels":[]}""", "--data is missing alias and count.")]
    [InlineData("{}", "--data is missing alias, labels and count.")]
    public void ReadAs_names_the_missing_keys(string data, string expected)
    {
        var ex = Assert.Throws<InvalidOperationException>(() =>
            JsonInput.ReadAs<Labelled>(data, null)
        );

        Assert.Equal(expected, ex.Message);
    }

    [Fact]
    public void ReadAs_reports_what_the_check_rejects_before_anything_else()
    {
        var ex = Assert.Throws<InvalidOperationException>(() =>
            JsonInput.ReadAs<Labelled>("{}", null, _ => "uses an old key.")
        );

        Assert.Equal("--data uses an old key.", ex.Message);
    }

    [Fact]
    public void ReadAs_without_input_is_null() => Assert.Null(JsonInput.ReadAs<Sample>(null, null));
}
