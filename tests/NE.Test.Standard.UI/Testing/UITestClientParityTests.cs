using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Abstractions.Binding;
using NE.Standard.UI.Abstractions.Effects;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Authoring.BuiltIns.Models;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Client;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Components.Foundation.Inputs;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Primitives.Constants;
using NE.Standard.UI.Primitives.Interaction;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Startup;
using NE.Standard.UI.Testing;
using Xunit;

namespace NE.Test.Standard.UI.Testing;

/// <summary>
/// Regression tests for C# client-core parity: form discard across out-of-bounds, server-refused and filtered dialog rows;
/// <c>OnSubmit</c> choice writes and row/read-only gates; hidden/disabled submit skipping; per-property period bound refusals and
/// <c>MinDistance</c>; no-op inline renames; and live <see cref="UITestPage.Session"/> synchronization.
/// </summary>
public sealed class UITestClientParityTests
{
    private const string Route = "/parity";
    private const string ProtectedRoute = "/protected";
    private const string SignInRoute = "/signin";

    [Fact]
    public async Task DiscardFormRevertsWithheldTwoWayServerRefusedOnSubmitAndFilteredDialogRows()
    {
        await using UITestApp app = CreateApp();
        UITestPage page = await app.OpenAsync(Route, cancellationToken: TestContext.Current.CancellationToken);
        UIClientAuditParityController controller = page.Controller<UIClientAuditParityController>();

        _ = await page.Component("open-edit-dlg").ClickAsync(TestContext.Current.CancellationToken);
        Assert.True(page.IsDialogOpen(UIClientAuditParityView.EditDialogKey));

        UIClientComponent budget = page.Component("dlg-budget");
        UIClientCommandResult overBudget = await budget.SetValueAsync(120m, TestContext.Current.CancellationToken);
        Assert.False(overBudget.Sent);
        Assert.NotNull(budget.ValidationMessage);
        Assert.Equal(10m, controller.Budget);

        UIClientComponent rowAlphaInput = page.Component("dlg-rows").Row("a").Component("row-note");
        _ = await rowAlphaInput.SetValueAsync("Edited Alpha", TestContext.Current.CancellationToken);

        _ = await page.Component("dlg-filter").SetValueAsync("Beta", TestContext.Current.CancellationToken);
        _ = Assert.Single(page.Component("dlg-rows").Rows);

        _ = await page.DismissDialogAsync(UIClientAuditParityView.EditDialogKey, TestContext.Current.CancellationToken);
        Assert.False(page.IsDialogOpen(UIClientAuditParityView.EditDialogKey));

        _ = await page.Component("open-edit-dlg").ClickAsync(TestContext.Current.CancellationToken);
        Assert.Null(budget.ValidationMessage);
        Assert.Equal(10m, Convert.ToDecimal(budget.Value, System.Globalization.CultureInfo.InvariantCulture));

        _ = await page.Component("dlg-filter").SetValueAsync(string.Empty, TestContext.Current.CancellationToken);
        Assert.Equal("Alpha", page.Component("dlg-rows").Row("a").Component("row-note").Value);

        UIClientComponent handle = page.Component("handle");
        _ = await handle.SetValueAsync("not-a-port", TestContext.Current.CancellationToken);

        UIClientCommandResult firstSubmit = await page.Component("submit-handle").ClickAsync(TestContext.Current.CancellationToken);
        Assert.False(firstSubmit.Sent);
        Assert.NotNull(handle.ValidationMessage);
        Assert.Equal(8080, controller.Port);
        Assert.Equal(0, controller.SavedHandles);

        UIClientCommandResult secondSubmit = await page.Component("submit-handle").ClickAsync(TestContext.Current.CancellationToken);
        Assert.False(secondSubmit.Sent);
        Assert.Equal(0, controller.SavedHandles);

        _ = await page.Component("discard-handle").ClickAsync(TestContext.Current.CancellationToken);
        Assert.Equal(8080, Convert.ToInt32(handle.Value, System.Globalization.CultureInfo.InvariantCulture));
        Assert.Null(handle.ValidationMessage);

        _ = await handle.SetValueAsync("9090", TestContext.Current.CancellationToken);
        UIClientCommandResult validSubmit = await page.Component("submit-handle").ClickAsync(TestContext.Current.CancellationToken);
        Assert.True(validSubmit.Sent);
        Assert.Equal(1, controller.SavedHandles);
        Assert.Equal(9090, controller.Port);
    }

