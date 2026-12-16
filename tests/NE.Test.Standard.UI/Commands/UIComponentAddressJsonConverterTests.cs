using System.Text.Json;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Shell.Commands;
using Xunit;

namespace NE.Test.Standard.UI.Commands;

/// <summary>
/// An address reads back from what it is written as, its row keys included, under the web options and the hub's alike; a command's
/// row keys, and a written value's, read the same way.
/// </summary>
public sealed class UIComponentAddressJsonConverterTests
{
    private static readonly JsonSerializerOptions WebOptions = new(JsonSerializerDefaults.Web);
    private static readonly JsonSerializerOptions InferredOptions = new(JsonSerializerDefaults.Web) { Converters = { new ObjectToInferredTypesConverter() } };

    [Fact]
    public void AnAddressWithRowKeysShouldReadBack()
    {
        UIComponentAddress address = new(new UIComponentId(7), [3, "row", null]);

        foreach (JsonSerializerOptions options in (JsonSerializerOptions[])[WebOptions, InferredOptions])
        {
            UIComponentAddress read = JsonSerializer.Deserialize<UIComponentAddress>(JsonSerializer.Serialize(address, options), options);

            Assert.Equal(address, read);
            _ = Assert.IsType<int>(read.DynamicParameters[0]);
        }
    }

    [Theory]
    [InlineData(/*lang=json,strict*/ """{"dynamicParameters":[1]}""")]
    [InlineData(/*lang=json,strict*/ """{"id":7,"dynamicParameters":[1.5]}""")]
    [InlineData(/*lang=json,strict*/ """{"id":7,"dynamicParameters":[true]}""")]
    [InlineData(/*lang=json,strict*/ """{"id":7,"dynamicParameters":[{"a":1}]}""")]
    [InlineData(/*lang=json,strict*/ """{"id":7,"dynamicParameters":[4294967296]}""")]
    public void AMalformedAddressShouldFailAsJson(string json)
        => _ = Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<UIComponentAddress>(json, WebOptions));

    [Fact]
    public void ACommandsRowKeysShouldReadAsAnAddressReadsThem()
    {
        UICommandRequest request = JsonSerializer.Deserialize<UICommandRequest>(/*lang=json,strict*/ """{"eventId":4,"dynamicParameters":[3,"row",null]}""", InferredOptions)!;

        Assert.Equal([3, "row", null], request.DynamicParameters);
        _ = Assert.IsType<int>(request.DynamicParameters[0]);
    }

    [Theory]
    [InlineData(/*lang=json,strict*/ """{"eventId":4,"dynamicParameters":[1.5]}""")]
    [InlineData(/*lang=json,strict*/ """{"eventId":4,"dynamicParameters":[true]}""")]
    [InlineData(/*lang=json,strict*/ """{"eventId":4,"dynamicParameters":[4294967296]}""")]
    public void ACommandsMalformedRowKeysShouldFailAsJson(string json)
        => _ = Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<UICommandRequest>(json, InferredOptions));
}
