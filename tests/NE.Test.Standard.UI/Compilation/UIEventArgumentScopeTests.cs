using System;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Compiled.Indexes;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Compiled.Resolution;
using Xunit;

namespace NE.Test.Standard.UI.Compilation;

/// <summary>
/// An event's argument reads only the rows its component stands in: a row off the click's stack has no key in the click's address, and
/// the chain's first keys would answer with another row's value. The view refuses it when it compiles, and the resolver when it runs.
/// </summary>
public sealed class UIEventArgumentScopeTests
{
    private static readonly UIComponentId Page = new(1);
    private static readonly UIComponentId Orders = new(2);
    private static readonly UIComponentId OrderRow = new(3);
    private static readonly UIComponentId Save = new(4);
    private static readonly UIComponentId Notes = new(5);
    private static readonly UIComponentId NoteRow = new(6);

    private static readonly UICompiledBindingSourceIndex Sources = new([new CompiledUIBindingSource { Id = new UIBindingSourceId(1), Kind = CompiledUIBindingSourceKind.Controller }]);
    private static readonly UICompiledBindingTemplateIndex Templates = new([new CompiledUIBindingTemplate { Id = new UIBindingTemplateId(1), SourceId = new UIBindingSourceId(1), Template = "Items[]", ParameterCount = 1 }]);

    [Fact]
    public void AnArgumentOfARowTheClickStandsInCompilesAndReadsItsKey()
    {
        CompiledUIEvent pressed = Pressed(OrderRow);

        _ = new UIEventIndex([pressed], Sources, Templates, CreateGraph());
        CompiledUIActionArgumentResolution resolution = CompiledUIActionArgumentResolver.Resolve(pressed.Arguments[0], Sources, Templates, ["order-7"], CreateGraph().GetItemScopes(Save));

        Assert.Equal("Items[\"order-7\"]", resolution.Path?.ToString());
    }

    [Fact]
    public void AnArgumentOfARowOffTheClicksStackIsRefusedWhenTheViewCompiles()
    {
        InvalidOperationException refusal = Assert.Throws<InvalidOperationException>(() => new UIEventIndex([Pressed(NoteRow)], Sources, Templates, CreateGraph()));

        Assert.Contains("does not stand in", refusal.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AnArgumentOfARowOffTheClicksStackIsRefusedRatherThanReadOffTheFirstKey()
    {
        CompiledUIEvent pressed = Pressed(NoteRow);

        _ = Assert.Throws<InvalidOperationException>(() => CompiledUIActionArgumentResolver.Resolve(pressed.Arguments[0], Sources, Templates, ["order-7"], CreateGraph().GetItemScopes(Save)));
    }

    [Fact]
    public void AComponentsItemScopesAreItsRowRootsOutermostFirst()
    {
        UIComponentGraph graph = CreateGraph();

        Assert.Equal([OrderRow], graph.GetItemScopes(Save));
        Assert.Equal([OrderRow], graph.GetItemScopes(OrderRow));
        Assert.Empty(graph.GetItemScopes(Orders));
        Assert.Empty(graph.GetItemScopes(new UIComponentId(99)));
    }

    /// <summary>A page holding a list of orders, a save button in each row, and a list of notes beside it.</summary>
    private static UIComponentGraph CreateGraph()
        => new([
            Node(Page, null, defines: false, Orders, Notes),
            Node(Orders, Page, defines: false, OrderRow),
            Node(OrderRow, Orders, defines: true, Save),
            Node(Save, OrderRow, defines: false),
            Node(Notes, Page, defines: false, NoteRow),
            Node(NoteRow, Notes, defines: true)
        ]);

    private static UIComponentNode Node(UIComponentId id, UIComponentId? parent, bool defines, params UIComponentId[] children)
        => new()
        {
            AuthoringId = $"c{id.Value}",
            TypeKey = "test",
            ComponentId = id,
            ContextId = new UIContextId(1),
            ParentId = parent,
            DefinesContextParameter = defines,
            Children = children
        };

    /// <summary>The save button's press, its one argument read off the row <paramref name="row"/> starts.</summary>
    private static CompiledUIEvent Pressed(UIComponentId row)
        => new()
        {
            Id = new UIEventId(1),
            Address = new CompiledUIEventAddress(Save, "click"),
            Command = "Save",
            Arguments =
            [
                new CompiledUIActionArgument
                {
                    Name = "item",
                    Kind = CompiledUIActionArgumentKind.Binding,
                    SourceId = new UIBindingSourceId(1),
                    TemplateId = new UIBindingTemplateId(1),
                    Parameters = [CompiledUIBindingParameter.Dynamic(row)],
                    DynamicParameterComponentIds = [row]
                }
            ]
        };
}