    [Fact]
    public async Task ChooseAsyncHonorsOnSubmitAndRowGatesAndDispatchRefusesReadOnly()
    {
        await using UITestApp app = CreateApp();
        UITestPage page = await app.OpenAsync(Route, cancellationToken: TestContext.Current.CancellationToken);
        UIClientAuditParityController controller = page.Controller<UIClientAuditParityController>();

        UIClientComponent tierSelect = page.Component("tier-select");
        _ = await tierSelect.Row("pro").ChooseAsync(TestContext.Current.CancellationToken);
        Assert.Equal("free", controller.SelectedTier);
        Assert.Equal("pro", tierSelect.Value);

        _ = await Assert.ThrowsAsync<InvalidOperationException>(() => tierSelect.Row("locked").ChooseAsync(TestContext.Current.CancellationToken));
        _ = await Assert.ThrowsAsync<InvalidOperationException>(() => page.Component("pick-list").Row("unselectable").ChooseAsync(TestContext.Current.CancellationToken));
        _ = await Assert.ThrowsAsync<InvalidOperationException>(() => page.Component("readonly-input").DispatchAsync(EventNames.Change, cancellationToken: TestContext.Current.CancellationToken));

        UIClientCommandResult submitTier = await page.Component("submit-tier").ClickAsync(TestContext.Current.CancellationToken);
        Assert.True(submitTier.Sent);
        Assert.Equal("pro", controller.SelectedTier);
    }

    [Fact]
    public async Task SubmitSkipsHiddenAndDisabledTopLevelRequiredFields()
    {
        await using UITestApp app = CreateApp();
        UITestPage page = await app.OpenAsync(Route, cancellationToken: TestContext.Current.CancellationToken);
        UIClientAuditParityController controller = page.Controller<UIClientAuditParityController>();

        UIClientCommandResult submit = await page.Component("submit-optional-gates").ClickAsync(TestContext.Current.CancellationToken);
        Assert.True(submit.Sent);
        Assert.Equal(1, controller.OptionalGateSubmits);
        Assert.Null(page.Component("hidden-required").ValidationMessage);
        Assert.Null(page.Component("disabled-required").ValidationMessage);
    }

    [Fact]
    public async Task PeriodBoundsKeepEndRefusalAcrossStartPushAndCommitWithheldMinDistance()
    {
        await using UITestApp app = CreateApp();
        UITestPage page = await app.OpenAsync(Route, cancellationToken: TestContext.Current.CancellationToken);
        UIClientAuditParityController controller = page.Controller<UIClientAuditParityController>();
        UIClientComponent stay = page.Component("stay");

        UIClientCommandResult pastMax = await stay.SetAsync(IPeriodInputComponent.EndValueProperty, new DateOnly(2026, 5, 28), TestContext.Current.CancellationToken);
        Assert.False(pastMax.Sent);
        Assert.NotNull(stay.ValidationMessage);

        controller.StartDate = new DateOnly(2026, 5, 4);
        await page.FlushAsync(TestContext.Current.CancellationToken);
        Assert.NotNull(stay.ValidationMessage);

        UIClientCommandResult tooClose = await stay.SetAsync(IPeriodInputComponent.EndValueProperty, new DateOnly(2026, 5, 6), TestContext.Current.CancellationToken);
        Assert.False(tooClose.Sent);
        Assert.NotNull(stay.ValidationMessage);
        Assert.Equal(new DateOnly(2026, 5, 12), controller.EndDate);

        controller.MinStay = TimeSpan.FromDays(2);
        await page.FlushAsync(TestContext.Current.CancellationToken);
        Assert.Null(stay.ValidationMessage);
        Assert.Equal(new DateOnly(2026, 5, 6), controller.EndDate);
    }

