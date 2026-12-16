using System;
using System.Linq;
using NE.Standard.UI.Abstractions.Interaction;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Compilation;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Compiled.Views;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Primitives.Binding;
using Xunit;

namespace NE.Test.Standard.UI.Compilation;

/// <summary>
/// A fixed index or key is read inside a row's item; read from the controller, before any row, the view does not compile.
/// </summary>
public sealed class UIFixedPathTests
{
    [Fact]
    public void AContextOnOneElementOfAControllerCollectionIsRefused()
    {
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => UIViewCompiler.Compile(new FixedPathView(new ContainerComponent("phase")
            .BindContext("Phases[0]")
            .AddChild(new TextComponent().BindTitle("Title", UIBindingScope.Relative))
        )));

        Assert.Contains("'phase' binds its context to 'Phases[0]'", error.Message, StringComparison.Ordinal);
        Assert.Contains("item template", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AContextOnOneElementByKeyIsRefused()
    {
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => UIViewCompiler.Compile(new FixedPathView(new ContainerComponent("phase")
            .BindContext("Phases[\"f0\"]")
            .AddChild(new ItemsViewComponent().BindItems("Cards", UIBindingScope.Relative))
        )));

        Assert.Contains("'phase' binds its context to 'Phases[\"f0\"]'", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ABindingReadingOneElementOfAControllerCollectionIsRefused()
    {
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => UIViewCompiler.Compile(new FixedPathView(new TextComponent("title").BindTitle("Groups[0].SubItems[2].Title"))));

        Assert.Contains("'title' binds 'Title' to 'Groups[0].SubItems[2].Title'", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ItemsBoundUnderOneElementOfAControllerCollectionAreRefused()
    {
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => UIViewCompiler.Compile(new FixedPathView(new ItemsViewComponent("cards").BindItems("Phases[0].Cards"))));

        Assert.Contains("'cards' binds 'Items' to 'Phases[0].Cards'", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AnArgumentReadingOneElementOfAControllerCollectionCompiles()
        => _ = UIViewCompiler.Compile(new FixedPathView(new ButtonComponent("take").OnClick("Take", UIAction.ArgRoot("phase", "Phases[0].Title"))));

    [Fact]
    public void AFixedSegmentInsideARowsItemCompiles()
    {
        CompiledView compiled = UIViewCompiler.Compile(new FixedPathView(new ItemsViewComponent()
            .BindItems("Orders")
            .SetTemplate(new ContainerComponent()
                .AddChild(new TextComponent("price").BindTitle("Lines[1].Price", UIBindingScope.Relative))
                .AddChild(new ContainerComponent()
                    .BindContext("Lines[\"first\"]", UIBindingScope.Relative)
                    .AddChild(new TextComponent("first").BindTitle("Price", UIBindingScope.Relative))
                )
            )
        ));

        CompiledUIBinding price = BindingOf(compiled, "price");

        Assert.Equal("Orders[].Lines[].Price", compiled.Templates.GetRequired(price.TemplateId).Template);
        Assert.Equal([CompiledUIBindingParameterKind.Dynamic, CompiledUIBindingParameterKind.Fixed], price.Parameters.Select(parameter => parameter.Kind));
        Assert.Equal(1, price.Parameters[1].Value);
        Assert.Equal("first", BindingOf(compiled, "first").Parameters[1].Value);
    }

    private static CompiledUIBinding BindingOf(CompiledView compiled, string authoringId)
        => compiled.Bindings.All.Single(binding => binding.Kind == CompiledUIBindingKind.ComponentProperty && compiled.Graph.GetRequired(binding.Address.Component.Id).AuthoringId == authoringId);

    private sealed class FixedPathView(IVisualComponent content) : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.fixed-path";

        protected override IVisualComponent CreateContent()
            => content;
    }
}
