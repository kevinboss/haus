using System.Text.Json;
using Haus.HassClient;

namespace Haus.Tests.HassClient;

public sealed class HassWebSocketExceptionTests
{
    [Fact]
    public void From_error_keeps_the_code_and_the_message()
    {
        var error = JsonSerializer.Deserialize<JsonElement>(
            """{"code":"timeout","message":"clear_statistics timed out"}"""
        );

        var ex = HassWebSocketException.FromError(error);

        Assert.Equal(HassWebSocketException.TimeoutCode, ex.Code);
        Assert.Equal("clear_statistics timed out", ex.Message);
    }

    [Fact]
    public void From_error_without_an_error_object_is_an_unknown_error()
    {
        var ex = HassWebSocketException.FromError(null);

        Assert.Null(ex.Code);
        Assert.Equal("Unknown error", ex.Message);
    }
}
