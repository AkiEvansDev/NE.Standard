using System;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Compiled.Indexes;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Compiled.Resolution;
using NE.Standard.UI.Primitives.Binding;
using Xunit;

namespace NE.Test.Standard.UI.Recursive;

/// <summary>A lookup by path answers from the view's own shapes, whatever the keys and indexes, and nothing for any other shape.</summary>
public sealed class BindingLookupByShapeTests
{
    private static readonly UIBindingSourceId Controller = new(1);

    [Fact]
    public void APathFindsTheBindingOfItsShapeWithItsOwnParameters()
    {
        UICompiledBindingIndex index = CreateIndex();

        CompiledUIBinding title = Assert.Single(index.GetControllerProperties(RecursivePath.Parse("Items[\"a\"].Title"), out var keyed));
        CompiledUIBinding sameTitle = Assert.Single(index.GetController(RecursivePath.Parse("Items[3].Title"), out var indexed));

        Assert.Same(title, sameTitle);
        Assert.Equal(["a"], keyed);
        Assert.Equal([3], indexed);
    }

    [Fact]
    public void AnAncestorShapeThatIsNoTemplateStillFindsItsDescendants()
    {
        UICompiledBindingIndex index = CreateIndex();

        CompiledUIBinding title = Assert.Single(index.GetControllerDescendantProperties(RecursivePath.Parse("Items[\"a\"]"), out var parameters));

        Assert.Equal(new UIBindingId(2), title.Id);
        Assert.Equal(["a"], parameters);
    }

    /// <summary>A write lands on the binding at its address under the outer row keys it reads; one naming too few, or no binding, lands nowhere.</summary>
    [Fact]
    public void AWriteResolvesByTheRowKeysItsBindingReadsAndAForgedOneByNone()
    {
        UICompiledBindingIndex index = CreateIndex();
        UIComponentId text = new(11);

        Assert.True(index.TryResolveWrite(new UIPropertyAddress(text, "Title", ["a", "inner"]), out CompiledUIBindingResolution resolution));
        Assert.Equal(RecursivePath.Parse("Items[\"a\"].Title"), resolution.Path);

        Assert.False(index.TryResolveWrite(new UIPropertyAddress(text, "Title"), out _));
        Assert.False(index.TryResolveWrite(new UIPropertyAddress(new UIComponentId(99), "Title", ["a"]), out _));
        _ = Assert.Throws<ArgumentException>(() => index.ResolveWrite(new UIPropertyAddress(text, "Title")));
    }

    [Fact]
    public void AShapeTheViewDoesNotBindFindsNothingAndStillReadsItsParameters()
    {
        UICompiledBindingIndex index = CreateIndex();

        Assert.Empty(index.GetController(RecursivePath.Parse("Other[\"a\"].Deep"), out var parameters));
        Assert.Empty(index.GetControllerDescendantCollections(RecursivePath.Parse("Items[\"a\"].Title.Deeper"), out _));
        Assert.Equal(["a"], parameters);
    }

    private static UICompiledBindingIndex CreateIndex()
    {
        UICompiledBindingSourceIndex sources = new([new CompiledUIBindingSource { Id = Controller, Kind = CompiledUIBindingSourceKind.Controller }]);
        UICompiledBindingTemplateIndex templates = new([
            new CompiledUIBindingTemplate { Id = new UIBindingTemplateId(1), SourceId = Controller, Template = "Items" },
            new CompiledUIBindingTemplate { Id = new UIBindingTemplateId(2), SourceId = Controller, Template = "Items[].Title", ParameterCount = 1 }
        ]);

        UIComponentId list = new(10);
        UIComponentId text = new(11);

        return new UICompiledBindingIndex([
            new CompiledUIBinding
            {
                Id = new UIBindingId(1),
                Kind = CompiledUIBindingKind.ComponentCollection,
                Address = new UIPropertyAddress(list, "Items"),
                SourceId = Controller,
                TemplateId = new UIBindingTemplateId(1),
                Mode = UIBindingMode.OneWay
            },
            new CompiledUIBinding
            {
                Id = new UIBindingId(2),
                Kind = CompiledUIBindingKind.ComponentProperty,
                Address = new UIPropertyAddress(text, "Title"),
                SourceId = Controller,
                TemplateId = new UIBindingTemplateId(2),
                Mode = UIBindingMode.OneWay,
                Parameters = [CompiledUIBindingParameter.Dynamic(list)],
                DynamicParameterComponentIds = [list]
            }
        ], sources, templates);
    }
}
