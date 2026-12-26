using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.SignalR;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Compiled.Items;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Primitives.Json;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Server.Hosting;
using NE.Standard.UI.Shell.Updates.Server;
using NE.Standard.UI.Web.Abstractions.Rendering;
using Xunit;

namespace NE.Test.Standard.UI.Web.Hosting;

/// <summary>
/// An item travels without its nulls and empty collections, at every depth, on the hub and in the page alike; what it says —
/// a false, a model's own default — still travels, and a component's value travels whole.
/// </summary>
public sealed class WebItemPayloadTests
{
    [Fact]
    public void AnItemLeavesItsNullsAndEmptyCollectionsOut()
    {
        JsonObject item = InsertedItem(HubOptions());

        Assert.Equal("overview", (string?)item["id"]);
        Assert.Equal("Overview", (string?)item["title"]);
        Assert.False(item.ContainsKey("url"));
        Assert.False(item.ContainsKey("description"));
        Assert.False(item.ContainsKey("canSelect"));
        Assert.False(item["items"]![0]!.AsObject().ContainsKey("items"));

        // A nested value drops its nulls as well: the visibility keeps its base alone.
        Assert.Equal(/*lang=json,strict*/ """{"base":"Visible"}""", item["visibility"]!.ToJsonString());
    }

    [Fact]
    public void WhatAnItemSaysStillTravels()
    {
        JsonObject item = InsertedItem(HubOptions());

        Assert.False((bool)item["selected"]!);
        Assert.False((bool)item["inActionBar"]!);
        Assert.True((bool)item["enabled"]!);
        Assert.Equal("Item", (string?)item["kind"]);
        Assert.Equal("child", (string?)item["items"]![0]!["id"]);
    }

    [Fact]
    public void AChangeLeavesWhatItDoesNotCarryOut()
    {
        JsonObject change = (JsonObject)JsonNode.Parse(JsonSerializer.Serialize(Insert(), HubOptions()))!["updates"]![0]!["items"]![0]!;

        Assert.False(change.ContainsKey("oldKey"));
        Assert.Equal(0, (int)change["index"]!);

        JsonObject value = (JsonObject)JsonNode.Parse(JsonSerializer.Serialize(new ServerChangeSet { Updates = [new ServerValueUIUpdate { Address = Address(), Value = null }] }, HubOptions()))!["updates"]![0]!;

        Assert.False(value.ContainsKey("value"));
    }

    [Fact]
    public void AComponentsValueTravelsWhole()
    {
        UIResponsive<UIVisibility> visibility = UIVisibility.Visible;
        JsonObject value = (JsonObject)JsonNode.Parse(JsonSerializer.Serialize(new ServerChangeSet { Updates = [new ServerValueUIUpdate { Address = Address(), Value = visibility }] }, HubOptions()))!["updates"]![0]!;

        Assert.True(value["value"]!.AsObject().ContainsKey("sm"));
    }

    [Fact]
    public void AServerDrawnRowsItemIsWrittenAsAChangesItem()
    {
        JsonSerializerOptions options = UIWireJson.CreateOptions();
        var drawn = JsonNode.Parse(JsonSerializer.Serialize(new WebRenderItemValue { Key = "overview", Item = Entry() }, options))!["item"]!.ToJsonString();

        Assert.Equal(InsertedItem(HubOptions()).ToJsonString(), drawn);
        Assert.Equal(drawn, InsertedItem(options).ToJsonString());
    }

    [Fact]
    public void AProjectedItemCarriesOnlyWhatItsHostReads()
    {
        JsonObject item = InsertedItem(HubOptions(), Projection(Member("Id"), Member("Title"), Member("Items", inner: Projection(Member("Id")))));

        Assert.Equal(["id", "items", "title"], item.Select(static property => property.Key).Order(StringComparer.Ordinal));
        Assert.Equal("Overview", (string?)item["title"]);
        Assert.Equal(/*lang=json,strict*/ """[{"id":"child"}]""", item["items"]!.ToJsonString());
    }

