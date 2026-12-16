using System;
using System.Linq;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Compilation;
using NE.Standard.UI.Compiled.Items;
using NE.Standard.UI.Compiled.Views;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using NE.Standard.UI.Primitives.Binding;
using Xunit;

namespace NE.Test.Standard.UI.Compilation;

/// <summary>
/// A host's rows carry what the page reads off them: what its templates bind, its rules, its keys, variants and abilities, and what
/// it declares — never a nested list nothing reads; a host whose reads cannot be known travels whole.
/// </summary>
public sealed class UIItemProjectionTests
{
    [Fact]
    public void ARowCarriesWhatItsTemplateBindsItsRulesItsKeysAndItsAbilities()
    {
        CompiledView view = UIViewCompiler.Compile(new ProjectedChatsView());
        UIItemProjection chats = Projection(view, "chats");

        Assert.False(chats.IsWhole);
        Assert.Equal(
            ["CanDrag", "CanRemove", "CanRename", "CanSelect", "CanShowContextMenu", "Group", "Id", "IsContent", "IsUnread", "Kind", "Last.Text", "Pinned", "Subtitle", "Time", "Title"],
            chats.Paths.Order(StringComparer.Ordinal)
        );
    }

    [Fact]
    public void ANestedListNothingReadsIsNotCarriedAndItsHostHasAProjectionOfItsOwn()
    {
        CompiledView view = UIViewCompiler.Compile(new ProjectedChatsView());

        Assert.DoesNotContain("History", Projection(view, "chats").Paths);
        Assert.Contains("Text", Projection(view, "history").Paths);
    }

    [Fact]
    public void ARowsOuterRowIsReadThroughAParentScopedBindingInsideTheNestedList()
    {
        CompiledView view = UIViewCompiler.Compile(new ProjectedChatsView());

        // The message's own text reads the chat's subtitle: the chat carries it, the message does not.
        Assert.Contains("Subtitle", Projection(view, "chats").Paths);
        Assert.DoesNotContain("Subtitle", Projection(view, "history").Paths);
    }

    [Fact]
    public void AValueIsLeftOutOnlyWhereEveryReaderReadsTheSameFromAnAbsentKey()
    {
        CompiledView view = UIViewCompiler.Compile(new ProjectedChatsView());
        UIItemProjection chats = Projection(view, "chats");

        // Bound alone, with the control's default for a fallback.
        Assert.Equal(false, Member(chats, "IsUnread").Fallback);
        Assert.True(Member(chats, "IsUnread").HasFallback);

        // Bound with an authored value for a fallback, and read by a rule as well: the rule reads what it is sent.
        Assert.False(Member(chats, "Pinned").HasFallback);

        // An ability's refusal is its false; an absent one reads as allowed.
        Assert.Equal(true, Member(chats, "CanSelect").Fallback);
        Assert.Equal(false, Member(chats, "IsContent").Fallback);

        // A key a rule or a variant reads is never left out.
        Assert.False(Member(chats, "Kind").HasFallback);
        Assert.False(Member(chats, "Time").HasFallback);
        Assert.False(Member(chats, "Id").HasFallback);
    }

    [Fact]
    public void TwoBindingsFallingBackToDifferentValuesKeepTheValue()
    {
        CompiledView view = UIViewCompiler.Compile(new ConflictingFallbacksView());

        Assert.False(Member(Projection(view, "rows"), "Busy").HasFallback);
    }

    [Fact]
    public void AHostThatReadsItsRowsRawOrWhoseQueryIsBoundTravelsWhole()
    {
        CompiledView view = UIViewCompiler.Compile(new WholeHostsView());

        Assert.True(Projection(view, "raw").IsWhole);
        Assert.True(Projection(view, "queried").IsWhole);
        Assert.True(Projection(view, "itself").IsWhole);
    }

