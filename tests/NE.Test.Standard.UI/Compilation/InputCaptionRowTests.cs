using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Compilation;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Compiled.Views;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Primitives.Styling;
using Xunit;

namespace NE.Test.Standard.UI.Compilation;

/// <summary>
/// An input whose renderer keeps its caption on top whatever its title placement asks — a text area, the checkboxes of a multi-select,
/// an image input other than its inline row — draws a caption row over its box, so a button beside it stands level with the box.
/// </summary>
public sealed class InputCaptionRowTests
{
    [Fact]
    public void AButtonBesideATextAreaAskedForAnInsideCaptionStandsOnItsBox()
    {
        TextAreaComponent area = new TextAreaComponent("notes").SetTitle("Notes").SetTitlePlacement(UIInputTitlePlacement.Inside);
        ButtonComponent button = new ButtonComponent("send").SetTitle("Send");
        StackPanelComponent row = new StackPanelComponent("row").SetOrientation(UIOrientation.Horizontal).AddChild(area).AddChild(button);

        CompiledView view = UIViewCompiler.Compile(new UITestCaptionRowView(row), null);

        Assert.Equal(UIFieldBoxAlignment.Medium, BoxesOf(view, button.Id));
    }

    [Fact]
    public void ATextAreaAskedForAnInsideCaptionStillHasACaptionRow()
        => Assert.Equal(UISize.Medium, UIFieldBoxes.CaptionRowBox(new TextAreaComponent().SetTitle("Notes").SetTitlePlacement(UIInputTitlePlacement.Inside), UIResponsiveTier.Base));

    [Fact]
    public void MultiSelectCheckboxesAskedForAnInsideCaptionStillHaveACaptionRow()
    {
        MultiSelectComponent checkboxes = new MultiSelectComponent().SetVariant(UIMultiSelectVariant.Checkboxes).SetTitle("Tags").SetTitlePlacement(UIInputTitlePlacement.Inside);
        MultiSelectComponent chips = new MultiSelectComponent().SetTitle("Tags").SetTitlePlacement(UIInputTitlePlacement.Inside);

        Assert.Equal(UISize.Medium, UIFieldBoxes.CaptionRowBox(checkboxes, UIResponsiveTier.Base));
        Assert.Null(UIFieldBoxes.CaptionRowBox(chips, UIResponsiveTier.Base));
    }

    [Fact]
    public void OnlyAnInlineImageInputOrRowFileInputTakesAnInsideCaption()
    {
        ImageInputComponent picture = new ImageInputComponent().SetTitle("Photo").SetTitlePlacement(UIInputTitlePlacement.Inside);
        ImageInputComponent inline = new ImageInputComponent().SetVariant(UIImageInputVariant.Inline).SetTitle("Photo").SetTitlePlacement(UIInputTitlePlacement.Inside);
        FileInputComponent tiles = new FileInputComponent().SetVariant(UIFileInputVariant.Tiles).SetTitle("Files").SetTitlePlacement(UIInputTitlePlacement.Inside);
        FileInputComponent row = new FileInputComponent().SetTitle("File").SetTitlePlacement(UIInputTitlePlacement.Inside);

        Assert.Equal(UISize.Medium, UIFieldBoxes.CaptionRowBox(picture, UIResponsiveTier.Base));
        Assert.Null(UIFieldBoxes.CaptionRowBox(inline, UIResponsiveTier.Base));
        Assert.Equal(UISize.Medium, UIFieldBoxes.CaptionRowBox(tiles, UIResponsiveTier.Base));
        Assert.Null(UIFieldBoxes.CaptionRowBox(row, UIResponsiveTier.Base));
    }

    [Fact]
    public void AnUntitledInputWithHeaderActionDrawsACaptionRowOverItsBox()
    {
        TextInputComponent untitledWithHeaderAction = new TextInputComponent("api-key")
            .SetHeaderAction(new ButtonComponent().SetTitle("Generate"));
        ButtonComponent save = new ButtonComponent("save").SetTitle("Save");
        StackPanelComponent row = new StackPanelComponent("row")
            .SetOrientation(UIOrientation.Horizontal)
            .AddChild(untitledWithHeaderAction)
            .AddChild(save);

        CompiledView view = UIViewCompiler.Compile(new UITestCaptionRowView(row), null);

        Assert.Equal(UISize.Medium, UIFieldBoxes.CaptionRowBox(untitledWithHeaderAction, UIResponsiveTier.Base));
        Assert.Equal(UIFieldBoxAlignment.Medium, BoxesOf(view, save.Id));
    }

    private static UIFieldBoxAlignment? BoxesOf(CompiledView view, string id)
        => view.State.TryGetValue(view.Graph.GetRequiredComponentId(id), IVisualComponent.AlignWithFieldBoxesProperty, out CompiledUIPropertyValue? value) && value.Value is UIResponsive<UIFieldBoxAlignment> boxes ? boxes.Resolve(UIResponsiveTier.Base) : null;
}

internal sealed class UITestCaptionRowView(IVisualComponent root) : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.input-caption-row";

    protected override IVisualComponent CreateContent()
        => root;
}