    [Fact]
    public void AValueEqualToWhatItsReadersReadFromAnAbsentKeyIsLeftOut()
    {
        UIItemProjection projection = Projection(Member("Id"), Member("Selected", fallback: false), Member("InActionBar", fallback: true), Member("Kind", fallback: "Item"));
        JsonObject item = InsertedItem(HubOptions(), projection);

        // A false that reads as the fallback goes; a false where the page would read a true stays; a value of another type is kept.
        Assert.False(item.ContainsKey("selected"));
        Assert.False((bool)item["inActionBar"]!);
        Assert.Equal("Item", (string?)item["kind"]);

        MenuItem chosen = Entry();

        chosen.Selected = true;

        Assert.True((bool)InsertedItem(HubOptions(), projection, chosen)["selected"]!);
    }

    [Fact]
    public void AnEmptyListUnderAProjectionIsLeftOutAsAWholeItemsIs()
    {
        MenuItem entry = new() { Id = "leaf", Title = "Leaf" };
        JsonObject item = InsertedItem(HubOptions(), Projection(Member("Id"), Member("Items", inner: Projection(Member("Id")))), entry);

        Assert.Equal(/*lang=json,strict*/ """{"id":"leaf"}""", item.ToJsonString());
    }

    [Fact]
    public void AWholeProjectionWritesTheItemAsNoProjectionDoes()
        => Assert.Equal(InsertedItem(HubOptions()).ToJsonString(), InsertedItem(HubOptions(), UIItemProjection.Whole).ToJsonString());

    [Fact]
    public void AServerDrawnRowsItemIsProjectedAsAChangesItem()
    {
        JsonSerializerOptions options = UIWireJson.CreateOptions();
        UIItemProjection projection = Projection(Member("Id"), Member("Title"));
        var drawn = JsonNode.Parse(JsonSerializer.Serialize(new WebRenderItemValue { Key = "overview", Item = Entry(), Projection = projection }, options))!["item"]!.ToJsonString();

        Assert.Equal(InsertedItem(HubOptions(), projection).ToJsonString(), drawn);
    }

    [Fact]
    public void TheItemOptionsAreMadeOncePerOptions()
    {
        JsonSerializerOptions options = HubOptions();

        Assert.Same(ServerItemJsonConverter.For(options), ServerItemJsonConverter.For(options));
    }

