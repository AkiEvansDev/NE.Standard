using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Abstractions.Effects;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Client;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Primitives.Constants;
using NE.Standard.UI.Primitives.Localization;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Testing;
using NE.Test.Standard.UI.Hosting;
using Xunit;

namespace NE.Test.Standard.UI.Testing;

/// <summary>
/// Pins <see cref="UIClientPage.Dialog"/>, bottom-to-top <see cref="UIClientPage.OpenDialogs"/> ordering, and modal-layer disambiguation
/// across <see cref="UIClientPage.ComponentNamed"/> and <see cref="UIClientPage.ComponentBoundTo"/>.
/// </summary>
public sealed class UITestPageDialogScopeTests
{
    private const string Route = "/dialog-scope";

    [Fact]
    public async Task DialogHandleScopesLookupWhetherClosedOrOpenAndRefusesUnknownKeys()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        await using UITestApp app = CreateApp();
        UITestPage page = await app.OpenAsync(Route, cancellationToken: ct);

        _ = Assert.Throws<ArgumentException>(() => page.Dialog(" "));
        InvalidOperationException missing = Assert.Throws<InvalidOperationException>(() => page.Dialog("missing-dialog"));
        Assert.Contains("missing-dialog", missing.Message, StringComparison.Ordinal);

        UIClientComponent deleteChatDialog = page.Dialog(DialogScopeView.DeleteChatDialogKey);
        Assert.False(deleteChatDialog.IsVisible);
        Assert.Equal("chat-confirm-btn", deleteChatDialog.ComponentNamed(UIStandardAction.Delete.Title).Id);
        Assert.Equal("chat-confirm-btn", deleteChatDialog.ComponentNamed("Delete").Id);
        Assert.Equal("chat-only-btn", deleteChatDialog.ComponentNamed("DialogOnly").Id);

        UIClientComponent deleteCardDialog = page.Dialog(DialogScopeView.DeleteCardDialogKey);
        Assert.False(deleteCardDialog.IsVisible);
        Assert.Equal("card-confirm-btn", deleteCardDialog.ComponentNamed(UIStandardAction.Delete.Title).Id);

        _ = await page.Component("open-delete-chat").ClickAsync(ct);

