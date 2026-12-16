using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Binding;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Shell.Controllers;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Security;
using NE.Standard.UI.Shell.Updates.Client;
using NE.Standard.UI.Shell.Updates.Server;
using Xunit;

namespace NE.Test.Standard.UI.Hosting;

internal sealed partial class UITestDatedRow(string id) : RecursiveObservable, IBindableItem
{
    [RecursiveMember(false)]
    public string Id { get; } = id;

    [RecursiveMember]
    public partial DateOnly? Day { get; set; }

    [RecursiveMember]
    public partial object? Payload { get; set; }

    /// <summary>Left null: a field bound through it cannot be read in a row that is held.</summary>
    [RecursiveMember]
    public partial UITestRowNote? Note { get; set; }
}

internal sealed partial class UITestRowNote : RecursiveObservable
{
    [RecursiveMember]
    public partial string? Text { get; set; }
}

internal sealed partial class UITestDatedRowsController : UIControllerBase
{
    [RecursiveMember(false)]
    public RecursiveCollection<UITestDatedRow> Rows { get; } = [new UITestDatedRow("r-1"), new UITestDatedRow("r-2")];

    public bool RuntimeExceptionHandled { get; private set; }

    public override Task<RuntimeExceptionResult> HandleRuntimeExceptionAsync(RuntimeExceptionContext context, CancellationToken cancellationToken = default)
    {
        RuntimeExceptionHandled = true;
        return Task.FromResult(RuntimeExceptionResult.Empty);
    }
}

/// <summary>A list of rows, each with a date field read by its format.</summary>
internal sealed class UITestDatedRowsView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.dated-rows";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new ItemsViewComponent("dated-rows")
                .BindItems(nameof(UITestDatedRowsController.Rows))
                .SetTemplate(new ContainerComponent()
                    .AddChild(new DateInputComponent("dated-day")
                        .SetFormat("dd.MM.yyyy")
                        .SetCulture("ru-RU")
                        .BindValue(nameof(UITestDatedRow.Day), UIBindingScope.Relative)
                    )
                    .AddChild(new TextInputComponent("dated-payload").BindValue(nameof(UITestDatedRow.Payload), UIBindingScope.Relative))
                    .AddChild(new TextInputComponent("dated-note").BindValue($"{nameof(UITestDatedRow.Note)}.{nameof(UITestRowNote.Text)}", UIBindingScope.Relative))
                )
            );
}

/// <summary>
/// A refusal is recorded so a later valid value clears it; a write to a row the controller does not hold — one the page was never
/// shown, or one removed while the write was on its way — lands nowhere and records nothing, and the rest of its set still applies.
/// </summary>
public sealed class UIForgedRowWriteTests
{
    private const string Unparseable = "31.02.2026";

    [Fact]
    public async Task UnreadableTextInARealRowIsRefusedAsAValidation()
    {
        using UITestHost testHost = CreateHost();
        RuntimeResolution resolution = await AttachAsync(testHost);

        ServerChangeSet answer = await WriteAsync(testHost, resolution, "r-1", Unparseable);

        ServerValidationUIUpdate refusal = Assert.Single(answer.Updates.OfType<ServerValidationUIUpdate>());

        Assert.NotNull(refusal.Message);
        Assert.Equal(["r-1"], refusal.Address.Component.DynamicParameters);
    }

    [Fact]
    public async Task UnreadableTextInARowThePageNeverHadIsRefusedAsForged()
    {
        using UITestHost testHost = CreateHost();
        RuntimeResolution resolution = await AttachAsync(testHost);
        UITestDatedRowsController controller = Assert.IsType<UITestDatedRowsController>(resolution.Runtime!.Controller);

        for (var i = 0; i < 8; i++)
        {
            ServerChangeSet answer = await WriteAsync(testHost, resolution, $"forged-{i}", Unparseable);

            Assert.Empty(answer.Updates.OfType<ServerValidationUIUpdate>());
        }

        // The runtime goes on: a real row's write after the forged ones is taken.
        _ = await WriteAsync(testHost, resolution, "r-1", "03.04.2026");

        Assert.Equal(new DateOnly(2026, 4, 3), controller.Rows[0].Day);
    }

    /// <summary>A row removed while a write to it was on its way: that write lands nowhere, and the write after it in the set applies.</summary>
    [Fact]
    public async Task AWriteToARemovedRowSkipsOnlyItself()
    {
        using UITestHost testHost = CreateHost();
        RuntimeResolution resolution = await AttachAsync(testHost);
        UITestDatedRowsController controller = Assert.IsType<UITestDatedRowsController>(resolution.Runtime!.Controller);

        await resolution.Runtime.InvokeAsync(() => controller.Rows.RemoveAt(1), TestContext.Current.CancellationToken);

        UIComponentId day = Input(resolution, "dated-day");

        ClientChangeSet changes = new()
        {
            Updates =
            [
                new ClientValueUIUpdate { Address = new UIPropertyAddress(day, IInputComponent.ValueProperty, ["r-2"]), Value = Unparseable },
                new ClientValueUIUpdate { Address = new UIPropertyAddress(day, IInputComponent.ValueProperty, ["r-2"]), Value = "01.04.2026" },
                new ClientValueUIUpdate { Address = new UIPropertyAddress(day, IInputComponent.ValueProperty, ["r-1"]), Value = "03.04.2026" }
            ]
        };

        ServerChangeSet answer = await testHost.Host.ProcessChangeSetAsync(resolution.Handle, changes, TestContext.Current.CancellationToken);

        Assert.Empty(answer.Updates.OfType<ServerValidationUIUpdate>());
        Assert.Equal(new DateOnly(2026, 4, 3), controller.Rows[0].Day);
    }