    /// <summary>A finite number is written and read as it was, a quoted one too where the options read numbers from text.</summary>
    [Fact]
    public void AFiniteNumberTravelsAsItIs()
    {
        JsonSerializerOptions hub = HubOptions();
        JsonSerializerOptions page = UIWireJson.CreateOptions();

        Assert.Equal("0.1", JsonSerializer.Serialize(0.1, hub));
        Assert.Equal("0.1", JsonSerializer.Serialize(0.1f, page));
        Assert.Equal(0.1, JsonSerializer.Deserialize<double>("0.1", hub));
        Assert.Equal(-2.5f, JsonSerializer.Deserialize<float>("\"-2.5\"", page));
        Assert.Equal(1e3, JsonSerializer.Deserialize<double?>("\"1e3\"", page));
        Assert.Null(JsonSerializer.Deserialize<double?>("null", hub));
        _ = Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<double>("\"1.5\"", hub));
        Assert.True(double.IsNaN(JsonSerializer.Deserialize<double>("\"NaN\"", page)));
        _ = Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<double>("\" 1.5\"", page));
    }

    /// <summary>
    /// A number JSON has no literal for travels as null — a value alone, one inside a composite, a row's at any depth, whole or
    /// projected — on the hub and in the page's hydration alike, where writing it as a number throws and drops the connection.
    /// </summary>
    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void ANumberJsonHasNoLiteralForTravelsAsNull(double number)
    {
        Reading reading = new() { Id = "r1", Value = number, Maybe = number, Single = (float)number, Series = [number, 1.5] };
        UIItemProjection projection = Projection(Member("Id"), Member("Value"), Member("Maybe"), Member("Single"), Member("Series"));

        JsonSerializerOptions[] writers = [HubOptions(), UIWireJson.CreateOptions()];

        foreach (JsonSerializerOptions options in writers)
        {
            JsonNode alone = WrittenValue(number, options);
            JsonNode composite = WrittenValue(new[] { number, 2 }, options);

            Assert.Null(alone["value"]);
            Assert.True(alone.AsObject().ContainsKey("value"));
            Assert.Equal(/*lang=json,strict*/ "[null,2]", composite["value"]!.ToJsonString());
            Assert.Equal(/*lang=json,strict*/ """{"id":"r1","value":null,"maybe":null,"single":null,"series":[null,1.5]}""", InsertedRow(options, reading, projection: null).ToJsonString());
            Assert.Equal(/*lang=json,strict*/ """{"id":"r1","value":null,"maybe":null,"single":null,"series":[null,1.5]}""", InsertedRow(options, reading, projection).ToJsonString());
        }
    }

    private static JsonNode WrittenValue(object value, JsonSerializerOptions options)
        => JsonNode.Parse(JsonSerializer.Serialize(new ServerChangeSet { Updates = [new ServerValueUIUpdate { Address = Address(), Value = value }] }, options))!["updates"]![0]!;

    private static JsonNode InsertedRow(JsonSerializerOptions options, Reading reading, UIItemProjection? projection)
    {
        ServerChangeSet insert = new()
        {
            Updates =
            [
                new ServerCollectionChangeUIUpdate
                {
                    Action = CollectionUpdateAction.Insert,
                    Component = new UIComponentAddress(new UIComponentId(7), []),
                    Items = [new ServerCollectionItemChange { Index = 0, Key = reading.Id, Item = reading, Projection = projection }]
                }
            ]
        };

        return JsonNode.Parse(JsonSerializer.Serialize(insert, options))!["updates"]![0]!["items"]![0]!["item"]!;
    }

    /// <summary>A row of readings, any of which may be a number JSON has no literal for.</summary>
    private sealed class Reading
    {
        public required string Id { get; init; }

        public double Value { get; init; }

        public double? Maybe { get; init; }

        public float Single { get; init; }

        public List<double> Series { get; init; } = [];
    }

    private static JsonObject InsertedItem(JsonSerializerOptions options, UIItemProjection? projection = null, MenuItem? entry = null)
        => (JsonObject)JsonNode.Parse(JsonSerializer.Serialize(Insert(projection, entry), options))!["updates"]![0]!["items"]![0]!["item"]!;

    private static ServerChangeSet Insert(UIItemProjection? projection = null, MenuItem? entry = null)
        => new()
        {
            Updates =
            [
                new ServerCollectionChangeUIUpdate
                {
                    Action = CollectionUpdateAction.Insert,
                    Component = new UIComponentAddress(new UIComponentId(7), []),
                    Items = [new ServerCollectionItemChange { Index = 0, Key = "overview", Item = entry ?? Entry(), Projection = projection }]
                }
            ]
        };

    private static UIItemProjection Projection(params UIItemProjectionMember[] members)
        => new(members);

    private static UIItemProjectionMember Member(string name, UIItemProjection? inner = null)
        => new() { Name = name, Inner = inner };

    private static UIItemProjectionMember Member(string name, object fallback)
        => new() { Name = name, HasFallback = true, Fallback = fallback };

    /// <summary>An entry with one nested entry, whose own nested list is empty.</summary>
    private static MenuItem Entry()
    {
        MenuItem entry = new() { Id = "overview", Title = "Overview" };

        entry.Items.Add(new MenuItem { Id = "child", Title = "Child" });

        return entry;
    }

    private static UIPropertyAddress Address()
        => new(new UIComponentId(7), "Visibility");

    private static JsonSerializerOptions HubOptions()
    {
        JsonHubProtocolOptions protocol = new();

        WebHubProtocol.Configure(protocol);

        return protocol.PayloadSerializerOptions;
    }
}