        Assert.True(deleteChatDialog.IsVisible);
        UIClientCommandResult confirmed = await deleteChatDialog.ComponentNamed(UIStandardAction.Delete.Title).ClickAsync(ct);
        Assert.True(confirmed.Succeeded);
        Assert.Equal(1, page.Controller<DialogScopeController>().DeletedChats);
        Assert.False(page.IsDialogOpen(DialogScopeView.DeleteChatDialogKey));
    }

    [Fact]
    public async Task ComponentNamedSkipsClosedDialogsAndPrefersActiveModalAndStackedTopModal()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        await using UITestApp app = CreateApp();
        UITestPage page = await app.OpenAsync(Route, cancellationToken: ct);
        DialogScopeController controller = page.Controller<DialogScopeController>();

        // Closed dialogs do not leak into unscoped ComponentNamed lookups.
        _ = Assert.Throws<InvalidOperationException>(() => page.ComponentNamed("DialogOnly"));
        Assert.Equal("page-save", page.ComponentNamed(UIStandardAction.Save.Title).Id);
        Assert.Equal("page-hover-only", page.ComponentNamed("HoverAction").Id);
        Assert.False(page.ComponentNamed("HoverAction").IsVisible);

        // Multiple visible background Delete buttons still collide while no modal dialog is open.
        InvalidOperationException backgroundAmbiguous = Assert.Throws<InvalidOperationException>(() => page.ComponentNamed(UIStandardAction.Delete.Title));
        Assert.Contains("bg-delete-a", backgroundAmbiguous.Message, StringComparison.Ordinal);
        Assert.Contains("bg-delete-b", backgroundAmbiguous.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("chat-confirm-btn", backgroundAmbiguous.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("card-confirm-btn", backgroundAmbiguous.Message, StringComparison.Ordinal);

        // Opening a modal dialog promotes its visible controls over background controls and over its own heading text.
        _ = await page.Component("open-delete-chat").ClickAsync(ct);
        Assert.Equal([DialogScopeView.DeleteChatDialogKey], page.OpenDialogs);
        Assert.Equal("chat-confirm-btn", page.ComponentNamed(UIStandardAction.Delete.Title).Id);
        Assert.Equal("chat-confirm-btn", page.ComponentNamed("Delete").Id);
        Assert.Equal("bg-only-btn", page.ComponentNamed("BackgroundOnly").Id);

        // Opening a second modal dialog on top of the first moves the active modal front to the newly opened dialog.
        _ = await page.Component("open-purge").ClickAsync(ct);
        Assert.Equal([DialogScopeView.DeleteChatDialogKey, DialogScopeView.PurgeDialogKey], page.OpenDialogs);
        Assert.Equal("purge-confirm-btn", page.ComponentNamed(UIStandardAction.Delete.Title).Id);

        // Re-sending OpenDialogEffect for an already-open dialog preserves stack order, matching dialog-engine.ts.
        _ = await page.Component("open-delete-chat").ClickAsync(ct);
        Assert.Equal([DialogScopeView.DeleteChatDialogKey, DialogScopeView.PurgeDialogKey], page.OpenDialogs);

        UIClientCommandResult purged = await page.ComponentNamed(UIStandardAction.Delete.Title).ClickAsync(ct);
        Assert.True(purged.Succeeded);
        Assert.Equal(1, controller.PurgedAll);
        Assert.Equal([DialogScopeView.DeleteChatDialogKey], page.OpenDialogs);

        UIClientCommandResult deletedChat = await page.ComponentNamed("Delete").ClickAsync(ct);
        Assert.True(deletedChat.Succeeded);
        Assert.Equal(1, controller.DeletedChats);
        Assert.Empty(page.OpenDialogs);
    }

    [Fact]
    public async Task ComponentBoundToSkipsClosedDialogsPrefersActiveModalAndPreservesValueAndResponsiveRules()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        await using UITestApp app = CreateApp();
        UITestPage page = await app.OpenAsync(Route, cancellationToken: ct);
        DialogScopeController controller = page.Controller<DialogScopeController>();

        // Closed dialog's OnSubmit Value binding does not steal lookup from the live page's display binding.
        Assert.Equal("page-title-readout", page.ComponentBoundTo<DialogScopeController>(static x => x.Title).Id);
        Assert.Equal("edit-title-input", page.Dialog(DialogScopeView.EditTitleDialogKey).ComponentBoundTo<DialogScopeController>(static x => x.Title).Id);

        // Shared controller property bound only inside closed dialogs is absent on the unscoped page until one opens.
        _ = Assert.Throws<InvalidOperationException>(() => page.ComponentBoundTo<DialogScopeController>(static x => x.RenameDraft));

        _ = await page.Component("open-rename-chat").ClickAsync(ct);
        Assert.Equal("rename-chat-input", page.ComponentBoundTo<DialogScopeController>(static x => x.RenameDraft).Id);
        _ = await page.ComponentBoundTo<DialogScopeController>(static x => x.RenameDraft).SetValueAsync("General 2", ct);
        _ = await page.ComponentNamed(UIStandardAction.Save.Title).ClickAsync(ct);
        Assert.Equal("General 2", controller.RenameDraft);
        Assert.False(page.IsDialogOpen(DialogScopeView.RenameChatDialogKey));

        // When the edit modal opens, its OnSubmit input wins over the dimmed page's binding.
        _ = await page.Component("open-edit-title").ClickAsync(ct);
        Assert.Equal("edit-title-input", page.ComponentBoundTo<DialogScopeController>(static x => x.Title).Id);
        _ = await page.ComponentBoundTo<DialogScopeController>(static x => x.Title).SetValueAsync("Edited Heading", ct);
        _ = await page.ComponentNamed(UIStandardAction.Save.Title).ClickAsync(ct);
        Assert.Equal("Edited Heading", controller.Title);

        // On the same surface, a collapsed Value input still outranks a visible non-Value text binding (SignUp invariant).
        Assert.Equal("collapsed-summary-input", page.ComponentBoundTo<DialogScopeController>(static x => x.Summary).Id);
        Assert.False(page.ComponentBoundTo<DialogScopeController>(static x => x.Summary).IsVisible);

        // Responsive twin Value inputs resolve to the one shown at the active tier.
        Assert.Equal("desktop-query", page.ComponentBoundTo<DialogScopeController>(static x => x.Query).Id);
        page.SetViewportWidth(480);
        Assert.Equal("mobile-query", page.ComponentBoundTo<DialogScopeController>(static x => x.Query).Id);

        // A single component binding multiple properties to one path does not collide with itself.
        Assert.Equal("dual-bound-note", page.ComponentBoundTo<DialogScopeController>(static x => x.DualNote).Id);
    }

    private static UITestApp CreateApp()
        => UITestApp.Create<UITestStartup>(
            static services => services.AddTransient(static _ => new DialogScopeController()),
            static application => application
                .AddFrameworkWords()
                .Route<DialogScopeView, DialogScopeController>(Route)
        );
}

