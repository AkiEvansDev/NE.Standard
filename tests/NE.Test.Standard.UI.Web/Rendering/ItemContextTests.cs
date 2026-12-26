using System.Collections.Generic;
using System.Dynamic;
using NE.Standard.UI.Abstractions.Binding;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Compiled.Resolution;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Web.Abstractions.Rendering;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>The server half of the item-template evaluator, which decides what a render can materialize.</summary>
public sealed class ItemContextTests
{
    private static readonly UIComponentId RowRoot = new(30);
    private static readonly UIComponentId EntryRoot = new(33);

    [Fact]
    public void ScopeParameterShouldNotConsumeATemplateSlot()
    {
        TestItem entry = new() { Id = "promote", Title = "Promote to production" };

        CompiledUIBindingParameter[] parameters =
        [
            CompiledUIBindingParameter.Scope(RowRoot),
            CompiledUIBindingParameter.Dynamic(EntryRoot)
        ];

        UIDynamicParameterScope[] scopes =
        [
            new(RowRoot, "483", new TestItem { Id = "483", Title = "nova-api · #483" }),
            new(EntryRoot, "promote", entry)
        ];

        Assert.True(new ItemContext(entry).TryResolveBindingTemplate("[].Title", parameters, scopes, out var value));
        Assert.Equal("Promote to production", value);
    }

    [Fact]
    public void ScopeParameterAloneShouldLeaveTheTemplateUnindexed()
    {
        TestItem entry = new() { Id = "promote", Title = "Promote to production" };
        CompiledUIBindingParameter[] parameters = [CompiledUIBindingParameter.Scope(RowRoot)];
        UIDynamicParameterScope[] scopes = [new(RowRoot, "483", entry)];

        Assert.True(new ItemContext(entry).TryResolveBindingTemplate("Title", parameters, scopes, out var value));
        Assert.Equal("Promote to production", value);
    }

    [Fact]
    public void PathShouldStepThroughObjectsAndDictionaries()
    {
        Order order = new() { Customer = new Customer { Address = new Dictionary<string, object?> { ["city"] = "Riga" } } };

        Assert.True(ItemContext.TryReadPath(order, "Customer.Address.City", out var city));
        Assert.Equal("Riga", city);
        Assert.True(ItemContext.TryReadPath(order, "Customer", out var customer));
        Assert.Same(order.Customer, customer);
        Assert.True(ItemContext.TryReadPath(order, ".", out var self));
        Assert.Same(order, self);
    }

    [Fact]
    public void PathShouldFailOnAStepItCannotRead()
    {
        Order order = new() { Customer = new Customer() };

        Assert.False(ItemContext.TryReadPath(order, "Customer.Address.City", out var value));
        Assert.Null(value);
        Assert.False(ItemContext.TryReadPath(order, "Customer.Missing", out _));
        Assert.False(ItemContext.TryReadPath(order, "Customer..Address", out _));
        Assert.False(ItemContext.TryReadPath(order, "", out _));
    }

    [Fact]
    public void BothDictionaryInterfacesShouldReadAKeyAlike()
    {
        dynamic expando = new ExpandoObject();
        expando.city = "Riga";
        expando.ZIP = "LV-1050";

        Assert.True(ItemContext.TryReadProperty((object)expando, "City", out var city));
        Assert.Equal("Riga", city);
        Assert.True(ItemContext.TryReadProperty((object)expando, "zip", out var zip));
        Assert.Equal("LV-1050", zip);
    }

    [Fact]
    public void AHiddenPropertyShouldReadAsTheDerivedOne()
    {
        Assert.True(ItemContext.TryReadProperty(new DerivedItem(), "Value", out var value));
        Assert.Equal("derived", value);
    }

    [Fact]
    public void NamesDifferingOnlyInCaseShouldReadTheExactOneAndNoneOtherwise()
    {
        CasedItem item = new();

        Assert.True(ItemContext.TryReadProperty(item, "name", out var lower));
        Assert.Equal("lower", lower);
        Assert.True(ItemContext.TryReadProperty(item, "Name", out var upper));
        Assert.Equal("upper", upper);
        Assert.False(ItemContext.TryReadProperty(item, "NAME", out _));
    }

    [Fact]
    public void AnIndexerShouldNotReadAsAProperty()
        => Assert.False(ItemContext.TryReadProperty(new IndexedItem(), "Item", out _));

    [Fact]
    public void ValueEqualityAndBindingIdTextCacheStayConsistent()
    {
        TestItem first = new() { Id = "1", Title = "One" };
        TestItem second = new() { Id = "2", Title = "Two" };
        ItemContext a = new(first);
        ItemContext b = new(first);
        ItemContext c = new(second);
        ItemContext empty = new(null);

        Assert.True(a == b);
        Assert.False(a != b);
        Assert.True(a != c);
        Assert.True(a != empty);
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
        Assert.Equal(0, empty.GetHashCode());

        Assert.Same(WebIntStrings.Format(0), WebIntStrings.Format(0));
        Assert.Same(WebIntStrings.Format(511), WebIntStrings.Format(511));
        Assert.Equal("512", WebIntStrings.Format(512));

        WebRenderBindingMetadata binding = new()
        {
            BindingId = new UIBindingId(42),
            Kind = CompiledUIBindingKind.ComponentProperty,
            ComponentId = new UIComponentId(8),
            PropertyId = "p1",
            Mode = UIBindingMode.OneWay
        };
        binding.Validate();

        Assert.Equal("42", binding.BindingIdText);
        Assert.Same(WebIntStrings.Format(42), binding.BindingIdText);

        NE.Standard.UI.Web.Html.HtmlContentBuilder parent = new();
        NE.Standard.UI.Web.Html.HtmlContentBuilder nested = new();
        _ = parent.Content(nested);
        Assert.False(parent.DrawsMarker(NE.Standard.UI.Web.Html.HtmlContentBuilder.MaterialGlyphPrefix));

        _ = nested.Element("span", static span => _ = span.Class("ui-icon-glyph--ms-star"));
        Assert.True(parent.DrawsMarker(NE.Standard.UI.Web.Html.HtmlContentBuilder.MaterialGlyphPrefix));

        WebRenderMetadata preSizedSource = new();
        WebRenderMetadata preSized = new(preSizedSource.ToBaseline(componentCount: 8));
        preSized.SetBaselineTextParts(componentId: 8, maxComponentId: 8, flags: 3);
        Assert.True(preSized.TryGetBaselineTextParts(8, out var storedFlags));
        Assert.Equal((byte)3, storedFlags);
    }

    private sealed class TestItem : IBindableItem
    {
        public string Id { get; init; } = "";
        public string Title { get; init; } = "";
    }

    private sealed class Order
    {
        public Customer? Customer { get; init; }
    }

    private sealed class Customer
    {
        public Dictionary<string, object?>? Address { get; init; }
    }

    private class BaseItem
    {
        public int Value { get; } = 1;
    }

    private sealed class DerivedItem : BaseItem
    {
        public new string Value { get; } = "derived";
    }

    private sealed class CasedItem
    {
#pragma warning disable IDE1006 // Two names differing only in case are the case under test.
        public string name { get; } = "lower";
#pragma warning restore IDE1006
        public string Name { get; } = "upper";
    }

    private sealed class IndexedItem
    {
        public string this[int index] => index.ToString(System.Globalization.CultureInfo.InvariantCulture);
        public string this[string key] => key;
    }
}