    /// <summary>
    /// A field in a row the controller holds whose path cannot be read — a null on the way — is the binding's fault, not a stale row: it
    /// fails as a broken binding outside any row does, rather than being dropped unseen; the same field in a made-up row is skipped.
    /// </summary>
    [Fact]
    public async Task AWriteThroughANullInAHeldRowFailsAsABrokenBinding()
    {
        using UITestHost testHost = CreateHost();
        RuntimeResolution resolution = await AttachAsync(testHost);
        UITestDatedRowsController controller = Assert.IsType<UITestDatedRowsController>(resolution.Runtime!.Controller);

        _ = await WriteAsync(testHost, resolution, "forged", "typed", "dated-note");

        Assert.False(controller.RuntimeExceptionHandled);

        _ = await WriteAsync(testHost, resolution, "r-1", "typed", "dated-note");

        Assert.True(controller.RuntimeExceptionHandled);
    }

    /// <summary>A refusal goes with its row: the row back under the same key is drawn anew, and its valid value sends no clear.</summary>
    [Fact]
    public async Task ARowLeavingItsListForgetsItsRefusal()
    {
        using UITestHost testHost = CreateHost();
        RuntimeResolution resolution = await AttachAsync(testHost);
        UITestDatedRowsController controller = Assert.IsType<UITestDatedRowsController>(resolution.Runtime!.Controller);

        _ = Assert.Single((await WriteAsync(testHost, resolution, "r-2", Unparseable)).Updates.OfType<ServerValidationUIUpdate>());

        await resolution.Runtime.InvokeAsync(() => controller.Rows.RemoveAt(1), TestContext.Current.CancellationToken);
        await resolution.Runtime.InvokeAsync(() => controller.Rows.Add(new UITestDatedRow("r-2")), TestContext.Current.CancellationToken);

        Assert.Empty((await WriteAsync(testHost, resolution, "r-2", "01.04.2026")).Updates.OfType<ServerValidationUIUpdate>());
    }

    /// <summary>Past the bound the oldest refusal gives way: the newest, the one its reader is fixing now, is still cleared.</summary>
    [Fact]
    public async Task PastTheBoundTheOldestRefusalGivesWay()
    {
        const int Rows = 260;

        using UITestHost testHost = CreateHost();
        RuntimeResolution resolution = await AttachAsync(testHost);
        UITestDatedRowsController controller = Assert.IsType<UITestDatedRowsController>(resolution.Runtime!.Controller);

        await resolution.Runtime.InvokeAsync(AddRows, TestContext.Current.CancellationToken);

        for (var i = 1; i <= Rows; i++)
            _ = await WriteAsync(testHost, resolution, $"r-{i}", Unparseable);

        ServerValidationUIUpdate cleared = Assert.Single((await WriteAsync(testHost, resolution, $"r-{Rows}", "01.04.2026")).Updates.OfType<ServerValidationUIUpdate>());

        Assert.Null(cleared.Message);
        Assert.Empty((await WriteAsync(testHost, resolution, "r-1", "01.04.2026")).Updates.OfType<ServerValidationUIUpdate>());

        void AddRows()
        {
            for (var i = 3; i <= Rows; i++)
                controller.Rows.Add(new UITestDatedRow($"r-{i}"));
        }
    }

    /// <summary>A list past the application's element limit is refused as unreadable, before any setter sees it.</summary>
    [Fact]
    public async Task AValuePastTheElementLimitIsRefusedAsAValidation()
    {
        using UITestHost testHost = CreateHost(static security => security.MaxClientValueElements = 4);
        RuntimeResolution resolution = await AttachAsync(testHost);

        UITestDatedRowsController controller = Assert.IsType<UITestDatedRowsController>(resolution.Runtime!.Controller);

        ServerChangeSet refused = await WriteAsync(testHost, resolution, "r-1", new object?[5], "dated-payload");

        _ = Assert.Single(refused.Updates.OfType<ServerValidationUIUpdate>());
        Assert.Null(controller.Rows[0].Payload);

        _ = await WriteAsync(testHost, resolution, "r-1", new object?[4], "dated-payload");

        Assert.NotNull(controller.Rows[0].Payload);
    }

    private static UITestHost CreateHost(Action<UISecurityOptions>? security = null)
        => UITestHostFactory.Create(configureApplication: application =>
        {
            if (security is not null)
                _ = application.ConfigureSecurity(security);

            _ = application.Route<UITestDatedRowsView, UITestDatedRowsController>("/dated-rows");
        });

    private static Task<RuntimeResolution> AttachAsync(UITestHost testHost)
        => UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/dated-rows", "tab-1");

    private static Task<ServerChangeSet> WriteAsync(UITestHost testHost, RuntimeResolution resolution, string rowKey, object? value, string input = "dated-day")
        => testHost.Host.ProcessChangeSetAsync(resolution.Handle, new ClientChangeSet { Updates = [new ClientValueUIUpdate { Address = new UIPropertyAddress(Input(resolution, input), IInputComponent.ValueProperty, [rowKey]), Value = value }] }, TestContext.Current.CancellationToken);

    private static UIComponentId Input(RuntimeResolution resolution, string authoringId)
        => resolution.CompiledView.Graph.GetRequiredComponentId(authoringId);
}
