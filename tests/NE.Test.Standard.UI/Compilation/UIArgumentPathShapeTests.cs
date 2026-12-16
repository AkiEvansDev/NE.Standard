using System;
using NE.Standard.UI.Abstractions.Binding;
using NE.Standard.UI.Abstractions.Interaction;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Compilation;
using NE.Standard.UI.Compiled.Views;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using NE.Standard.UI.Components.Foundation.Items;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Primitives.Styling;
using Xunit;

namespace NE.Test.Standard.UI.Compilation;

/// <summary>
/// An argument's path is walked through every shape a row comes in — a list's default template and its variants, a group header, a
/// table's cells, a tree's nodes, a list in a row, a context menu in a row and its entries' submenu — and refused only where the
/// walk is certain every drawn row lacks it; where the row may never be drawn (a variant, a header, a submenu) it is a warning.
/// </summary>
public sealed class UIArgumentPathShapeTests
{
    /// <summary>An emoji panel: variants chosen by a key, a context menu whose entries' submenu stands one row further out.</summary>
    [Fact]
    public void AContextMenuInAVariantRowPassesTheRowsProperty()
    {
        ButtonComponent emoji = new ButtonComponent()
            .BindTitle(nameof(UITestShapeItem.Emoji), UIBindingScope.Relative)
            .SetContextMenu(new MenuComponent()
                .SetItems([new MenuItem { Id = "pin", Title = "Pin" }])
                .OnItemClick(nameof(UITestShapeController.Act), UIAction.ArgCurrentItemKey("action"), UIAction.ArgParent("id", nameof(UITestShapeItem.Emoji)))
            );

        CompiledView view = Compile(new ItemsViewComponent()
            .BindItems(nameof(UITestShapeController.Items))
            .Virtualized()
            .SetLayoutType(UIItemsLayoutType.Wrap)
            .SetTemplateKeyProperty(nameof(UITestShapeItem.Kind))
            .SetFallbackTemplateKey("catalogue")
            .AddTemplateVariant("catalogue", emoji)
        );

        // The menu's own entries read the row; its entries' submenu would read an entry, but no declared entry has sub-entries, so it is
        // never drawn and says nothing.
        Assert.Empty(view.Warnings);
    }

    /// <summary>A declared entry with sub-entries draws the submenu, whose own entries are walked again: Parent there is that entry.</summary>
    [Fact]
    public void AStaticMenuWithASubEntryStillWalksItsSubmenu()
    {
        MenuItem more = new() { Id = "more", Title = "More" };

        more.Items.Add(new MenuItem { Id = "pin", Title = "Pin" });

        CompiledView view = Compile(Rows(new ButtonComponent()
            .SetContextMenu(new MenuComponent()
                .SetItems([more])
                .OnItemClick(nameof(UITestShapeController.Act), UIAction.ArgCurrentItemKey("action"), UIAction.ArgParent("id", nameof(UITestShapeItem.Emoji)))
            )
        ));

        Assert.Contains(view.Warnings, static warning => warning.Kind == UICompileWarningKind.Advisory && warning.Message.Contains("holds has a public property 'Emoji'", StringComparison.Ordinal));
    }

    /// <summary>
    /// The walk reads Parent as a press does at each level: an entry's is the row, a sub-entry's the entry, so one path the entry
    /// has is advice only for the entries, which the row lacks it for, and the submenu says nothing.
    /// </summary>
    [Fact]
    public void ASubEntrysParentIsItsEntryAndAnEntrysTheRow()
    {
        MenuItem more = new() { Id = "more", Title = "More" };

        more.Items.Add(new MenuItem { Id = "pin", Title = "Pin" });

        CompiledView view = Compile(Rows(new ButtonComponent()
            .SetContextMenu(new MenuComponent()
                .SetItems([more])
                .OnItemClick(nameof(UITestShapeController.Act), UIAction.ArgCurrentItemKey("action"), UIAction.ArgParent("id", nameof(MenuItem.Title)))
            )
        ));

        Assert.Contains(view.Warnings, static warning => warning.Message.Contains($"'{nameof(UITestShapeItem)}' has no public property 'Title'", StringComparison.Ordinal));
        Assert.DoesNotContain(view.Warnings, static warning => warning.Message.Contains("holds has a public property", StringComparison.Ordinal));
    }