    [Fact]
    public async Task UnchangedInlineRenameIsNoOpAndSessionStaysLiveAcrossSignInAndSignOut()
    {
        await using UITestApp app = CreateApp();
        UITestPage page = await app.OpenAsync(Route, cancellationToken: TestContext.Current.CancellationToken);
        UIClientAuditParityController controller = page.Controller<UIClientAuditParityController>();

        UIClientCommandResult sameRename = await page.Component("rename-label").RenameAsync("unchanged", TestContext.Current.CancellationToken);
        Assert.False(sameRename.Sent);
        Assert.Equal(0, controller.RenameCount);

        UIClientCommandResult changedRename = await page.Component("rename-label").RenameAsync("renamed", TestContext.Current.CancellationToken);
        Assert.True(changedRename.Sent);
        Assert.Equal(1, controller.RenameCount);

        Assert.Null(page.Session.UserId);
        _ = await page.Component("sign-in").ClickAsync(TestContext.Current.CancellationToken);
        Assert.Equal("alice", page.Session.UserId);
        Assert.Contains("admin", page.Session.Roles);
        Assert.Equal("ru", page.Session.Language);

        UITestPage adminPage = await page.OpenAsync(ProtectedRoute, TestContext.Current.CancellationToken);
        Assert.Equal(ProtectedRoute, adminPage.Route);
        Assert.Equal("alice", adminPage.Session.UserId);
        Assert.Equal("ru", adminPage.Session.Language);

        _ = await page.Component("sign-out").ClickAsync(TestContext.Current.CancellationToken);
        Assert.Null(page.Session.UserId);

        UITestPage afterSignOut = await page.OpenAsync(ProtectedRoute, TestContext.Current.CancellationToken);
        Assert.Equal(SignInRoute, afterSignOut.Route);
    }

    private static UITestApp CreateApp()
        => UITestApp.Create<UIClientAuditParityStartup>(
            static services => _ = services.AddTransient(static _ => new UIClientAuditParityController()),
            static app =>
                _ = app
                    .AddLocalizationSource(new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.Ordinal)
                    {
                        ["en"] = new Dictionary<string, string>(StringComparer.Ordinal),
                        ["ru"] = new Dictionary<string, string>(StringComparer.Ordinal)
                    })
                    .SignInView<UIClientAuditSignInView>(SignInRoute)
                    .Route<UIClientAuditParityView, UIClientAuditParityController>(Route)
                    .Route<UIClientAuditProtectedView>(ProtectedRoute)
        );
}

internal sealed class UIClientAuditParityStartup : UIStartupBase
{
}

internal sealed partial class ParityRowItem : RecursiveObservable, IBindableItem
{
    [RecursiveMember(false)]
    public string Id { get; init; } = string.Empty;

    [RecursiveMember]
    public partial string Note { get; set; } = string.Empty;
}

internal sealed partial class ParityChoiceItem(string id, string label, bool canSelect) : RecursiveObservable, IBindableItem, IItemAbilitiesModel
{
    [RecursiveMember(false)]
    public string Id { get; } = id;

    [RecursiveMember(false)]
    public string Label { get; } = label;

    [RecursiveMember(false)]
    public bool? CanSelect { get; } = canSelect;

    [RecursiveMember(false)]
    public bool? CanDrag => null;

    [RecursiveMember(false)]
    public bool? CanRemove => null;

    [RecursiveMember(false)]
    public bool? CanRename => null;

    [RecursiveMember(false)]
    public bool? CanShowContextMenu => null;
}

internal sealed class UIClientAuditSignInView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.audit-parity.signin";

    protected override IVisualComponent CreateContent()
        => new TextComponent("signin-marker").SetTitle("Sign in");
}

[UIAuthorize("admin")]
internal sealed class UIClientAuditProtectedView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.audit-parity.protected";

    protected override IVisualComponent CreateContent()
        => new TextComponent("protected-marker").SetTitle("Admin");
}

internal sealed class UIClientAuditParityView : UIViewBase, IUIViewDefinition
{
    internal const string EditDialogKey = "edit-dlg";

