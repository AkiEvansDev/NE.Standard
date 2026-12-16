using System;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Compilation;
using NE.Standard.UI.Compiled.Indexes;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Compiled.Views;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using Xunit;

namespace NE.Test.Standard.UI.Compilation;

/// <summary>
/// A component's compiled state stands in its type's shared layout, and a property left at its default shares one value per type.
/// </summary>
public sealed class UIComponentStateLayoutTests
{
    [Fact]
    public void ComponentsOfATypeShareOneLayoutAcrossViews()
    {
        CompiledView first = UIViewCompiler.Compile(new TextsView());
        CompiledView second = UIViewCompiler.Compile(new TextsView());

        Assert.Same(State(first, "plain").Layout, State(first, "titled").Layout);
        Assert.Same(State(first, "plain").Layout, State(second, "plain").Layout);
    }

    [Fact]
    public void APropertyLeftAtItsDefaultSharesOneValueThatReadsAsItsOwnWould()
    {
        CompiledView view = UIViewCompiler.Compile(new TextsView());

        CompiledUIPropertyValue plain = Value(view, "plain");
        CompiledUIPropertyValue other = Value(view, "other");
        CompiledUIPropertyValue titled = Value(view, "titled");

        Assert.Same(plain, other);
        Assert.Null(plain.Value);
        Assert.False(plain.IsBind);
        Assert.True(plain.IsTranslatable);
        Assert.False(plain.IsContent);

        Assert.NotSame(plain, titled);
        Assert.Equal("Hello", titled.Value);
    }

    [Fact]
    public void ContentIsNeverTheSharedDefault()
    {
        CompiledView view = UIViewCompiler.Compile(new TextsView());

        CompiledUIPropertyValue content = Value(view, "content");

        Assert.NotSame(Value(view, "plain"), content);
        Assert.Null(content.Value);
        Assert.True(content.IsContent);
        Assert.False(content.IsTranslatable);
    }

    [Fact]
    public void AStateRefusesAValueOutOfItsSlot()
    {
        UIComponentStateLayout layout = new([ITextBaseComponent.TitleProperty, IVisualComponent.VisibilityProperty]);
        CompiledUIPropertyValue title = new() { Property = ITextBaseComponent.TitleProperty };
        CompiledUIPropertyValue visibility = new() { Property = IVisualComponent.VisibilityProperty };

        _ = Assert.Throws<InvalidOperationException>(() => new UIComponentState(new UIComponentId(1), layout, [visibility, title]));
        _ = Assert.Throws<ArgumentException>(() => new UIComponentState(new UIComponentId(1), layout, [title]));

        UIComponentState state = new(new UIComponentId(1), layout, [title, visibility]);

        Assert.True(state.TryGet(IVisualComponent.VisibilityProperty, out CompiledUIPropertyValue? read));
        Assert.Same(visibility, read);
        Assert.False(state.TryGet(IVisualComponent.EnabledProperty, out _));
    }

    private static UIComponentState State(CompiledView view, string authoringId)
        => view.State.GetRequired(view.Graph.GetRequiredComponentId(authoringId));

    private static CompiledUIPropertyValue Value(CompiledView view, string authoringId)
    {
        Assert.True(State(view, authoringId).TryGet(ITextBaseComponent.TitleProperty, out CompiledUIPropertyValue? value));

        return value;
    }

    private sealed class TextsView : UIViewBase
    {
        protected override IVisualComponent CreateContent()
            => new ContainerComponent()
                .AddChild(new TextComponent("plain"))
                .AddChild(new TextComponent("other"))
                .AddChild(new TextComponent("titled").SetTitle("Hello"))
                .AddChild(new TextComponent("content").AsContent(ITextBaseComponent.TitleProperty));
    }
}
