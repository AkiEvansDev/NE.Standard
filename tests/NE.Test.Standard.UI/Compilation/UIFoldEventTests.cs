using System;
using System.Collections.Generic;
using System.Linq;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Abstractions.Interaction;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Compilation;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Compiled.Views;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using NE.Standard.UI.Primitives.Constants;
using NE.Standard.UI.Primitives.Interaction;
using Xunit;

namespace NE.Test.Standard.UI.Compilation;

/// <summary>
/// Whatever a person folds as a whole — an expander, a collapsible panel, a menu folding to its rail — takes the same two fold events
/// in the same forms, from one contract, and compiles them onto itself.
/// </summary>
public sealed class UIFoldEventTests
{
    public static TheoryData<string> Folders => ["expander", "panel", "menu"];

    [Fact]
    public void EveryCollapsibleIsExpandable()
    {
        Assert.True(typeof(IExpandableComponent).IsAssignableFrom(typeof(ICollapsibleComponent)));
        Assert.True(typeof(IExpandableComponent).IsAssignableFrom(typeof(ExpanderComponent)));
    }

    [Theory]
    [MemberData(nameof(Folders))]
    public void TheBareFormsRegisterExpandAndCollapse(string kind)
    {
        IExpandableComponent component = Create(kind).OnExpand("Opened").OnCollapse("Closed");

        Assert.Equal([EventNames.Expand, EventNames.Collapse], component.Events.Select(static uiEvent => uiEvent.Name));
        Assert.Equal(["Opened", "Closed"], component.Events.Select(static uiEvent => uiEvent.Action.Command));
        Assert.All(component.Events, static uiEvent => Assert.Empty(uiEvent.Action.Arguments));
    }

    [Theory]
    [MemberData(nameof(Folders))]
    public void TheArgumentFormsCarryTheirArguments(string kind)
    {
        IExpandableComponent component = Create(kind)
            .OnExpand("Opened", UIAction.ArgRoot("section", "Section"))
            .OnCollapseLiteral("Closed", new KeyValuePair<string, object?>("mode", "draft"));

        UIActionArgument bound = Assert.Single(component.Events, static uiEvent => uiEvent.Name == EventNames.Expand).Action.Arguments["section"];
        UIActionArgument literal = Assert.Single(component.Events, static uiEvent => uiEvent.Name == EventNames.Collapse).Action.Arguments["mode"];

        Assert.Equal(UIActionArgumentKind.Binding, bound.Kind);
        Assert.Equal(UIActionArgumentKind.Literal, literal.Kind);
        Assert.Equal("draft", literal.Value);
    }

    [Fact]
    public void TheFormsKeepTheComponentsOwnType()
    {
        CollapsiblePanelComponent panel = new CollapsiblePanelComponent().OnCollapse("Closed").SetShowCollapseToggle(false);
        MenuComponent menu = new MenuComponent().OnExpandLiteral("Opened").SetShowCollapseToggle(true);

        Assert.Equal(EventNames.Collapse, Assert.Single(panel.Events).Name);
        Assert.Equal(EventNames.Expand, Assert.Single(menu.Events).Name);
    }

    [Fact]
    public void ALaterFormForOneEventReplacesTheEarlier()
    {
        CollapsiblePanelComponent component = new CollapsiblePanelComponent().OnExpand("First").OnExpand("Second");

        Assert.Equal("Second", Assert.Single(component.Events).Action.Command);
    }

    [Fact]
    public void EachFoldersEventsCompileOntoItself()
    {
        CompiledView view = UIViewCompiler.Compile(new FoldView([.. Folders.Select(static row => Create(row.Data).OnExpand("Opened").OnCollapseLiteral("Closed", new KeyValuePair<string, object?>("mode", "draft")))]), null);

        foreach (var kind in Folders.Select(static row => row.Data))
        {
            Assert.True(view.Graph.TryGetComponentId(kind, out UIComponentId id), $"No {kind}.");

            CompiledUIEvent[] events = [.. view.Events.All.Where(compiled => compiled.Address.ComponentId == id)];

            Assert.Equal([EventNames.Collapse, EventNames.Expand], events.Select(static compiled => compiled.Address.EventName).Order(StringComparer.Ordinal));
            Assert.Equal("Opened", Assert.Single(events, static compiled => compiled.Address.EventName == EventNames.Expand).Command);
            Assert.Equal("Closed", Assert.Single(events, static compiled => compiled.Address.EventName == EventNames.Collapse).Command);
        }
    }

    private static IExpandableComponent Create(string kind)
        => kind switch
        {
            "expander" => new ExpanderComponent(kind),
            "panel" => new CollapsiblePanelComponent(kind).SetContent(new StackPanelComponent()),
            "menu" => new MenuComponent(kind),
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null)
        };

    private sealed class FoldView(IVisualComponent[] children) : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.fold-events";

        protected override IVisualComponent CreateContent()
        {
            StackPanelComponent root = new();

            foreach (IVisualComponent child in children)
                _ = root.AddChild(child);

            return root;
        }
    }
}
