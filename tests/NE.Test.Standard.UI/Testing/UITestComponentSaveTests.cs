using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Binding;
using NE.Standard.UI.Abstractions.Interaction;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Application;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Client;
using NE.Standard.UI.Compilation;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.Foundation.Inputs;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Primitives.Interaction;
using NE.Standard.UI.Startup;
using NE.Standard.UI.Testing;
using Xunit;

namespace NE.Test.Standard.UI.Testing;

public sealed partial class UITestComponentSaveTests
{
    [Fact]
    public async Task SaveAsyncValidatesFlushesHeldOnSubmitWithoutFormIdAndDispatchesReason()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        await using UITestApp app = UITestApp.Create<SelfSubmittingSaveStartup>();
        UITestPage page = await app.OpenAsync("/editor", cancellationToken: ct);
        SelfSubmittingSaveController controller = page.Controller<SelfSubmittingSaveController>();
        UIClientComponent editor = page.Component("editor");

        // Plain input and unhooked self-submitting editor refuse SaveAsync.
        _ = await Assert.ThrowsAsync<InvalidOperationException>(() => page.Component("plain").SaveAsync(cancellationToken: ct));
        _ = await Assert.ThrowsAsync<InvalidOperationException>(() => page.Component("unhooked").SaveAsync(cancellationToken: ct));

        // Submit validation blocks empty draft before value or command reaches the controller.
        _ = await editor.SetValueAsync("", ct);
        Assert.Equal("initial", controller.Document);

        UIClientCommandResult invalidSave = await editor.SaveAsync("validate", ct);
        Assert.False(invalidSave.Succeeded);
        Assert.False(invalidSave.Sent);
        Assert.Equal(0, controller.SaveCount);
        Assert.Equal("initial", controller.Document);

        // Held OnSubmit edit survives a background controller push until saved.
        _ = await editor.SetValueAsync("draft-v2", ct);
        await controller.Context.Runtime.InvokeAsync(() => controller.Document = "server-push", ct);
        await page.FlushAsync(ct);
        Assert.Equal("draft-v2", editor.Value);
        Assert.Equal("server-push", controller.Document);

        // SaveAsync with null reason dispatches "" and flushes held OnSubmit value ahead of OnSave.
        UIClientCommandResult firstSave = await editor.SaveAsync(cancellationToken: ct);
        Assert.True(firstSave.Succeeded);
        Assert.True(firstSave.Sent);
        Assert.Equal("draft-v2", controller.Document);
        Assert.Equal("draft-v2", controller.DocumentObservedInSave);
        Assert.Equal("", controller.LastReason);
        Assert.Equal(1, controller.SaveCount);

        // SaveAsync with explicit reason passes that reason to the save event argument.
        _ = await editor.SetValueAsync("draft-v3", ct);
        UIClientCommandResult reasonedSave = await editor.SaveAsync("auto", ct);
        Assert.True(reasonedSave.Succeeded);
        Assert.Equal("draft-v3", controller.Document);
        Assert.Equal("auto", controller.LastReason);
        Assert.Equal(2, controller.SaveCount);

