using System;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Web.Abstractions.Rendering;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// The ground of the row an action bar stands over is a part of the host's <c>SelectionStyle</c>: unset, the stylesheet's wash;
/// set, its own custom property on the host — Transparent for a list whose rows are cards that cover it.
/// </summary>
public sealed class SelectionStyleBarGroundRenderTests
{
    [Fact]
    public async Task AnActionBarGroundIsWrittenOnlyWhereTheSelectionStyleNamesOne()
    {
        var html = await RenderedView.RenderAsync<BarGroundView>();
        var named = html[html.LastIndexOf('<', html.IndexOf($"{WebAttributes.Name}=\"named\"", StringComparison.Ordinal), StringComparison.Ordinal)..];
        var plain = html[html.LastIndexOf('<', html.IndexOf($"{WebAttributes.Name}=\"plain\"", StringComparison.Ordinal), StringComparison.Ordinal)..];

        Assert.Contains("--ui-selected-bar-ground:", RenderedView.FirstTag(named), StringComparison.Ordinal);
        Assert.DoesNotContain("--ui-selected-bar-ground", RenderedView.FirstTag(plain), StringComparison.Ordinal);
        Assert.Contains("--ui-selected-foreground: var(--ui-color-surface)", RenderedView.FirstTag(plain), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AFilledSelectionGroundPairsItsOnColorUnlessAnExplicitForegroundIsNamed()
    {
        var html = await RenderedView.RenderAsync<FilledGroundView>();
        var accent = html[html.LastIndexOf('<', html.IndexOf($"{WebAttributes.Name}=\"accent\"", StringComparison.Ordinal), StringComparison.Ordinal)..];
        var custom = html[html.LastIndexOf('<', html.IndexOf($"{WebAttributes.Name}=\"custom\"", StringComparison.Ordinal), StringComparison.Ordinal)..];
        var surface = html[html.LastIndexOf('<', html.IndexOf($"{WebAttributes.Name}=\"surface\"", StringComparison.Ordinal), StringComparison.Ordinal)..];

        Assert.Contains("--ui-selected-foreground: var(--ui-color-on-accent)", RenderedView.FirstTag(accent), StringComparison.Ordinal);
        Assert.Contains("--ui-selected-foreground: var(--ui-color-on-surface)", RenderedView.FirstTag(custom), StringComparison.Ordinal);
        Assert.DoesNotContain("--ui-selected-foreground", RenderedView.FirstTag(surface), StringComparison.Ordinal);
    }

    internal sealed class BarGroundView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.render-selection-bar-ground";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new ItemsViewComponent("named").SetSelectionStyle(new UISelectionStyle(null, null, null, null, ActionBarBackground: UIThemeColor.Transparent)).SetItems([new TextItem { Id = "1", Title = "One" }]))
                .AddChild(new ItemsViewComponent("plain").SetSelectionStyle(UISelectionStyle.Ground(UIThemeColor.Muted)).SetItems([new TextItem { Id = "1", Title = "One" }]));
    }

    internal sealed class FilledGroundView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.render-selection-filled-ground";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new ItemsViewComponent("accent").SetSelectionStyle(UISelectionStyle.Ground(UIThemeColor.Accent)).SetItems([new TextItem { Id = "1", Title = "One" }]))
                .AddChild(new ItemsViewComponent("custom").SetSelectionStyle(new UISelectionStyle(UIThemeColor.Accent, UIThemeColor.OnSurface, UISelectionMark.None, null)).SetItems([new TextItem { Id = "1", Title = "One" }]))
                .AddChild(new ItemsViewComponent("surface").SetSelectionStyle(UISelectionStyle.Ground(UIThemeColor.Surface)).SetItems([new TextItem { Id = "1", Title = "One" }]));
    }
}
