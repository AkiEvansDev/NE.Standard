using System;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Components.BuiltIns.Models;
using Xunit;

namespace NE.Test.Standard.UI.Recursive;

public sealed class UIValueItemTests
{
    private enum Status
    {
        Draft,
        Active
    }

    [Fact]
    public void ValueItemShouldTakeItsIdFromTheValue()
    {
        UIValueItem<string> item = new("Draft");

        Assert.Equal("Draft", item.Id);
        Assert.Equal("Draft", item.Value);
    }

    [Fact]
    public void ValueItemShouldRenderNonStringValuesInvariantly()
    {
        Assert.Equal("8080", new UIValueItem<int>(8080).Id);
        Assert.Equal("Active", new UIValueItem<Status>(Status.Active).Id);
    }

    [Fact]
    public void ValueItemShouldRejectAValueThatRendersEmpty()
        => _ = Assert.Throws<ArgumentException>(() => new UIValueItem<string>("   "));

    [Fact]
    public void OptionValueShouldFillTitleSoTheDefaultTemplateBinds()
    {
        UIOptionValue<string> option = new("Archived");

        Assert.Equal("Archived", option.Id);
        Assert.Equal("Archived", option.Title);
        Assert.Equal("Archived", option.Value);
    }

    [Fact]
    public void ValueItemShouldResolveItsValueByRecursivePath()
    {
        UIValueItem<string> item = new("Draft");

        Assert.True(item.TryGetRecursiveValue(nameof(UIValueItem<>.Value), out var value));
        Assert.Equal("Draft", value);
    }

    [Fact]
    public void WrappedValuesShouldBeAddressableByKeyInACollection()
    {
        RecursiveCollection<UIValueItem<string>> collection = [new("first"), new("second")];

        Assert.True(collection.TryGetRecursiveValue("[\"second\"].Value", out var value));
        Assert.Equal("second", value);
    }

    [Fact]
    public void ValueItemAndOptionValueAttachRecursiveObservableValueOnConstruction()
    {
        LeafModel itemLeaf = new();
        UIValueItem<LeafModel> item = new(itemLeaf);
        RecursiveCollection<UIValueItem<LeafModel>> items = [item];

        RootModel other = new();
        _ = Assert.Throws<InvalidOperationException>(() => other.Child.Leaf = itemLeaf);
        Assert.True(items.TryGetRecursiveValue($"[\"{item.Id}\"].Value.Value", out var readItem));
        Assert.Equal(1, readItem);

        LeafModel optionLeaf = new();
        UIOptionValue<LeafModel> option = new(optionLeaf);
        _ = Assert.Throws<InvalidOperationException>(() => other.Child.Leaf = optionLeaf);
        Assert.True(option.TrySetRecursiveValue("Value.Value", 6));
        Assert.Equal(6, optionLeaf.Value);
    }

    /// <summary>Repeated entries leave no per-item identity to address by.</summary>
    [Fact]
    public void DuplicateValuesShouldBeRefusedByTheCollection()
    {
        RecursiveCollection<UIValueItem<string>> collection = [new("same")];

        _ = Assert.Throws<InvalidOperationException>(() => collection.Add(new UIValueItem<string>("same")));
    }
}