    /// <summary>A menu of bound entries may hold any, so its submenu keeps its advice.</summary>
    [Fact]
    public void ABoundMenuKeepsItsSubmenusAdvice()
    {
        CompiledView view = Compile(new ContainerComponent()
            .AddChild(new MenuComponent()
                .BindItems(nameof(UITestShapeController.Entries))
                .OnItemClick(nameof(UITestShapeController.Act), UIAction.ArgCurrentItemKey("action"), UIAction.ArgParent("id", "Missing"))
            )
        );

        Assert.Contains(view.Warnings, static warning => warning.Kind == UICompileWarningKind.Advisory && warning.Message.Contains("'Missing'", StringComparison.Ordinal));
    }

    [Fact]
    public void AContextMenuInADefaultRowPassesTheRowsProperty()
        => Assert.NotNull(Compile(Rows(new ButtonComponent()
            .SetContextMenu(new MenuComponent()
                .SetItems([new MenuItem { Id = "pin", Title = "Pin" }])
                .OnItemClick(nameof(UITestShapeController.Act), UIAction.ArgCurrentItemKey("action"), UIAction.ArgParent("id", nameof(UITestShapeItem.Emoji)))
            )
        )));

    [Fact]
    public void ARowsMissingPropertyInTheDefaultTemplateIsRefused()
        => Assert.Throws<InvalidOperationException>(() => Compile(Rows(new ButtonComponent().OnClick(nameof(UITestShapeController.Act), UIAction.ArgRelative("id", "Missing")))));

    [Fact]
    public void ARowsMissingPropertyInAVariantIsAWarning()
    {
        CompiledView view = Compile(new ItemsViewComponent()
            .BindItems(nameof(UITestShapeController.Items))
            .SetTemplateKeyProperty(nameof(UITestShapeItem.Kind))
            .AddTemplateVariant("pinned", new ButtonComponent().OnClick(nameof(UITestShapeController.Act), UIAction.ArgRelative("id", "Missing")))
        );

        Assert.Contains(view.Warnings, static warning => warning.Kind == UICompileWarningKind.Advisory && warning.Message.Contains("'Missing'", StringComparison.Ordinal));
    }

    [Fact]
    public void AVariantRowsOwnPropertyCompiles()
        => Assert.NotNull(Compile(new ItemsViewComponent()
            .BindItems(nameof(UITestShapeController.Items))
            .SetTemplateKeyProperty(nameof(UITestShapeItem.Kind))
            .AddTemplateVariant("pinned", new ButtonComponent().OnClick(nameof(UITestShapeController.Act), UIAction.ArgRelative("id", nameof(UITestShapeItem.Emoji))))
        ));

    [Fact]
    public void AGroupHeaderPassesItsRowsProperty()
        => Assert.NotNull(Compile(new ItemsViewComponent()
            .BindItems(nameof(UITestShapeController.Items))
            .SetTemplate(new TextComponent().BindTitle(nameof(UITestShapeItem.Emoji), UIBindingScope.Relative))
            .SetGroupTemplate(new ButtonComponent().OnClick(nameof(UITestShapeController.Act), UIAction.ArgGroupKey("action"), UIAction.ArgRelative("id", nameof(UITestShapeItem.Group))))
        ));

    [Fact]
    public void ATableCellPassesItsRowsProperty()
        => Assert.NotNull(Compile(new TableComponent()
            .BindItems(nameof(UITestShapeController.Items))
            .AddColumn("Emoji", new ButtonComponent().OnClick(nameof(UITestShapeController.Act), UIAction.ArgRelative("id", nameof(UITestShapeItem.Emoji))))
        ));

