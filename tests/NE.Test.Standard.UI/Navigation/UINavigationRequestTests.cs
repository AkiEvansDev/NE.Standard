using System.Collections.Generic;
using NE.Standard.UI.Abstractions.Navigation;
using Xunit;

namespace NE.Test.Standard.UI.Navigation;

/// <summary>A typed parameter read is a coercion the same as any bound value's; a string read never coerces, only stringifies.</summary>
public sealed class UINavigationRequestTests
{
    [Fact]
    public void TryGetParameterShouldReadAStringParameter()
    {
        UINavigationRequest request = new()
        {
            Route = "/route",
            Parameters = new Dictionary<string, object?> { ["name"] = "value" }
        };

        Assert.True(request.TryGetParameter("name", out var value));
        Assert.Equal("value", value);
    }

    [Fact]
    public void TryGetParameterShouldReadAnIntParameter()
    {
        UINavigationRequest request = new()
        {
            Route = "/route",
            Parameters = new Dictionary<string, object?> { ["page"] = 3L }
        };

        Assert.True(request.TryGetParameter("page", out int value));
        Assert.Equal(3, value);
    }

    [Fact]
    public void BothStringReadsShouldAgreeOnANumber()
    {
        UINavigationRequest request = new()
        {
            Route = "/route",
            Parameters = new Dictionary<string, object?> { ["id"] = 5, ["ratio"] = 1.5 }
        };

        Assert.True(request.TryGetParameter("id", out var untyped));
        Assert.True(request.TryGetParameter<string>("id", out var typed));
        Assert.Equal("5", untyped);
        Assert.Equal(untyped, typed);
        Assert.True(request.TryGetParameter<string>("ratio", out var ratio));
        Assert.Equal("1.5", ratio);
        Assert.False(request.TryGetParameter<string>("missing", out _));
    }

    [Fact]
    public void TryGetParameterShouldFailOnAMissingParameter()
    {
        UINavigationRequest request = new()
        {
            Route = "/route",
            Parameters = new Dictionary<string, object?> { ["name"] = "value" }
        };

        Assert.False(request.TryGetParameter("missing", out int _));
        Assert.False(request.TryGetParameter("missing", out var _));
    }
}
