using System;
using NE.Standard.UI.Abstractions.Interaction;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Compilation;
using NE.Standard.UI.Compiled.Views;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using NE.Standard.UI.Components.BuiltIns.Templates;
using NE.Standard.UI.Components.Foundation.Items;
using NE.Standard.UI.Primitives.Binding;
using Xunit;

namespace NE.Test.Standard.UI.Compilation;

/// <summary>
/// A binding naming nothing is unresolved — what a test page refuses — only where the walk is certain, as an argument's path is
/// refused: in a template every row is drawn with, through the type every row reads. In a template a row may never be drawn
/// with (a variant, a menu's submenu) it is advice.
/// </summary>
public sealed class UIBindingPathShapeTests
{
    /// <summary>An emoji panel with a binding: the entries' submenu reads its entry, a static item, as Parent.</summary>
    [Fact]
    public void AMenusEntryBindingTheRowsPropertyInAVariantRowIsAdvice()
    {
        MenuComponent menu = new MenuComponent()
            .SetItems([new MenuItem { Id = "pin", Title = "Pin" }])
            .OnItemClick(nameof(UITestShapeController.Act), UIAction.ArgCurrentItemKey("action"), UIAction.ArgParent("id", nameof(UITestShapeItem.Emoji)));

        menu.OnClickableItemTemplates(static template => _ = ((DefaultMenuItemTemplate)template).BindTooltip(nameof(UITestShapeItem.Emoji), UIBindingScope.Parent));

        CompiledView view = Compile(new ItemsViewComponent()
            .BindItems(nameof(UITestShapeController.Items))
            .SetTemplateKeyProperty(nameof(UITestShapeItem.Kind))
            .SetFallbackTemplateKey("catalogue")
            .AddTemplateVariant("catalogue", new ButtonComponent().BindTitle(nameof(UITestShapeItem.Emoji), UIBindingScope.Relative).SetContextMenu(menu))
        );

        Assert.DoesNotContain(view.Warnings, static warning => warning.Kind == UICompileWarningKind.UnresolvedBinding);
    }

    [Fact]
    public void ARowsMissingBindingInAVariantIsAdviceAndInTheDefaultTemplateUnresolved()
    {
        CompiledView variant = Compile(new ItemsViewComponent()
            .BindItems(nameof(UITestShapeController.Items))
            .SetTemplateKeyProperty(nameof(UITestShapeItem.Kind))
            .AddTemplateVariant("pinned", new TextComponent().BindTitle("Missing", UIBindingScope.Relative))
        );
        CompiledView every = Compile(new ItemsViewComponent()
            .BindItems(nameof(UITestShapeController.Items))
            .SetTemplate(new TextComponent().BindTitle("Missing", UIBindingScope.Relative))
        );

        Assert.Equal(UICompileWarningKind.Advisory, Assert.Single(variant.Warnings, static warning => warning.Message.Contains("'Missing'", StringComparison.Ordinal)).Kind);
        Assert.Equal(UICompileWarningKind.UnresolvedBinding, Assert.Single(every.Warnings, static warning => warning.Message.Contains("'Missing'", StringComparison.Ordinal)).Kind);
    }

    private static CompiledView Compile(IVisualComponent content)
        => UIViewCompiler.Compile(new UITestShapeView(content), typeof(UITestShapeController));
}