    public static string ViewKey => "test.audit-client-parity";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new ButtonComponent("open-edit-dlg").InteractOn(EventNames.Click, new OpenDialogEffect(EditDialogKey)))
            .AddChild(new TextInputComponent("handle")
                .SetFormId("handle-form")
                .BindValue(nameof(UIClientAuditParityController.Port), mode: UIBindingMode.OnSubmit)
            )
            .AddChild(new ButtonComponent("submit-handle").OnSubmit("handle-form", nameof(UIClientAuditParityController.SaveHandle)))
            .AddChild(new ButtonComponent("discard-handle").InteractOn(EventNames.Click, new DiscardFormEffect("handle-form")))
            .AddChild(new SelectComponent("tier-select")
                .SetFormId("tier-form")
                .SetItems(
                [
                    new OptionItem { Id = "free", Title = "Free" },
                    new OptionItem { Id = "pro", Title = "Pro" },
                    new OptionItem { Id = "locked", Title = "Locked", Enabled = false }
                ])
                .BindValue(nameof(UIClientAuditParityController.SelectedTier), mode: UIBindingMode.OnSubmit)
            )
            .AddChild(new ButtonComponent("submit-tier").OnSubmit("tier-form", nameof(UIClientAuditParityController.SaveTier)))
            .AddChild(new ItemsViewComponent("pick-list")
                .SetSelectionMode(UISelectionMode.One)
                .BindSelectedKey(nameof(UIClientAuditParityController.PickedItem))
                .BindItems(nameof(UIClientAuditParityController.Choices))
                .SetTemplate(new TextComponent().BindTitle(nameof(ParityChoiceItem.Label), UIBindingScope.Relative))
            )
            .AddChild(new TextInputComponent("readonly-input")
                .SetIsReadOnly(true)
                .BindValue(nameof(UIClientAuditParityController.ReadOnlyText))
                .On(EventNames.Change, nameof(UIClientAuditParityController.NeverRuns))
            )
            .AddChild(new TextInputComponent("hidden-required")
                .SetFormId("gates-form")
                .SetVisibility(UIVisibility.Collapsed)
                .BindValue(nameof(UIClientAuditParityController.HiddenValue), mode: UIBindingMode.OnSubmit)
                .Required("Hidden required", UIValidationTrigger.Submit)
            )
            .AddChild(new TextInputComponent("disabled-required")
                .SetFormId("gates-form")
                .SetEnabled(false)
                .BindValue(nameof(UIClientAuditParityController.DisabledValue), mode: UIBindingMode.OnSubmit)
                .Required("Disabled required", UIValidationTrigger.Submit)
            )
            .AddChild(new ButtonComponent("submit-optional-gates").OnSubmit("gates-form", nameof(UIClientAuditParityController.SubmitOptionalGates)))
            .AddChild(new DateInputComponent("stay")
                .SetIsRange()
                .SetMin(new DateOnly(2026, 5, 1))
                .SetMax(new DateOnly(2026, 5, 20))
                .Bind(IPeriodInputComponent.MinDistanceProperty, nameof(UIClientAuditParityController.MinStay))
                .BindValue(nameof(UIClientAuditParityController.StartDate))
                .Bind(IPeriodInputComponent.EndValueProperty, nameof(UIClientAuditParityController.EndDate), mode: UIBindingMode.TwoWay)
            )
            .AddChild(new TextComponent("rename-label")
                .SetRenamable(true)
                .BindTitle(nameof(UIClientAuditParityController.RenameLabel))
                .BindRenamedTitle(nameof(UIClientAuditParityController.RenameLabel))
                .OnRename(nameof(UIClientAuditParityController.RecordRename))
            )
            .AddChild(new ButtonComponent("sign-in").OnClick(nameof(UIClientAuditParityController.SignInAdminAsync)))
            .AddChild(new ButtonComponent("sign-out").OnClick(nameof(UIClientAuditParityController.SignOutAdminAsync)));

    protected override IReadOnlyList<UIDialog> CreateDialogs()
        =>
        [
            new UIDialog
            {
                Key = EditDialogKey,
                Content = new ContainerComponent()
                    .AddChild(new NumberInputComponent("dlg-budget")
                        .SetFormId(EditDialogKey)
                        .SetMin(0m)
                        .SetMax(100m)
                        .BindValue(nameof(UIClientAuditParityController.Budget))
                    )
                    .AddChild(new TextInputComponent("dlg-filter")
                        .BindValue(nameof(UIClientAuditParityController.RowFilter))
                    )
                    .AddChild(new ItemsViewComponent("dlg-rows")
                        .BindItems(nameof(UIClientAuditParityController.Rows))
                        .FilterBy("dlg-filter", TextInputComponent.ValueProperty, nameof(ParityRowItem.Note), UIComparisonOperator.LikeIgnoreCase)
                        .SetTemplate(new TextInputComponent("row-note")
                            .SetFormId(EditDialogKey)
                            .BindValue(nameof(ParityRowItem.Note), UIBindingScope.Relative, UIBindingMode.OnSubmit)
                        )
                    )
                    .AddChild(new ButtonComponent("dlg-save").OnSubmit(EditDialogKey, nameof(UIClientAuditParityController.SaveDialog)))
            }
        ];
}