internal sealed class DialogScopeView : UIViewBase, IUIViewDefinition
{
    public const string DeleteChatDialogKey = "delete-chat";
    public const string DeleteCardDialogKey = "delete-card";
    public const string PurgeDialogKey = "purge-all";
    public const string EditTitleDialogKey = "edit-title";
    public const string RenameChatDialogKey = "rename-chat";
    public const string RenameCardDialogKey = "rename-card";

    public static string ViewKey => "test.dialog-scope";

    protected override IVisualComponent CreateContent()
        => new StackPanelComponent()
            .AddChild(new ButtonComponent("bg-delete-a").SetIcon(UIGlyphs.Delete).SetTooltip(UIStandardAction.Delete.Title).OnClick(nameof(DialogScopeController.NoOp)))
            .AddChild(new ButtonComponent("bg-delete-b").SetIcon(UIGlyphs.Delete).SetTooltip(UIStandardAction.Delete.Title).OnClick(nameof(DialogScopeController.NoOp)))
            .AddChild(new ButtonComponent("bg-only-btn").SetTitle("BackgroundOnly").OnClick(nameof(DialogScopeController.NoOp)))
            .AddChild(new ButtonComponent("page-save").SetTitle(UIStandardAction.Save.Title).OnClick(nameof(DialogScopeController.NoOp)))
            .AddChild(new ButtonComponent("page-save-hidden").SetTitle(UIStandardAction.Save.Title).SetVisibility(UIVisibility.Collapsed).OnClick(nameof(DialogScopeController.NoOp)))
            .AddChild(new ButtonComponent("page-hover-only").SetTitle("HoverAction").SetVisibility(UIVisibility.Collapsed).OnClick(nameof(DialogScopeController.NoOp)))
            .AddChild(new TextComponent("page-title-readout").BindTitle(nameof(DialogScopeController.Title)))
            .AddChild(new TextInputComponent("collapsed-summary-input").SetVisibility(UIVisibility.Collapsed).BindValue(nameof(DialogScopeController.Summary)))
            .AddChild(new TextComponent("visible-summary-text").BindTitle(nameof(DialogScopeController.Summary)))
            .AddChild(new TextInputComponent("desktop-query")
                .SetVisibility(UIResponsive<UIVisibility>.Create(UIVisibility.Collapsed, md: UIVisibility.Visible))
                .BindValue(nameof(DialogScopeController.Query))
            )
            .AddChild(new TextInputComponent("mobile-query")
                .SetVisibility(UIResponsive<UIVisibility>.Create(UIVisibility.Visible, md: UIVisibility.Collapsed))
                .BindValue(nameof(DialogScopeController.Query))
            )
            .AddChild(new TextComponent("dual-bound-note")
                .BindTitle(nameof(DialogScopeController.DualNote))
                .BindTooltip(nameof(DialogScopeController.DualNote))
            )
            .AddChild(new ButtonComponent("open-delete-chat").InteractOn(EventNames.Click, new OpenDialogEffect(DeleteChatDialogKey)))
            .AddChild(new ButtonComponent("open-purge").InteractOn(EventNames.Click, new OpenDialogEffect(PurgeDialogKey)))
            .AddChild(new ButtonComponent("open-edit-title").InteractOn(EventNames.Click, new OpenDialogEffect(EditTitleDialogKey)))
            .AddChild(new ButtonComponent("open-rename-chat").InteractOn(EventNames.Click, new OpenDialogEffect(RenameChatDialogKey)));

