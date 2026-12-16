using System.Collections.Generic;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Styling;

namespace NE.Test.Standard.UI.Web.Hosting;

/// <summary>A controller carrying one bound title and one bound visibility; <c>RenderedView</c> renders against it with no attached runtime.</summary>
internal sealed partial class WebTestRenderController : UIControllerBase
{
    [RecursiveMember]
    public partial string Title { get; set; } = "";

    [RecursiveMember]
    public partial UIVisibility Visibility { get; set; } = UIVisibility.Visible;
}

internal sealed class WebTestRenderView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.web-render";

    /// <summary>A session's values for the two bindings, as <c>RenderedView</c> paints them.</summary>
    public static NamedRenderValues Values(string title, UIVisibility visibility)
        => new(new Dictionary<string, object?> { [nameof(WebTestRenderController.Title)] = title, [nameof(WebTestRenderController.Visibility)] = visibility });

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new TextComponent("render-title").BindTitle(nameof(WebTestRenderController.Title)))
            .AddChild(new TextComponent("render-visibility").BindVisibility(nameof(WebTestRenderController.Visibility)))
            .AddChild(new ButtonComponent("render-icon-button").SetIcon("ms-add").SetTooltip("Add a target"))
            .AddChild(new ButtonComponent("render-titled-button").SetTitle("Add").SetTooltip("Add a target"))
            .AddChild(new ButtonComponent("render-mute-button").SetIcon("ms-add"))
            .AddChild(new TextInputComponent("render-inside-field").SetSize(UISize.Small).SetTitlePlacement(UIInputTitlePlacement.Inside).SetTitle("Weight"))
            .AddChild(new SelectComponent("render-inside-select").SetTitlePlacement(UIInputTitlePlacement.Inside).SetTitle("Operation"))
            .AddChild(new TextAreaComponent("render-inside-area").SetTitlePlacement(UIInputTitlePlacement.Inside).SetTitle("Note"))
            .AddChild(new SearchComponent("render-inside-search").SetTitlePlacement(UIInputTitlePlacement.Inside).SetTitle("Find"))
            .AddChild(new ImageInputComponent("render-inside-image").SetVariant(UIImageInputVariant.Inline).SetTitlePlacement(UIInputTitlePlacement.Inside).SetTitle("Photo"));

    protected override IReadOnlyList<UIDialog> CreateDialogs()
        => [
            new UIDialog
            {
                Key = "sized",
                Content = new TextComponent("sized-body"),
                Width = UIResponsive<UILayoutLength>.Create(UILayoutLength.Absolute(720), md: UILayoutLength.Absolute(960)),
                Height = UILayoutLength.Absolute(480),
                HorizontalAlignment = UIAlignment.End,
                Margin = new UIThickness(24, 24, 24, 24)
            },
            new UIDialog { Key = "plain", Content = new TextComponent("plain-body") },
            new UIDialog
            {
                Key = "column",
                Content = new TextComponent("column-body").SetWidth(UIResponsive<UILayoutLength>.Create(UILayoutLength.Fill(), md: UILayoutLength.Absolute(720))).SetMaxWidth(UILayoutLength.Fill()),
                Width = UIResponsive<UILayoutLength>.Create(UILayoutLength.Fill(), md: UILayoutLength.Auto())
            },
            new UIDialog { Key = "sheet", Content = new TextComponent("sheet-body"), Placement = UIDialogPlacement.Left, Width = UILayoutLength.Absolute(320) },
            new UIDialog { Key = "filled", Content = new TextComponent("filled-body"), Height = UILayoutLength.Fill(), Margin = new UIThickness(16, 12, 16, 20) },
            new UIDialog
            {
                Key = "titled",
                TitleId = "titled-title",
                AccessibleName = "Never read",
                Content = new StackPanelComponent("titled-body").AddChild(new TextComponent("titled-title").BindTitle(nameof(WebTestRenderController.Title)))
            },
            new UIDialog { Key = "labelled", AccessibleName = "Options", Content = new TextComponent("labelled-body") }
        ];
}
