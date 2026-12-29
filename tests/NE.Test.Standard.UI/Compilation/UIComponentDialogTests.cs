using System;
using System.Linq;
using System.Reflection;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Compilation;
using NE.Standard.UI.Compiled.Views;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Primitives.Styling;
using Xunit;

namespace NE.Test.Standard.UI.Compilation;

/// <summary>A component's dialogs are the view's: collected from anywhere in the tree, a dialog's content included, and compiled beside the declared ones.</summary>
public sealed class UIComponentDialogTests
{
    [Fact]
    public void ComponentDialogsAreCollectedBesideTheViewsOwn()
    {
        UITestComponentDialogView view = new();

        Assert.Equal(["declared", "editor", "nested"], view.Dialogs.Select(static dialog => dialog.Key).Order());

        CompiledView compiled = UIViewCompiler.Compile(view);

        Assert.Equal(3, compiled.Dialogs.Length);
    }

    [Fact]
    public void EveryDialogOptionReachesTheCompiledDialog()
    {
        UIDialog dialog = new()
        {
            Key = "options",
            Content = new TextComponent("options-body"),
            Surface = UISurfaceStyle.Background,
            Placement = UIDialogPlacement.Left,
            Width = UILayoutLength.Absolute(400),
            MinWidth = UILayoutLength.Absolute(200),
            MaxWidth = UILayoutLength.Absolute(600),
            Height = UILayoutLength.Absolute(300),
            MinHeight = UILayoutLength.Absolute(100),
            MaxHeight = UILayoutLength.Absolute(500),
            HorizontalAlignment = UIAlignment.Start,
            VerticalAlignment = UIAlignment.End,
            Margin = new UIThickness(1, 2, 3, 4),
            Modal = false,
            CloseOnBackdrop = false,
            CloseOnEscape = false,
            LoadingMode = UISurfaceLoadingMode.Fresh,
            AccessibleName = "Options"
        };
        UIDialog unset = new() { Key = "unset", Content = new TextComponent("unset-body") };

        CompiledDialog compiled = Assert.Single(UIViewCompiler.Compile(new UITestDialogOptionsView(dialog)).Dialogs);

        foreach (PropertyInfo option in typeof(UIDialog).GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            // The title is named by its authored id and compiled to its component's (DialogTitleIsResolvedToItsComponent).
            if (option.Name is nameof(UIDialog.Key) or nameof(UIDialog.Content) or nameof(UIDialog.TitleId))
                continue;

            PropertyInfo? twin = typeof(CompiledDialog).GetProperty(option.Name);

            Assert.True(twin is not null, $"CompiledDialog has no {option.Name}.");
            Assert.True(!Equals(option.GetValue(dialog), option.GetValue(unset)), $"The test leaves {option.Name} at its default; set it.");
            Assert.Equal(option.GetValue(dialog), twin.GetValue(compiled));
        }
    }

    [Fact]
    public void DialogTitleIsResolvedToItsComponent()
    {
        UIDialog dialog = new()
        {
            Key = "rename",
            TitleId = "rename-title",
            Content = new StackPanelComponent("rename-body").AddChild(new TextComponent("rename-title").SetTitle("Rename"))
        };

        CompiledView view = UIViewCompiler.Compile(new UITestDialogOptionsView(dialog));
        CompiledDialog compiled = Assert.Single(view.Dialogs);

        Assert.Equal("rename-title", view.Graph.GetRequired(compiled.TitleComponentId!.Value).AuthoringId);
        Assert.Null(Assert.Single(UIViewCompiler.Compile(new UITestDialogOptionsView(new UIDialog { Key = "plain", Content = new TextComponent("plain-body") })).Dialogs).TitleComponentId);
    }

    [Fact]
    public void ADialogTitleOutsideItsContentOrInATemplateIsRefused()
    {
        UIDialog outside = new() { Key = "rename", TitleId = "owner-text", Content = new TextComponent("rename-body") };
        UIDialog missing = new() { Key = "rename", TitleId = "nowhere", Content = new TextComponent("rename-body") };
        UIDialog inRow = new()
        {
            Key = "rename",
            TitleId = "row-title",
            Content = new ItemsViewComponent("rename-rows").SetTemplate(new TextComponent("row-title"))
        };

        Assert.Contains("outside the dialog", Assert.Throws<InvalidOperationException>(() => UIViewCompiler.Compile(new UITestDialogOptionsView(outside, new TextComponent("owner-text")))).Message, StringComparison.Ordinal);
        Assert.Contains("does not hold", Assert.Throws<InvalidOperationException>(() => UIViewCompiler.Compile(new UITestDialogOptionsView(missing))).Message, StringComparison.Ordinal);
        Assert.Contains("in a template", Assert.Throws<InvalidOperationException>(() => UIViewCompiler.Compile(new UITestDialogOptionsView(inRow))).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ComponentDialogCollidingWithDeclaredDialogKeyFailsWhileRepeatedPreparationStaysIdempotent()
    {
        UIDialog declared = new() { Key = "shared", Content = new TextComponent("declared-shared") };
        TextComponent owner = new TextComponent("owner").AddDialog(new UIDialog { Key = "shared", Content = new TextComponent("owned-shared") });

        _ = Assert.Throws<InvalidOperationException>(() => UIViewCompiler.Compile(new UITestDialogOptionsView(declared, owner)));

        UITestComponentDialogView valid = new();
        Assert.Equal(3, valid.Dialogs.Count);
        Assert.Equal(3, UIViewValidation.PrepareAndValidate(valid).Length);
    }
}

internal sealed class UITestComponentDialogView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.component-dialogs";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent().AddChild(new TextComponent("owner")
            .SetTitle("Owner")
            .AddDialog(new UIDialog { Key = "editor", Content = new TextComponent("editor-body").SetTitle("Editor").AddDialog(new UIDialog { Key = "nested", Content = new TextComponent("nested-body") }) })
        );

    protected override System.Collections.Generic.IReadOnlyList<UIDialog> CreateDialogs()
        => [new UIDialog { Key = "declared", Content = new TextComponent("declared-body") }];
}

internal sealed class UITestDialogOptionsView(UIDialog dialog, IVisualComponent? content = null) : UIViewBase
{
    protected override IVisualComponent CreateContent()
        => content is null ? new ContainerComponent() : new ContainerComponent().AddChild(content);

    protected override System.Collections.Generic.IReadOnlyList<UIDialog> CreateDialogs()
        => [dialog];
}