internal sealed partial class UIClientAuditParityController : UIControllerBase
{
    [RecursiveMember]
    public partial decimal? Budget { get; set; } = 10m;

    [RecursiveMember]
    public partial string RowFilter { get; set; } = string.Empty;

    [RecursiveMember(false)]
    public RecursiveCollection<ParityRowItem> Rows { get; } =
    [
        new ParityRowItem { Id = "a", Note = "Alpha" },
        new ParityRowItem { Id = "b", Note = "Beta" }
    ];

    [RecursiveMember]
    public partial int Port { get; set; } = 8080;

    public int SavedHandles { get; private set; }

    [RecursiveMember]
    public partial string? SelectedTier { get; set; } = "free";

    [RecursiveMember]
    public partial string? PickedItem { get; set; }

    [RecursiveMember(false)]
    public RecursiveCollection<ParityChoiceItem> Choices { get; } =
    [
        new("ok", "Allowed", canSelect: true),
        new("unselectable", "Blocked", canSelect: false)
    ];

    [RecursiveMember]
    public partial string ReadOnlyText { get; set; } = "locked";

    [RecursiveMember]
    public partial string? HiddenValue { get; set; }

    [RecursiveMember]
    public partial string? DisabledValue { get; set; }

    public int OptionalGateSubmits { get; private set; }

    [RecursiveMember]
    public partial DateOnly? StartDate { get; set; } = new DateOnly(2026, 5, 2);

    [RecursiveMember]
    public partial DateOnly? EndDate { get; set; } = new DateOnly(2026, 5, 12);

    [RecursiveMember]
    public partial TimeSpan? MinStay { get; set; } = TimeSpan.FromDays(6);

    [RecursiveMember]
    public partial string RenameLabel { get; set; } = "unchanged";

    public int RenameCount { get; private set; }

    [UICommand]
    internal void SaveHandle()
        => SavedHandles++;

    [UICommand]
    internal void SaveTier()
    {
    }

    [UICommand]
    internal void SaveDialog()
    {
    }

    [UICommand]
    internal void NeverRuns()
        => throw new InvalidOperationException("Read-only dispatch should have been refused.");

    [UICommand]
    internal void SubmitOptionalGates()
        => OptionalGateSubmits++;

    [UICommand]
    internal void RecordRename()
        => RenameCount++;

    [UICommand]
    internal async Task SignInAdminAsync(CancellationToken cancellationToken)
    {
        await Context.SignInAsync("alice", new HashSet<string>(StringComparer.Ordinal) { "admin" }, null, cancellationToken).ConfigureAwait(false);
        await Context.UpdateSessionAsync(static s => s with { Language = "ru" }, cancellationToken).ConfigureAwait(false);
    }

    [UICommand]
    internal async Task SignOutAdminAsync(CancellationToken cancellationToken)
        => await Context.SignOutAsync(cancellationToken).ConfigureAwait(false);
}
