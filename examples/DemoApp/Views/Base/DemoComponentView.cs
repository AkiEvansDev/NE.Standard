using System.Collections.Generic;

namespace DemoApp.Views.Base;

/// <summary>An optional extra tab on a complex component page, placed between <c>Examples</c> and <c>Options</c>.</summary>
internal sealed record DemoComponentTab(string Key, string Title, IVisualComponent[] Content);

/// <summary>
/// A component's page, one route: query-synced tabs (<c>SetAddressKey("tab")</c>) leading with curated examples and any extra
/// style/invariant tabs, then the live <c>Preview</c> + <c>Options</c> playground, closed by where the component is composed for real.
/// </summary>
internal abstract class DemoComponentView : DemoView
{
    public const string ExamplesTabKey = "examples";
    public const string OptionsTabKey = "options";

    /// <summary>The screen or mechanism page that composes the component for real: its route and its sidebar label, or none.</summary>
    protected virtual (string Route, string Title)? ComposedIn => null;

    protected sealed override void DrawContent(WrapPanelComponent container)
    {
        TabsComponent tabs = new TabsComponent()
            .SetAddressKey("tab")
            .SetPlacement(1, 1, 24, 1);

        IVisualComponent[] examples = CreateExamples();

        if (examples.Length > 0)
            _ = tabs.AddTab(ExamplesTabKey, "demo.tab.examples", DemoUI.CreateTabPanel(examples));

        foreach (DemoComponentTab extra in CreateExtraTabs())
        {
            if (extra.Content.Length > 0)
                _ = tabs.AddTab(extra.Key, extra.Title, DemoUI.CreateTabPanel(extra.Content));
        }

        _ = tabs.AddTab(OptionsTabKey, "demo.tab.options", DemoUI.CreateTabPanel([CreatePreview(), CreateOptions()]));
        _ = container.AddChild(tabs);

        if (ComposedIn is (string route, string title))
            _ = container.AddChild(DemoUI.CreateComposedIn(route, title));
    }

    protected abstract ContainerComponent CreatePreview();

    protected abstract ContainerComponent CreateOptions();

    /// <summary>The primary examples in reading order: a band on its own, the rest in pairs (<see cref="DemoUI.CreateColumns"/>).</summary>
    protected virtual IVisualComponent[] CreateExamples()
        => [];

    /// <summary>Additional thematic tabs (matrices, invariants, data scale) placed between <c>Examples</c> and <c>Options</c>.</summary>
    protected virtual IReadOnlyList<DemoComponentTab> CreateExtraTabs()
        => [];
}
