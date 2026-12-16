using System;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Compilation;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Primitives.Styling;
using Xunit;

namespace NE.Test.Standard.UI.Compilation;

/// <summary>
/// A multi-select drawn as checkboxes has no field to type a tag in: free text written on the property past the setters, which
/// refuse the pair, fails the compile, so no platform draws it.
/// </summary>
public sealed class MultiSelectFreeTextTests
{
    [Fact]
    public void FreeTextPastTheSettersFailsTheCompile()
    {
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => UIViewCompiler.Compile(new UITestMultiSelectFreeTextView(UIMultiSelectVariant.Checkboxes), null));

        Assert.Contains("takes no free text", error.Message, StringComparison.Ordinal);
    }

    /// <summary>The rule is the component's own check, which the compile runs, not a second one of the compiler's.</summary>
    [Fact]
    public void TheComponentsOwnCheckRefusesFreeTextOnCheckboxes()
    {
        MultiSelectComponent select = new MultiSelectComponent().SetVariant(UIMultiSelectVariant.Checkboxes);

        select.AllowFreeText = true;

        _ = Assert.Throws<ArgumentException>(select.ValidateConfiguration);
    }

    [Fact]
    public void FreeTextOnChipsCompiles()
        => Assert.NotNull(UIViewCompiler.Compile(new UITestMultiSelectFreeTextView(UIMultiSelectVariant.Chips), null));
}

internal sealed class UITestMultiSelectFreeTextView(UIMultiSelectVariant variant) : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.multi-select-free-text";

    protected override IVisualComponent CreateContent()
    {
        MultiSelectComponent select = new MultiSelectComponent("tags").SetVariant(variant).SetOptions([new OptionItem { Id = "a", Title = "A" }]);

        select.AllowFreeText = true;

        return select;
    }
}
