using System;
using NE.Standard.UI.Abstractions.Binding.Properties;
using NE.Standard.UI.Abstractions.Interaction;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Compilation;
using NE.Standard.UI.Compiled.Debugging;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Compiled.Views;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Primitives.Interaction;
using Xunit;

namespace NE.Test.Standard.UI.Compilation;

/// <summary>
/// A value-copying interaction writes its source's value into a target property on the page, as it is: the target must be bindable and
/// take the source's type, which the compiler checks — a number takes a number, a text property the reader's words, anything else its
/// own type.
/// </summary>
public sealed class UICopyValueInteractionTests
{
    [Fact]
    public void ACopyIsWrittenOnTheTargetAndNamesTheSourcesValue()
    {
        ContainerComponent picture = new ContainerComponent("picture").InteractCopyValue("dim", ISurfaceComponent.BackgroundImageDimProperty);

        UIInteraction interaction = Assert.Single(picture.Interactions);

        Assert.Equal(UIInteractionActionKind.CopyValue, interaction.ActionKind);
        Assert.Equal(UIInteractionSourceKind.Property, interaction.SourceKind);
        Assert.Equal("dim", interaction.ComponentId);
        Assert.Equal(IInputComponent.ValueProperty, interaction.SourceProperty);
        Assert.Equal(ISurfaceComponent.BackgroundImageDimProperty, interaction.TargetProperty);
        Assert.Null(interaction.Effect);
        Assert.Null(interaction.TrueValue);
    }

    [Fact]
    public void ACopyIntoAPropertyThatCannotBeBoundIsRefusedAsItIsWritten()
    {
        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => new TextInputComponent().InteractCopyValue("source", IInputComponent.ValidationPresentationProperty));

        Assert.Contains("does not support binding", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ASliderCopiedIntoAPicturesDimCompilesToACopyOfTheSlidersValue()
    {
        CompiledView view = Compile(new ContainerComponent("picture").InteractCopyValue("dim", ISurfaceComponent.BackgroundImageDimProperty));

        CompiledUIInteraction interaction = Assert.Single(view.Interactions.All);

        Assert.Equal(UIInteractionActionKind.CopyValue, interaction.ActionKind);
        Assert.Equal(UIInteractionSourceKind.Property, interaction.SourceKind);
        Assert.Equal(IInputComponent.ValueProperty, interaction.Source!.Value.Property);
        Assert.Equal(ISurfaceComponent.BackgroundImageDimProperty, interaction.Target!.Value.Property);
        Assert.Null(interaction.SourceEvent);
        Assert.Null(interaction.Effect);
        Assert.Null(interaction.TrueValue);
        Assert.Null(interaction.FalseValue);
        Assert.Same(interaction, Assert.Single(view.Interactions.GetBySource(interaction.Source.Value)));
    }

    [Fact]
    public void ATextFieldCopiedIntoATitleAndAColourIntoABackgroundCompile()
    {
        CompiledView view = Compile(
            new TextComponent("title").InteractCopyValue("name", ITextBaseComponent.TitleProperty),
            new ContainerComponent("swatch").InteractCopyValue("colour", ISurfaceComponent.BackgroundProperty)
        );

        Assert.Equal(2, view.Interactions.All.Count);
    }

    [Fact]
    public void AWholeNumberTargetRefusesAFraction()
    {
        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => Compile(new TextAreaComponent("notes").InteractCopyValue("dim", TextAreaComponent.RowsProperty)));

        Assert.Contains("'notes' copies 'dim.Value' (Decimal) into 'Rows' (Int32), which cannot take it", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ANumberTargetRefusesText()
    {
        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => Compile(new ContainerComponent("picture").InteractCopyValue("name", ISurfaceComponent.BackgroundImageDimProperty)));

        Assert.Contains("copies 'name.Value' (String) into 'BackgroundImageDim' (Double)", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ACopyFromAComponentNotOnThePageIsRefused()
    {
        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => Compile(new ContainerComponent("picture").InteractCopyValue("nowhere", ISurfaceComponent.BackgroundImageDimProperty)));

        Assert.Contains("'nowhere' was not found", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ACopyFromAPropertyTheSourceDoesNotHaveIsRefused()
    {
        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => Compile(new ContainerComponent("picture").InteractCopyValue("dim", new UIProperty("Brightness"), ISurfaceComponent.BackgroundImageDimProperty)));

        Assert.Contains("'Brightness'", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void TheDebugGraphSaysACopyComparesNothing()
    {
        var graph = Compile(new ContainerComponent("picture").InteractCopyValue("dim", ISurfaceComponent.BackgroundImageDimProperty)).ToDebugGraph();

        Assert.Contains(".BackgroundImageDim <= ", graph, StringComparison.Ordinal);
        Assert.Contains(".Value copy", graph, StringComparison.Ordinal);
    }

    /// <summary>The page every case shares: the sources a copy may name, and the components that copy from them.</summary>
    private static CompiledView Compile(params IVisualComponent[] targets)
        => UIViewCompiler.Compile(new CopyView(targets), null);

    private sealed class CopyView(IVisualComponent[] targets) : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.copy-value";

        protected override IVisualComponent CreateContent()
        {
            StackPanelComponent root = new StackPanelComponent()
                .AddChild(new SliderComponent("dim").SetRange(0, 1).SetStep(0.05m))
                .AddChild(new TextInputComponent("name"))
                .AddChild(new ColorInputComponent("colour"));

            foreach (IVisualComponent target in targets)
                _ = root.AddChild(target);

            return root;
        }
    }
}
