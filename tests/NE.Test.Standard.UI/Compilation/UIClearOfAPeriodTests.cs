using System;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Compilation;
using NE.Standard.UI.Compiled.Views;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using Xunit;

namespace NE.Test.Standard.UI.Compilation;

/// <summary>A field editing a period draws no clear: one asked of it, set or bound, is an advisory rather than a setting ignored unsaid.</summary>
public sealed class UIClearOfAPeriodTests
{
    [Fact]
    public void AClearAskedOfAPeriodIsAdvised()
    {
        CompiledView view = UIViewCompiler.Compile(new ClearView(), null);

        Assert.Contains(view.Warnings, static warning => warning.Kind == UICompileWarningKind.Advisory && warning.Message.Contains("'period'", StringComparison.Ordinal));
        Assert.Contains(view.Warnings, static warning => warning.Kind == UICompileWarningKind.Advisory && warning.Message.Contains("'bound-period'", StringComparison.Ordinal));
        Assert.DoesNotContain(view.Warnings, static warning => warning.Message.Contains("'single'", StringComparison.Ordinal));
        Assert.DoesNotContain(view.Warnings, static warning => warning.Message.Contains("'plain-period'", StringComparison.Ordinal));
    }

    private sealed class ClearView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.clear-of-a-period";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new DateInputComponent("period").SetIsRange().SetShowClearButton())
                .AddChild(new DateTimeInputComponent("bound-period").SetIsRange().BindShowClearButton("Clears"))
                .AddChild(new DateInputComponent("single").SetShowClearButton())
                .AddChild(new DateInputComponent("plain-period").SetIsRange());
    }
}
