using System;
using System.Collections.Generic;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Abstractions.Interaction;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Compilation;
using NE.Standard.UI.Compiled.Items;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Compiled.Views;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.Foundation.Inputs;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Primitives.Interaction;
using NE.Standard.UI.Primitives.Styling;
using Xunit;

namespace NE.Test.Standard.UI.Compilation;

/// <summary>Pins compiler invariants across implied property values, nested item scopes, view fingerprints, and template key paths.</summary>
public sealed class UICompilationRegressionTests
{
    [Fact]
    public void ImpliedClickableValueParticipatesInProjectionFallbacksFirstPaintAndInteractionTargets()
    {
        CompiledView view = UIViewCompiler.Compile(new ImpliedClickableView(), null);

        UIItemProjection projection = view.ItemProjections.For(view.Graph.GetRequiredComponentId("cards"));
        Assert.True(projection.TryGetMember("CanOpen", out UIItemProjectionMember? canOpen));
        Assert.True(canOpen.HasFallback);
        Assert.Equal(true, canOpen.Fallback);

        UIPropertyAddress hintVisibility = new(view.Graph.GetRequiredComponentId("hint"), IVisualComponent.VisibilityProperty);
        Assert.True(view.Interactions.TryGetFirstPaintValue(hintVisibility, out var firstPaint));
        Assert.Equal(UIVisibility.Visible, firstPaint);

        UIComponentId targetCardId = view.Graph.GetRequiredComponentId("target-card");
        CompiledUIInteraction rule = Assert.Single(view.Interactions.All, candidate => candidate.Target == new UIPropertyAddress(targetCardId, IClickableComponent.ClickableProperty));
        Assert.Equal(true, rule.FalseValue);
    }

    [Fact]
    public void ExplicitRootContextInsideItemRowKeepsParameterDepthAndNestedRootItemsPreserveEnclosingScopes()
    {
        CompiledView view = UIViewCompiler.Compile(new ScopedRowContextsView(), null);

        UIComponentId rootScopedNoteId = view.Graph.GetRequiredComponentId("root-note");
        UIComponentNode rootScopedNote = view.Graph.GetRequired(rootScopedNoteId);
        Assert.Equal(1, rootScopedNote.ContextParameterCount);

        CompiledUIBinding noteBinding = Assert.Single(view.Bindings.All, candidate => candidate.Address.Component.Id == rootScopedNoteId);
        Assert.Empty(noteBinding.Parameters);
        Assert.Equal("Shared.Note", view.Templates.GetRequired(noteBinding.TemplateId).Template);

        UIComponentId innerTagId = view.Graph.GetRequiredComponentId("inner-tag");
        UIComponentNode innerTag = view.Graph.GetRequired(innerTagId);
        Assert.Equal(2, innerTag.ContextParameterCount);

        CompiledUIBinding tagBinding = Assert.Single(view.Bindings.All, candidate => candidate.Address.Component.Id == innerTagId);
        Assert.Equal(2, tagBinding.Parameters.Length);
        Assert.Equal(CompiledUIBindingParameterKind.Scope, tagBinding.Parameters[0].Kind);
        Assert.Equal(CompiledUIBindingParameterKind.Dynamic, tagBinding.Parameters[1].Kind);
        Assert.Equal("GlobalTags[].Label", view.Templates.GetRequired(tagBinding.TemplateId).Template);
    }

    [Fact]
    public void ViewFingerprintChangesWhenTitleStateBindingsDialogsEventsInteractionsOrValidationsChange()
    {
        var baseline = Fingerprint(new FingerprintProbeView());

        Assert.NotEqual(baseline, Fingerprint(new FingerprintProbeView(TitleText: "Updated")));
        Assert.NotEqual(baseline, Fingerprint(new FingerprintProbeView(PlaceholderText: "Enter code")));
        Assert.NotEqual(baseline, Fingerprint(new FingerprintProbeView(BoundPath: "OtherField")));
        Assert.NotEqual(baseline, Fingerprint(new FingerprintProbeView(IncludeDialog: true)));
        Assert.NotEqual(baseline, Fingerprint(new FingerprintProbeView(EventArgName: "otherId")));
        Assert.NotEqual(baseline, Fingerprint(new FingerprintProbeView(InteractionMatch: "ready")));
        Assert.NotEqual(baseline, Fingerprint(new FingerprintProbeView(ValidationMessage: "Enter a longer code.")));
    }

