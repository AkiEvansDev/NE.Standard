using System;
using System.Collections.Generic;
using System.Linq;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Compilation;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Compiled.Views;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Primitives.Localization;
using Xunit;

namespace NE.Test.Standard.UI.Localization;

/// <summary>
/// Content marked on an instance compiles as no key, bound or static, and a view's title carries its arguments.
/// </summary>
public sealed class UIContentCompilationTests
{
    [Fact]
    public void ContentShouldCompileAsNoKeyBoundOrStatic()
    {
        CompiledView view = UIViewCompiler.Compile(new ContentView());

        Assert.True(Value(view, "bound-key").IsTranslatable);
        Assert.True(Binding(view, "bound-key").IsTranslatable);
        Assert.True(Value(view, "static-key").IsTranslatable);

        Assert.False(Value(view, "bound-content").IsTranslatable);
        Assert.False(Binding(view, "bound-content").IsTranslatable);
        Assert.False(Value(view, "static-content").IsTranslatable);

        // Only the property marked: the same instance's description is still a key.
        Assert.True(Value(view, "static-content", ITextComponent.DescriptionProperty).IsTranslatable);
    }

    [Fact]
    public void AnUntranslatablePropertyShouldBeRefusedAsContent()
        => Assert.Throws<InvalidOperationException>(static () => new TextComponent().AsContent(IVisualComponent.EnabledProperty));

    [Fact]
    public void AViewTitleShouldCompileWithItsArguments()
    {
        CompiledView titled = UIViewCompiler.Compile(new TitledView());
        CompiledView plain = UIViewCompiler.Compile(new ContentView());

        Assert.Equal("editor.title", titled.Title);
        Assert.Equal(new UIPhrase("editor.cards"), titled.TitleArguments!["page"]);
        Assert.Null(plain.TitleArguments);
    }

    private static CompiledUIPropertyValue Value(CompiledView view, string authoringId)
        => Value(view, authoringId, ITextBaseComponent.TitleProperty);

    private static CompiledUIPropertyValue Value(CompiledView view, string authoringId, NE.Standard.UI.Abstractions.Binding.Properties.UIProperty property)
    {
        UIComponentId id = view.Graph.GetRequiredComponentId(authoringId);

        Assert.True(view.State.TryGetValue(id, property, out CompiledUIPropertyValue? value));

        return value;
    }

    private static CompiledUIBinding Binding(CompiledView view, string authoringId)
    {
        UIComponentId id = view.Graph.GetRequiredComponentId(authoringId);

        return view.Bindings.All.Single(binding => binding.Address.Component.Id == id && binding.Address.Property == ITextBaseComponent.TitleProperty);
    }

    private sealed class ContentView : UIViewBase
    {
        protected override IVisualComponent CreateContent()
            => new ContainerComponent()
                .AddChild(new TextComponent("bound-key").BindTitle("Title"))
                .AddChild(new TextComponent("bound-content").BindTitle("Faction").AsContent(ITextBaseComponent.TitleProperty))
                .AddChild(new TextComponent("static-key").SetTitle("editor.cards"))
                .AddChild(new TextComponent("static-content").SetTitle("Human").SetDescription("editor.faction").AsContent(ITextBaseComponent.TitleProperty));
    }

    private sealed class TitledView : UIViewBase
    {
        public override string Title => "editor.title";

        public override IReadOnlyDictionary<string, object?>? TitleArguments { get; } = new Dictionary<string, object?> { ["page"] = new UIPhrase("editor.cards") };

        protected override IVisualComponent CreateContent()
            => new TextComponent().SetTitle("editor.cards");
    }
}