    protected override IReadOnlyList<UIDialog> CreateDialogs()
        =>
        [
            new UIDialog
            {
                Key = DeleteChatDialogKey,
                Content = new StackPanelComponent()
                    .AddChild(new TextComponent("chat-heading").SetTitle(UIPhrase.Of(UIStandardAction.Delete.Title)))
                    .AddChild(new ButtonComponent("chat-only-btn").SetTitle("DialogOnly").OnClick(nameof(DialogScopeController.NoOp)))
                    .AddChild(new ButtonComponent("chat-hover-dup").SetTitle("HoverAction").OnClick(nameof(DialogScopeController.NoOp)))
                    .AddChild(new ButtonComponent("chat-confirm-btn").SetTitle(UIStandardAction.Delete.Title).OnClick(nameof(DialogScopeController.ConfirmDeleteChat)))
            },
            new UIDialog
            {
                Key = DeleteCardDialogKey,
                Content = new StackPanelComponent()
                    .AddChild(new ButtonComponent("card-save-dup").SetTitle(UIStandardAction.Save.Title).OnClick(nameof(DialogScopeController.NoOp)))
                    .AddChild(new ButtonComponent("card-confirm-btn").SetTitle(UIStandardAction.Delete.Title).OnClick(nameof(DialogScopeController.ConfirmDeleteCard)))
            },
            new UIDialog
            {
                Key = PurgeDialogKey,
                Content = new StackPanelComponent()
                    .AddChild(new ButtonComponent("purge-confirm-btn").SetTitle(UIStandardAction.Delete.Title).OnClick(nameof(DialogScopeController.ConfirmPurge)))
            },
            new UIDialog
            {
                Key = EditTitleDialogKey,
                Content = new StackPanelComponent()
                    .AddChild(new TextInputComponent("edit-title-input").SetFormId(EditTitleDialogKey).BindValue(nameof(DialogScopeController.Title), mode: UIBindingMode.OnSubmit))
                    .AddChild(new ButtonComponent("edit-title-save").SetTitle(UIStandardAction.Save.Title).OnSubmit(EditTitleDialogKey, nameof(DialogScopeController.SaveTitle)))
            },
            new UIDialog
            {
                Key = RenameChatDialogKey,
                Content = new StackPanelComponent()
                    .AddChild(new TextInputComponent("rename-chat-input").SetFormId(RenameChatDialogKey).BindValue(nameof(DialogScopeController.RenameDraft), mode: UIBindingMode.OnSubmit))
                    .AddChild(new ButtonComponent("rename-chat-save").SetTitle(UIStandardAction.Save.Title).OnSubmit(RenameChatDialogKey, nameof(DialogScopeController.SaveRenameChat)))
            },
            new UIDialog
            {
                Key = RenameCardDialogKey,
                Content = new StackPanelComponent()
                    .AddChild(new TextInputComponent("rename-card-input").SetFormId(RenameCardDialogKey).BindValue(nameof(DialogScopeController.RenameDraft), mode: UIBindingMode.OnSubmit))
                    .AddChild(new ButtonComponent("rename-card-save").SetTitle(UIStandardAction.Save.Title).OnSubmit(RenameCardDialogKey, nameof(DialogScopeController.NoOp)))
            }
        ];
}

internal sealed partial class DialogScopeController : UIControllerBase
{
    [RecursiveMember]
    public partial string Title { get; set; } = "Initial Heading";

    [RecursiveMember]
    public partial string RenameDraft { get; set; } = "General";

    [RecursiveMember]
    public partial string Summary { get; set; } = "Brief";

    [RecursiveMember]
    public partial string Query { get; set; } = string.Empty;

    [RecursiveMember]
    public partial string DualNote { get; set; } = "Same";

    public int DeletedChats { get; private set; }

    public int DeletedCards { get; private set; }

    public int PurgedAll { get; private set; }

    [UICommand]
    internal static void NoOp()
    {
    }

    [UICommand]
    internal UICommandResult ConfirmDeleteChat()
    {
        DeletedChats++;
        return UICommandResult.Ok([new CloseDialogEffect(DialogScopeView.DeleteChatDialogKey)]);
    }

    [UICommand]
    internal UICommandResult ConfirmDeleteCard()
    {
        DeletedCards++;
        return UICommandResult.Ok([new CloseDialogEffect(DialogScopeView.DeleteCardDialogKey)]);
    }

    [UICommand]
    internal UICommandResult ConfirmPurge()
    {
        PurgedAll++;
        return UICommandResult.Ok([new CloseDialogEffect(DialogScopeView.PurgeDialogKey)]);
    }

    [UICommand]
    internal static UICommandResult SaveTitle()
        => UICommandResult.Ok([new CloseDialogEffect(DialogScopeView.EditTitleDialogKey)]);

    [UICommand]
    internal static UICommandResult SaveRenameChat()
        => UICommandResult.Ok([new CloseDialogEffect(DialogScopeView.RenameChatDialogKey)]);
}
