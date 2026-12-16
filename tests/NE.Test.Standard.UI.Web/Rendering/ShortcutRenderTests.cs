using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Effects;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using NE.Standard.UI.Web.Abstractions.Rendering;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// A chord is one attribute on the control it presses, a button's and a menu entry's alike, which the page's registry reads and the
/// client writes in the control's tooltip; an entry also shows it at its end. A view's own chords travel as its content's events.
/// </summary>
public sealed class ShortcutRenderTests
{
    [Fact]
    public async Task AButtonWearsItsChordAndOneWithoutWearsNone()
    {
        var html = await RenderedView.RenderAsync<ShortcutView>();

        Assert.Contains($"{WebAttributes.Shortcut}=\"Ctrl+S\"", RenderedView.FirstTag(From(html, "save")), StringComparison.Ordinal);
        Assert.DoesNotContain(WebAttributes.Shortcut, RenderedView.FirstTag(From(html, "revert")), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AMenuEntryWearsItsChordAndShowsItAtItsEnd()
    {
        // The entry itself, not the template every entry is drawn from, which holds no title.
        var html = await RenderedView.RenderAsync<ShortcutView>();
        var entry = html[html.LastIndexOf("<a ", html.IndexOf(">Export<", StringComparison.Ordinal), StringComparison.Ordinal)..];

        Assert.Contains($"{WebAttributes.Shortcut}=\"Ctrl+Shift+E\"", RenderedView.FirstTag(entry), StringComparison.Ordinal);
        Assert.Contains("<span class=\"ui-menu-item__shortcut\">Ctrl+Shift+E</span>", entry, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AViewsOwnChordsTravelAsItsContentsEventAndInteraction()
    {
        (_, WebRenderMetadata metadata) = await RenderedView.RenderResultAsync<ShortcutView>();

        Assert.Contains(metadata.Events, compiled => compiled.Address.EventName == "shortcut:Ctrl+Enter");
        Assert.Contains(metadata.Interactions, compiled => compiled.SourceEvent?.EventName == "shortcut:/" && compiled.Effect is not null);
    }

    /// <summary>The rendered component named <paramref name="name"/>, from its opening tag on.</summary>
    private static string From(string html, string name)
    {
        var at = html.IndexOf($"{WebAttributes.Name}=\"{name}\"", StringComparison.Ordinal);

        Assert.True(at >= 0, $"No component named {name}.");

        return html[html.LastIndexOf('<', at, StringComparison.Ordinal)..];
    }

    internal sealed class ShortcutView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.render-shortcuts";

        protected override IReadOnlyList<UIShortcut> CreateShortcuts()
            =>
            [
                new UIShortcut("/", new FocusEffect("search")),
                new UIShortcut("Ctrl+Enter", nameof(RenderedViewController.Act))
            ];

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new TextInputComponent("search"))
                .AddChild(new ButtonComponent("save").SetTitle("Save").SetShortcut("Ctrl+S"))
                .AddChild(new ButtonComponent("revert").SetTitle("Revert"))
                .AddChild(new MenuComponent().AddItems([new MenuItem { Id = "export", Title = "Export", Shortcut = "Ctrl+Shift+E" }]));
    }
}
