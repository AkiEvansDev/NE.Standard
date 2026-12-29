using System.Collections.Generic;
using NE.Standard.UI.Abstractions.Navigation;
using Xunit;

namespace NE.Test.Standard.UI.Navigation;

/// <summary>A typed parameter read is a coercion the same as any bound value's; a string read never coerces, only stringifies.</summary>
public sealed class UINavigationRequestTests
{
    private static readonly string[] RepeatedOrgs = ["10", "999"];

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

    [Fact]
    public void TryGetParameterReadsFirstScalarElementFromRepeatedValuesAndPreservesStringLists()
    {
        UINavigationRequest request = new()
        {
            Route = "/route",
            Parameters = new Dictionary<string, object?>
            {
                ["orgId"] = RepeatedOrgs,
                ["empty"] = System.Array.Empty<string>(),
                ["singleTag"] = "alpha"
            }
        };

        Assert.True(request.TryGetParameter("orgId", out var orgText));
        Assert.Equal("10", orgText);
        Assert.True(request.TryGetParameter<string>("orgId", out var typedOrgText));
        Assert.Equal("10", typedOrgText);
        Assert.True(request.TryGetParameter<int>("orgId", out var orgId));
        Assert.Equal(10, orgId);
        Assert.True(request.TryGetParameter<string[]>("orgId", out var allOrgs));
        Assert.Equal(RepeatedOrgs, allOrgs);
        Assert.True(request.TryGetParameter<IReadOnlyList<string>>("singleTag", out IReadOnlyList<string>? singleList));
        Assert.Equal(["alpha"], singleList);
        Assert.False(request.TryGetParameter("empty", out _));
        Assert.False(request.TryGetParameter<int>("empty", out _));
    }
}