    [Fact]
    public void WhatAHostDeclaresItReadsIsCarried()
    {
        CompiledView view = UIViewCompiler.Compile(new WholeHostsView());

        Assert.Contains("Extra.Code", Projection(view, "declared").Paths);
    }

    [Fact]
    public void AMenuCarriesItsEntriesKeysForItsSubEntriesAndNotTheEntriesThemselves()
    {
        CompiledView view = UIViewCompiler.Compile(new WholeHostsView());
        UIItemProjection menu = Projection(view, "menu");
        UIItemProjectionMember items = Member(menu, "Items");

        Assert.NotNull(items.Inner);
        Assert.Equal(["Id"], items.Inner.Members.Select(static member => member.Name));
        Assert.Contains("Expanded", menu.Paths);
        Assert.Contains("Kind", menu.Paths);
    }

    private static UIItemProjection Projection(CompiledView view, string host)
        => view.ItemProjections.For(view.Graph.GetRequiredComponentId(host));

    private static UIItemProjectionMember Member(UIItemProjection projection, string name)
        => projection.TryGetMember(name, out UIItemProjectionMember? member) ? member : throw new InvalidOperationException($"'{name}' is not projected.");
}

/// <summary>A list of chats, each with its messages; the row reads some of the chat, a message reads its text and the chat's subtitle.</summary>
internal sealed class ProjectedChatsView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.projected-chats";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new TextInputComponent("search"))
            .AddChild(new ItemsViewComponent("chats")
                .BindItems("Chats")
                .SetTemplateKeyProperty("Kind")
                .FilterBy("search", IInputComponent.ValueProperty, "Pinned")
                .SortBy("Time")
                .SetTemplate(new ContainerComponent()
                    .AddChild(new TextComponent().BindTitle("Title", UIBindingScope.Relative).BindLoading("IsUnread", UIBindingScope.Relative))
                    .AddChild(new TextComponent().BindTitle("Last.Text", UIBindingScope.Relative).SetLoading(true).BindLoading("Pinned", UIBindingScope.Relative))
                    .AddChild(new ItemsViewComponent("history")
                        .BindItems("History", UIBindingScope.Relative)
                        .SetTemplate(new TextComponent().BindTitle("Text", UIBindingScope.Relative).BindDescription("Subtitle", UIBindingScope.Parent))
                    )
                )
            );
}

/// <summary>One property bound twice in a row, each binding falling back to another value.</summary>
internal sealed class ConflictingFallbacksView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.conflicting-fallbacks";

    protected override IVisualComponent CreateContent()
        => new ItemsViewComponent("rows")
            .BindItems("Rows")
            .SetTemplate(new ContainerComponent()
                .AddChild(new TextComponent().BindLoading("Busy", UIBindingScope.Relative))
                .AddChild(new TextComponent().SetLoading(true).BindLoading("Busy", UIBindingScope.Relative))
            );
}

/// <summary>Hosts whose reads the compile cannot know, one that declares a read of its own, and a menu.</summary>
internal sealed class WholeHostsView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.whole-hosts";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new ItemsViewComponent("raw")
                .BindItems("Rows")
                .ReadsWholeItems()
                .SetTemplate(new TextComponent().BindTitle("Title", UIBindingScope.Relative))
            )
            .AddChild(new ItemsViewComponent("queried")
                .BindItems("Rows")
                .BindQuery("Query")
                .SetTemplate(new TextComponent().BindTitle("Title", UIBindingScope.Relative))
            )
            .AddChild(new ItemsViewComponent("itself")
                .BindItems("Rows")
                .SetTemplate(new TextComponent().BindTitle(".", UIBindingScope.Relative))
            )
            .AddChild(new ItemsViewComponent("declared")
                .BindItems("Rows")
                .AddItemReads("Extra.Code")
                .SetTemplate(new TextComponent().BindTitle("Title", UIBindingScope.Relative))
            )
            .AddChild(new MenuComponent("menu").BindItems("Entries"));
}