    [Fact]
    public void ATableCellsMissingPropertyIsRefused()
        => Assert.Throws<InvalidOperationException>(() => Compile(new TableComponent()
            .BindItems(nameof(UITestShapeController.Items))
            .AddColumn("Emoji", new ButtonComponent().OnClick(nameof(UITestShapeController.Act), UIAction.ArgRelative("id", "Missing")))
        ));

    [Fact]
    public void ATreeNodePassesItsOwnProperty()
        => Assert.NotNull(Compile(new TreeComponent()
            .BindItems(nameof(UITestShapeController.Nodes))
            .OnItemClick(nameof(UITestShapeController.Act), UIAction.ArgRelative("id", nameof(TreeNode.ParentId)))
        ));

    [Fact]
    public void AListInARowPassesItsOwnRowAndTheOuterOne()
        => Assert.NotNull(Compile(Rows(new ItemsViewComponent()
            .BindItems(nameof(UITestShapeItem.Parts), UIBindingScope.Relative)
            .SetTemplate(new ButtonComponent().OnClick(
                nameof(UITestShapeController.Act),
                UIAction.ArgRelative("action", nameof(UITestShapePart.Name)),
                UIAction.ArgParent("id", nameof(UITestShapeItem.Emoji))
                )
            )
        )));

    [Fact]
    public void AListInARowsMissingOuterPropertyIsRefused()
        => Assert.Throws<InvalidOperationException>(() => Compile(Rows(new ItemsViewComponent()
            .BindItems(nameof(UITestShapeItem.Parts), UIBindingScope.Relative)
            .SetTemplate(new ButtonComponent().OnClick(nameof(UITestShapeController.Act), UIAction.ArgParent("id", "Missing")))
        )));

    [Fact]
    public void AStaticListsRowPassesItsItemsProperty()
        => Assert.NotNull(Compile(new ItemsViewComponent()
            .SetItems([new UITestShapeItem { Id = "a", Emoji = "🙂" }])
            .SetTemplate(new ButtonComponent().OnClick(nameof(UITestShapeController.Act), UIAction.ArgRelative("id", nameof(UITestShapeItem.Emoji))))
        ));

    private static ItemsViewComponent Rows(IVisualComponent template)
        => new ItemsViewComponent().BindItems(nameof(UITestShapeController.Items)).SetTemplate(template);

    private static CompiledView Compile(IVisualComponent content)
        => UIViewCompiler.Compile(new UITestShapeView(content), typeof(UITestShapeController));
}

/// <summary>A row as an emoji panel's: a group, a template key, and every member init-only.</summary>
internal sealed partial class UITestShapeItem : RecursiveObservable, IBindableGroup
{
    [RecursiveMember(false)]
    public string Id { get; init; } = string.Empty;

    [RecursiveMember(false)]
    public string Emoji { get; init; } = string.Empty;

    [RecursiveMember(false)]
    public string? Group { get; init; }

    [RecursiveMember(false)]
    public string Kind { get; init; } = "catalogue";

    [RecursiveMember(false)]
    public RecursiveCollection<UITestShapePart> Parts { get; } = [];
}

internal sealed partial class UITestShapePart : RecursiveObservable, IBindableItem
{
    [RecursiveMember(false)]
    public string Id { get; init; } = string.Empty;

    [RecursiveMember(false)]
    public string Name { get; init; } = string.Empty;
}

internal sealed partial class UITestShapeController : UIControllerBase
{
    [RecursiveMember(false)]
    public RecursiveCollection<UITestShapeItem> Items { get; } = [];

    [RecursiveMember(false)]
    public RecursiveCollection<TreeNode> Nodes { get; } = [];

    [RecursiveMember(false)]
    public RecursiveCollection<MenuItem> Entries { get; } = [];

    public object? Last { get; private set; }

    [UICommand]
    public void Act(string? action = null, string? id = null)
        => Last = (action, id);
}

internal sealed class UITestShapeView(IVisualComponent content) : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.argument-shapes";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent().AddChild(content);
}