        // Read-only and disabled components refuse SaveAsync.
        await controller.Context.Runtime.InvokeAsync(() => controller.ReadOnly = true, ct);
        await page.FlushAsync(ct);
        _ = await Assert.ThrowsAsync<InvalidOperationException>(() => editor.SaveAsync(cancellationToken: ct));
    }

    [Fact]
    public async Task ReplaceAllAndSyncReconcileRowsOnUITestPagePreservingSurvivingRowState()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        await using UITestApp app = UITestApp.Create<SelfSubmittingSaveStartup>();
        UITestPage page = await app.OpenAsync("/editor", cancellationToken: ct);
        SelfSubmittingSaveController controller = page.Controller<SelfSubmittingSaveController>();
        UIClientComponent list = page.Component("rows");

        Assert.Equal(["r1", "r2", "r3"], list.Rows.Select(static r => r.Key));

        // ReplaceAll reuses r1 and r3, adds r4, drops r2 in one refill pair.
        _ = await page.Component("replace-all").ClickAsync(ct);
        Assert.Equal(["r3", "r4", "r1"], list.Rows.Select(static r => r.Key));
        Assert.Equal("Three", list.Row("r3").ComponentBoundTo<SaveRowItem>(static x => x.Label).Title);

        // Sync removes r4, moves r1 ahead of r3, inserts r5, and updates r3's Label in place.
        _ = await page.Component("sync-rows").ClickAsync(ct);
        Assert.Equal(["r1", "r3", "r5"], list.Rows.Select(static r => r.Key));
        Assert.Equal("Three (synced)", list.Row("r3").ComponentBoundTo<SaveRowItem>(static x => x.Label).Title);
        Assert.Equal("Five", list.Row("r5").ComponentBoundTo<SaveRowItem>(static x => x.Label).Title);
        Assert.Equal(3, controller.Rows.Count);

        // Sync with update: null simultaneously moves, surrounds with new AddWithItems runs before/after, and replaces non-reference-equal rows carrying nested child collections.
        _ = await page.Component("sync-replace-nested").ClickAsync(ct);
        Assert.Equal(["r0", "r5", "r1", "r6"], list.Rows.Select(static r => r.Key));
        Assert.Equal("Zero", list.Row("r0").ComponentBoundTo<SaveRowItem>(static x => x.Label).Title);
        Assert.Equal(["t0"], list.Row("r0").Component("tags").Rows.Select(static r => r.Key));
        Assert.Equal("Five (replaced)", list.Row("r5").ComponentBoundTo<SaveRowItem>(static x => x.Label).Title);
        Assert.Equal(["t5a", "t5b"], list.Row("r5").Component("tags").Rows.Select(static r => r.Key));
        Assert.Equal("One (replaced)", list.Row("r1").ComponentBoundTo<SaveRowItem>(static x => x.Label).Title);
        Assert.Equal(["t1-new"], list.Row("r1").Component("tags").Rows.Select(static r => r.Key));
        Assert.Equal(["t6"], list.Row("r6").Component("tags").Rows.Select(static r => r.Key));

        // Whitespace FormId on a self-submitting editor is treated as unset across compiler and UIClientPage.
        UIClientComponent blankFormEditor = page.Component("blank-form-editor");
        _ = await blankFormEditor.SetValueAsync("blank-form-saved", ct);
        UIClientCommandResult blankSaved = await blankFormEditor.SaveAsync("blank", ct);
        Assert.True(blankSaved.Succeeded);
        Assert.Equal("blank-form-saved", controller.Secondary);
        Assert.Equal("blank", controller.LastReason);

        // Row-scoped self-submitting editor inside an ItemsView template preserves both the enclosing row key and the save reason.
        UIClientComponent rowEditor = list.Row("r5").Component("row-editor");
        _ = await rowEditor.SetValueAsync("Five (draft-saved)", ct);
        UIClientCommandResult rowSaved = await rowEditor.SaveAsync("row-auto", ct);
        Assert.True(rowSaved.Succeeded);
        Assert.Equal("r5:row-auto", controller.LastRowSave);
        _ = controller.Rows.TryGet("r5", out SaveRowItem? savedR5);
        Assert.Equal("Five (draft-saved)", savedR5?.Draft);

        // A non-input component declaring SubmitBufferedTargetToSource without FormId or IFormSubmittingComponent is refused at compile time.
        InvalidOperationException compileError = Assert.Throws<InvalidOperationException>(static () => UIViewCompiler.Compile(new NonInputOnSubmitView(), typeof(SelfSubmittingSaveController)));
        Assert.Contains("FormId", compileError.Message, StringComparison.Ordinal);
    }

    private sealed class SelfSubmittingSaveStartup : UIStartupBase
    {
        protected override void ConfigureApplication(UIApplicationBuilder builder)
            => _ = builder.Route<SelfSubmittingSaveView, SelfSubmittingSaveController>("/editor");
    }

    internal sealed partial class TestSaveCanvasComponent(string? id = null)
        : InputComponentBase<TestSaveCanvasComponent, string?>(id), IFormSubmittingComponent, IUIComponentDefinition
    {
        public const string SaveEventName = "test-canvas-save";
        public static string ComponentTypeKey => "TestSaveCanvas";

        public bool SubmitsForm(string eventName)
            => eventName == SaveEventName;

        public TestSaveCanvasComponent OnSave(string command, params KeyValuePair<string, UIActionArgument>[] arguments)
            => On(SaveEventName, command, arguments);
    }

    private sealed class SelfSubmittingSaveView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.testing.self-submitting-save";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new TestSaveCanvasComponent("editor")
                    .BindValue<SelfSubmittingSaveController>(static c => c.Document, mode: UIBindingMode.OnSubmit)
                    .BindIsReadOnly<SelfSubmittingSaveController>(static c => c.ReadOnly)
                    .Validate(UIValidationTrigger.Submit, UIComparisonOperator.Required, null, "Document is required.")
                    .OnSave(nameof(SelfSubmittingSaveController.Save), UIAction.ArgEventValue("reason", 0))
                )
                .AddChild(new TestSaveCanvasComponent("unhooked")
                    .BindValue<SelfSubmittingSaveController>(static c => c.Secondary)
                )
                .AddChild(new TextInputComponent("plain")
                    .BindValue<SelfSubmittingSaveController>(static c => c.Secondary)
                )
                .AddChild(new TestSaveCanvasComponent("blank-form-editor")
                    .SetFormId("   ")
                    .BindValue<SelfSubmittingSaveController>(static c => c.Secondary, mode: UIBindingMode.OnSubmit)
                    .OnSave(nameof(SelfSubmittingSaveController.Save), UIAction.ArgEventValue("reason", 0))
                )
                .AddChild(new ItemsViewComponent("rows")
                    .BindItems<SelfSubmittingSaveController>(static c => c.Rows)
                    .SetTemplate(new StackPanelComponent()
                        .AddChild(new TextComponent().BindTitle<SaveRowItem>(static x => x.Label, scope: UIBindingScope.Relative).AsContent(ITextBaseComponent.TitleProperty))
                        .AddChild(new TestSaveCanvasComponent("row-editor")
                            .BindValue<SaveRowItem>(static x => x.Draft, scope: UIBindingScope.Relative, mode: UIBindingMode.OnSubmit)
                            .OnSave(nameof(SelfSubmittingSaveController.SaveRow), UIAction.ArgCurrentItemKey("rowId"), UIAction.ArgEventValue("reason", 0))
                        )
                        .AddChild(new ItemsViewComponent("tags")
                            .BindItems<SaveRowItem>(static x => x.Tags, scope: UIBindingScope.Relative)
                            .SetTemplate(new TextComponent().BindTitle<SaveTagItem>(static t => t.Text, scope: UIBindingScope.Relative).AsContent(ITextBaseComponent.TitleProperty))
                        )
                    )
                )
                .AddChild(new ButtonComponent("replace-all").OnClick(nameof(SelfSubmittingSaveController.ReplaceRows)))
                .AddChild(new ButtonComponent("sync-rows").OnClick(nameof(SelfSubmittingSaveController.SyncRows)))
                .AddChild(new ButtonComponent("sync-replace-nested").OnClick(nameof(SelfSubmittingSaveController.SyncReplaceNestedRows)));
    }

    internal sealed partial class SaveTagItem : RecursiveObservable, IBindableItem
    {
        [RecursiveMember(false)]
        public required string Id { get; init; }

        [RecursiveMember]
        public partial string Text { get; set; } = "";
    }

    internal sealed partial class SaveRowItem : RecursiveObservable, IBindableItem
    {
        [RecursiveMember(false)]
        public required string Id { get; init; }

        [RecursiveMember]
        public partial string Label { get; set; } = "";

        [RecursiveMember]
        public partial string Draft { get; set; } = "";

        [RecursiveMember(false)]
        public RecursiveCollection<SaveTagItem> Tags { get; } = [];
    }

    internal sealed partial class SelfSubmittingSaveController : UIControllerBase
    {
        public SelfSubmittingSaveController()
        {
            Rows.AddRange(
            [
                new SaveRowItem { Id = "r1", Label = "One" },
                new SaveRowItem { Id = "r2", Label = "Two" },
                new SaveRowItem { Id = "r3", Label = "Three" }
            ]);
        }

        [RecursiveMember]
        public partial string Document { get; set; } = "initial";

        [RecursiveMember]
        public partial string Secondary { get; set; } = "other";

        [RecursiveMember]
        public partial bool ReadOnly { get; set; }

        [RecursiveMember(false)]
        public RecursiveCollection<SaveRowItem> Rows { get; } = [];

        public string? DocumentObservedInSave { get; private set; }
        public string? LastReason { get; private set; }
        public string? LastRowSave { get; private set; }
        public int SaveCount { get; private set; }

        [UICommand]
        public void Save(string reason)
        {
            SaveCount++;
            DocumentObservedInSave = Document;
            LastReason = reason;
        }

        [UICommand]
        public void SaveRow(string rowId, string reason)
            => LastRowSave = $"{rowId}:{reason}";

        [UICommand]
        public void ReplaceRows()
        {
            _ = Rows.TryGet("r1", out SaveRowItem? first);
            _ = Rows.TryGet("r3", out SaveRowItem? third);
            Rows.ReplaceAll([third!, new SaveRowItem { Id = "r4", Label = "Four" }, first!]);
        }

        [UICommand]
        public void SyncRows()
        {
            Rows.Sync(
                [
                    new SaveRowItem { Id = "r1", Label = "One" },
                    new SaveRowItem { Id = "r3", Label = "Three (synced)" },
                    new SaveRowItem { Id = "r5", Label = "Five" }
                ],
                static (existing, desired) => existing.Label = desired.Label
            );
        }

        [UICommand]
        public void SyncReplaceNestedRows()
        {
            SaveRowItem r0 = new() { Id = "r0", Label = "Zero" };
            r0.Tags.Add(new SaveTagItem { Id = "t0", Text = "T0" });

            SaveRowItem r5Replaced = new() { Id = "r5", Label = "Five (replaced)" };
            r5Replaced.Tags.AddRange([new SaveTagItem { Id = "t5a", Text = "T5A" }, new SaveTagItem { Id = "t5b", Text = "T5B" }]);

            SaveRowItem r1Replaced = new() { Id = "r1", Label = "One (replaced)" };
            r1Replaced.Tags.Add(new SaveTagItem { Id = "t1-new", Text = "T1New" });

            SaveRowItem r6 = new() { Id = "r6", Label = "Six" };
            r6.Tags.Add(new SaveTagItem { Id = "t6", Text = "T6" });

            Rows.Sync([r0, r5Replaced, r1Replaced, r6]);
        }
    }

    internal sealed partial class NonInputBufferedComponent(string? id = null)
        : NE.Standard.UI.Components.Foundation.VisualComponentBase<NonInputBufferedComponent>(id), IUIComponentDefinition
    {
        public static string ComponentTypeKey => "TestNonInputBuffered";

        [UIComponentProperty(BindingCapabilities = UIBindingCapabilities.SourceToTarget | UIBindingCapabilities.TargetToSource | UIBindingCapabilities.SubmitBufferedTargetToSource, DefaultBindingMode = UIBindingMode.TwoWay)]
        public string? Draft { get; set; }
    }

    private sealed class NonInputOnSubmitView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.testing.non-input-onsubmit";

        protected override IVisualComponent CreateContent()
            => new NonInputBufferedComponent("bad").BindDraft<SelfSubmittingSaveController>(static c => c.Document, mode: UIBindingMode.OnSubmit);
    }
}