    [Fact]
    public void SetTemplateKeyPropertyRefusesIndexersAndWholeItemDotProjectsAsWhole()
    {
        _ = Assert.Throws<ArgumentException>(() => new ItemsViewComponent().SetTemplateKeyProperty("Items[0]"));
        _ = Assert.Throws<ArgumentException>(() => new ItemsViewComponent().SetTemplateKeyProperty<IndexedTemplateRow>(static x => x.Items[0]));

        CompiledView dotVariantView = UIViewCompiler.Compile(new WholeDotProjectionView(), null);
        Assert.True(dotVariantView.ItemProjections.For(dotVariantView.Graph.GetRequiredComponentId("by-key")).IsWhole);
        Assert.True(dotVariantView.ItemProjections.For(dotVariantView.Graph.GetRequiredComponentId("by-filter")).IsWhole);
    }

    private static string Fingerprint(IUIView view)
        => UIViewCompiler.Compile(view, null).Fingerprint;

    private sealed class ImpliedClickableView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.implied-clickable-regression";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new SwitchComponent("lock-toggle"))
                .AddChild(new CardComponent("source-card")
                    .OnClick("OpenCard")
                    .SetContent(new TextComponent().SetTitle("Card"))
                )
                .AddChild(new TextComponent("hint")
                    .SetTitle("Card is clickable")
                    .Interact("source-card", IClickableComponent.ClickableProperty, IVisualComponent.VisibilityProperty, UIComparisonOperator.Equal, true, UIVisibility.Visible, UIVisibility.Collapsed)
                )
                .AddChild(new CardComponent("target-card")
                    .OnClick("OpenTarget")
                    .SetContent(new TextComponent().SetTitle("Target"))
                    .InteractCopyValue("lock-toggle", IClickableComponent.ClickableProperty)
                )
                .AddChild(new ItemsViewComponent("cards")
                    .BindItems("Cards")
                    .SetTemplate(new CardComponent()
                        .OnClick("OpenRow")
                        .BindClickable("CanOpen", UIBindingScope.Relative)
                        .SetContent(new TextComponent().BindTitle("Title", UIBindingScope.Relative))
                    )
                );
    }

    private sealed class ScopedRowContextsView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.scoped-row-contexts-regression";

        protected override IVisualComponent CreateContent()
            => new ItemsViewComponent("outer")
                .BindItems("Rows")
                .SetTemplate(new ContainerComponent()
                    .AddChild(new TextComponent("root-note")
                        .BindContext("Shared", UIBindingScope.Root)
                        .BindTitle("Note", UIBindingScope.Relative)
                    )
                    .AddChild(new ItemsViewComponent("inner")
                        .BindItems("GlobalTags", UIBindingScope.Root)
                        .SetTemplate(new TextComponent("inner-tag").BindTitle("Label", UIBindingScope.Relative))
                    )
                );
    }

    private sealed class FingerprintProbeView(string TitleText = "Base", string PlaceholderText = "Enter name", string BoundPath = "Name", bool IncludeDialog = false, string EventArgName = "id", string InteractionMatch = "go", string ValidationMessage = "Required") : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.fingerprint-probe";

        public override string Title => TitleText;

        protected override IReadOnlyList<UIDialog> CreateDialogs()
            => IncludeDialog
                ? [new UIDialog { Key = "confirm", Content = new ContainerComponent() }]
                : [];

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new TextInputComponent("other"))
                .AddChild(new TextInputComponent("field")
                    .SetPlaceholder(PlaceholderText)
                    .BindValue(BoundPath)
                    .ValidateAgainst("other", UIComparisonOperator.NotEqual, ValidationMessage)
                )
                .AddChild(new ButtonComponent("save")
                    .SetTitle("Save")
                    .OnClick("Save", UIAction.Arg(EventArgName, "x"))
                    .Interact("field", IInputComponent.ValueProperty, IVisualComponent.EnabledProperty, UIComparisonOperator.Equal, InteractionMatch, true, false)
                );
    }

    private sealed class WholeDotProjectionView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.whole-dot-projection";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new TextInputComponent("q"))
                .AddChild(new ItemsViewComponent("by-key")
                    .BindItems("Rows")
                    .SetTemplateKeyProperty(".")
                    .SetTemplate(new TextComponent().BindTitle("Title", UIBindingScope.Relative))
                )
                .AddChild(new ItemsViewComponent("by-filter")
                    .BindItems("Rows")
                    .FilterBy("q", IInputComponent.ValueProperty, ".")
                    .SetTemplate(new TextComponent().BindTitle("Title", UIBindingScope.Relative))
                );
    }

    private sealed record IndexedTemplateRow(string[] Items);
}
