using System;
using System.Collections.Generic;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using Xunit;

namespace NE.Test.Standard.UI.Compilation;

/// <summary>A placement or a size that cannot hold is refused when the view's regions are built, naming what carries it.</summary>
public sealed class UIViewLayoutValidationTests
{
    [Fact]
    public void APlacementAtColumnZeroIsRefusedNamingTheComponent()
    {
        UITestLayoutView view = new(new ContainerComponent().AddChild(new TextComponent("misplaced").SetPlacement(0, 1)));

        InvalidOperationException refusal = Assert.Throws<InvalidOperationException>(() => view.Regions);

        Assert.Contains("'misplaced'", refusal.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ANegativeWidthIsRefusedNamingTheComponent()
    {
        UITestLayoutView view = new(new ContainerComponent().AddChild(new TextComponent("too-narrow").SetWidth(UILayoutLength.Absolute(-1))));

        InvalidOperationException refusal = Assert.Throws<InvalidOperationException>(() => view.Regions);

        Assert.Contains("'too-narrow'", refusal.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ADialogWithANegativeWidthIsRefusedNamingTheDialog()
    {
        UITestLayoutView view = new(new ContainerComponent(), new UIDialog { Key = "editor", Content = new TextComponent(), Width = UILayoutLength.Absolute(-1) });

        InvalidOperationException refusal = Assert.Throws<InvalidOperationException>(() => view.Regions);

        Assert.Contains("'editor'", refusal.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ANegativePaddingAtABreakpointIsRefusedNamingTheComponent()
    {
        UITestLayoutView view = new(new ContainerComponent("cramped").SetPadding(UIResponsive<UIThickness>.Create(UIThickness.Uniform(8), md: UIThickness.Uniform(-4))));

        InvalidOperationException refusal = Assert.Throws<InvalidOperationException>(() => view.Regions);

        Assert.Contains("'cramped'", refusal.Message, StringComparison.Ordinal);
        Assert.Contains("Padding", refusal.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ANegativeBorderThicknessIsRefusedNamingTheComponent()
    {
        UITestLayoutView view = new(new ContainerComponent().AddChild(new KeyValueActionComponent("thin").SetBorderThickness(UIThickness.All(1, -1, 1, 1))));

        InvalidOperationException refusal = Assert.Throws<InvalidOperationException>(() => view.Regions);

        Assert.Contains("'thin'", refusal.Message, StringComparison.Ordinal);
        Assert.Contains("BorderThickness", refusal.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ANegativeBorderAtAnyBreakpointIsRefused()
    {
        UITestLayoutView thickness = new(new ContainerComponent().AddChild(new SurfaceComponent("framed").SetBorderThickness(UIThickness.Uniform(0), md: UIThickness.Uniform(-1))));
        UITestLayoutView radius = new(new ContainerComponent().AddChild(new SurfaceComponent("rounded").SetBorderRadius(UICornerRadius.Uniform(8), xl: UICornerRadius.Uniform(-2))));

        Assert.Contains("BorderThickness", Assert.Throws<InvalidOperationException>(() => thickness.Regions).Message, StringComparison.Ordinal);
        Assert.Contains("BorderRadius", Assert.Throws<InvalidOperationException>(() => radius.Regions).Message, StringComparison.Ordinal);
    }

    /// <summary>A padding or a corner a component declares past the shared interfaces is held to the same rule.</summary>
    [Fact]
    public void AListsNegativePaddingAndAnImagesNegativeCornerAreRefused()
    {
        UITestLayoutView padding = new(new ContainerComponent().AddChild(new ItemsViewComponent("padded-list").SetPadding(UIThickness.Uniform(-4))));
        UITestLayoutView corner = new(new ContainerComponent().AddChild(new ImageComponent("cut-image").SetBorderRadius(UICornerRadius.Uniform(-2))));

        InvalidOperationException listRefusal = Assert.Throws<InvalidOperationException>(() => padding.Regions);
        InvalidOperationException imageRefusal = Assert.Throws<InvalidOperationException>(() => corner.Regions);

        Assert.Contains("'padded-list'", listRefusal.Message, StringComparison.Ordinal);
        Assert.Contains("Padding", listRefusal.Message, StringComparison.Ordinal);
        Assert.Contains("'cut-image'", imageRefusal.Message, StringComparison.Ordinal);
        Assert.Contains("BorderRadius", imageRefusal.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AnInvalidAspectRatioAtAnyBreakpointIsRefused()
    {
        UITestLayoutView image = new(new ContainerComponent().AddChild(new ImageComponent("bad-ratio-img").SetAspectRatio(UIAspectRatio.Square, md: new UIAspectRatio(16, 0))));
        UITestLayoutView surface = new(new ContainerComponent().AddChild(new SurfaceComponent("bad-ratio-surface").SetAspectRatio(new UIAspectRatio(-1, 2))));

        Assert.Contains("AspectRatio", Assert.Throws<InvalidOperationException>(() => image.Regions).Message, StringComparison.Ordinal);
        Assert.Contains("AspectRatio", Assert.Throws<InvalidOperationException>(() => surface.Regions).Message, StringComparison.Ordinal);
    }

    /// <summary>A negative margin is legitimate CSS — pulling a component over its neighbour — so it is let through.</summary>
    [Fact]
    public void ANegativeMarginIsLetThrough()
    {
        UITestLayoutView view = new(new ContainerComponent().AddChild(new TextComponent("pulled").SetMargin(UIThickness.All(0, -8, 0, 0))));

        Assert.NotEmpty(view.Regions);
    }

    [Fact]
    public void AViewThatHoldsBuildsItsRegions()
    {
        UITestLayoutView view = new(new ContainerComponent().AddChild(new TextComponent("placed").SetPlacement(1, 1).SetWidth(UILayoutLength.Absolute(120))));

        Assert.NotEmpty(view.Regions);
    }
}

internal sealed class UITestLayoutView(IVisualComponent content, UIDialog? dialog = null) : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.layout-validation";

    protected override IVisualComponent CreateContent()
        => content;

    protected override IReadOnlyList<UIDialog> CreateDialogs()
        => dialog is null ? [] : [dialog];
}
