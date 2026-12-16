using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Binding.Properties;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.Foundation.Inputs;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Updates.Client;
using NE.Standard.UI.Shell.Updates.Server;
using Xunit;

namespace NE.Test.Standard.UI.Hosting;

internal sealed partial class UITestMarkedDaysController : UIControllerBase
{
    [RecursiveMember]
    public partial DateOnly? Day { get; set; } = new DateOnly(2026, 9, 3);

    [RecursiveMember]
    public partial DateOnly? Typed { get; set; } = new DateOnly(2026, 9, 3);

    [RecursiveMember]
    public partial DateOnly? PeriodStart { get; set; } = new DateOnly(2026, 9, 3);

    [RecursiveMember]
    public partial DateOnly? PeriodEnd { get; set; } = new DateOnly(2026, 9, 10);

    [RecursiveMember]
    public partial DateOnly? Jump { get; set; } = new DateOnly(2026, 9, 3);

    [RecursiveMember]
    public partial IReadOnlyCollection<DateOnly>? Offered { get; set; } = [new DateOnly(2026, 9, 3), new DateOnly(2026, 9, 10)];

    [RecursiveMember]
    public partial bool OfferedOnly { get; set; } = true;

    [RecursiveMember]
    public partial DateTimeOffset? Meeting { get; set; } = new DateTimeOffset(2026, 9, 3, 10, 0, 0, TimeSpan.Zero);
}

internal sealed class UITestMarkedDaysView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.marked-days";

    private static readonly DateOnly[] StaticDays = [new(2026, 9, 3), new(2026, 9, 10)];

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new DateInputComponent("marked-input").SetMarkedDays(StaticDays).SetMarkedDaysOnly().BindValue(nameof(UITestMarkedDaysController.Day)))
            .AddChild(new DateInputComponent("marked-typed").SetFormat("dd.MM.yyyy").SetMarkedDays(StaticDays).SetMarkedDaysOnly().BindValue(nameof(UITestMarkedDaysController.Typed)))
            .AddChild(new CalendarComponent("marked-period")
                .SetIsRange()
                .SetMarkedDays(StaticDays)
                .SetMarkedDaysOnly()
                .BindValue(nameof(UITestMarkedDaysController.PeriodStart))
                .BindEndValue(nameof(UITestMarkedDaysController.PeriodEnd))
            )
            .AddChild(new DateTimeInputComponent("marked-moment").SetMarkedDays(StaticDays).SetMarkedDaysOnly().BindValue(nameof(UITestMarkedDaysController.Meeting)))
            .AddChild(new CalendarComponent("marked-bound")
                .BindMarkedDays(nameof(UITestMarkedDaysController.Offered))
                .BindMarkedDaysOnly(nameof(UITestMarkedDaysController.OfferedOnly))
                .BindValue(nameof(UITestMarkedDaysController.Jump))
            );
}

/// <summary>
/// A day input offering only its marked days refuses any other day the page sends, as it refuses a write while read-only: the
/// value stays and the server's goes back. The days and the mode are static or the controller's.
/// </summary>
public sealed class UIMarkedDaysGateTests
{
    [Fact]
    public async Task AnUnmarkedDayForAnInputOfferingOnlyMarkedDaysIsAnsweredWithTheServersValue()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestMarkedDaysController controller) = await AttachAsync(testHost);

        ServerChangeSet refused = await WriteAsync(testHost, resolution, "marked-input", IInputComponent.ValueProperty, "2026-09-04");

        Assert.Equal(new DateOnly(2026, 9, 3), controller.Day);
        Assert.Equal(new DateOnly(2026, 9, 3), Assert.Single(refused.Updates.OfType<ServerValueUIUpdate>()).Value);

        _ = await WriteAsync(testHost, resolution, "marked-input", IInputComponent.ValueProperty, "2026-09-10");

        Assert.Equal(new DateOnly(2026, 9, 10), controller.Day);
    }

    /// <summary>A cleared value is no day: the offer says which days, not that there must be one.</summary>
    [Fact]
    public async Task AClearedValueIsTaken()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestMarkedDaysController controller) = await AttachAsync(testHost);

        _ = await WriteAsync(testHost, resolution, "marked-input", IInputComponent.ValueProperty, null);

        Assert.Null(controller.Day);
    }

    /// <summary>Typed text is read by the input's own format first, so a day typed in it is judged as the day it names.</summary>
    [Fact]
    public async Task ADayTypedInTheInputsFormatIsJudgedAsTheDayItNames()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestMarkedDaysController controller) = await AttachAsync(testHost);

        _ = await WriteAsync(testHost, resolution, "marked-typed", IInputComponent.ValueProperty, "04.09.2026");

        Assert.Equal(new DateOnly(2026, 9, 3), controller.Typed);

        _ = await WriteAsync(testHost, resolution, "marked-typed", IInputComponent.ValueProperty, "10.09.2026");

        Assert.Equal(new DateOnly(2026, 9, 10), controller.Typed);
    }

    [Fact]
    public async Task APeriodsEndOnAnUnmarkedDayIsRefused()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestMarkedDaysController controller) = await AttachAsync(testHost);

        ServerChangeSet refused = await WriteAsync(testHost, resolution, "marked-period", CalendarComponent.EndValueProperty, "2026-09-12");

        Assert.Equal(new DateOnly(2026, 9, 10), controller.PeriodEnd);
        Assert.Equal(new DateOnly(2026, 9, 10), Assert.Single(refused.Updates.OfType<ServerValueUIUpdate>()).Value);
    }

    [Fact]
    public async Task TheControllersDaysAndModeDecideWhatACalendarTakes()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestMarkedDaysController controller) = await AttachAsync(testHost);

        _ = await WriteAsync(testHost, resolution, "marked-bound", IInputComponent.ValueProperty, "2026-09-20");

        Assert.Equal(new DateOnly(2026, 9, 3), controller.Jump);

        // The set the controller holds now, not the one the page was drawn with.
        controller.Offered = [new DateOnly(2026, 9, 20)];
        _ = await WriteAsync(testHost, resolution, "marked-bound", IInputComponent.ValueProperty, "2026-09-20");

        Assert.Equal(new DateOnly(2026, 9, 20), controller.Jump);

        controller.OfferedOnly = false;
        _ = await WriteAsync(testHost, resolution, "marked-bound", IInputComponent.ValueProperty, "2026-09-25");

        Assert.Equal(new DateOnly(2026, 9, 25), controller.Jump);
    }

    /// <summary>A moment is judged by the day its own clock reads, as the page draws it.</summary>
    [Fact]
    public async Task AMomentOnAnUnmarkedDayIsAnsweredWithTheServersValue()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestMarkedDaysController controller) = await AttachAsync(testHost);

        _ = await WriteAsync(testHost, resolution, "marked-moment", IInputComponent.ValueProperty, "2026-09-04T09:00:00+00:00");

        Assert.Equal(new DateTimeOffset(2026, 9, 3, 10, 0, 0, TimeSpan.Zero), controller.Meeting);

        _ = await WriteAsync(testHost, resolution, "marked-moment", IInputComponent.ValueProperty, "2026-09-10T23:30:00-05:00");

        Assert.Equal(new DateTimeOffset(2026, 9, 10, 23, 30, 0, TimeSpan.FromHours(-5)), controller.Meeting);
    }

    [Fact]
    public async Task AnUnsetSetOffersNoDay()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestMarkedDaysController controller) = await AttachAsync(testHost);

        controller.Offered = null;
        _ = await WriteAsync(testHost, resolution, "marked-bound", IInputComponent.ValueProperty, "2026-09-10");

        Assert.Equal(new DateOnly(2026, 9, 3), controller.Jump);
    }

    private static UITestHost CreateHost()
        => UITestHostFactory.Create(
            configureServices: null,
            configureApplication: static application => _ = application.Route<UITestMarkedDaysView, UITestMarkedDaysController>("/marked-days")
        );

    private static async Task<(RuntimeResolution Resolution, UITestMarkedDaysController Controller)> AttachAsync(UITestHost testHost)
    {
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/marked-days", "tab-1").ConfigureAwait(false);

        return (resolution, Assert.IsType<UITestMarkedDaysController>(resolution.Runtime!.Controller));
    }

    private static Task<ServerChangeSet> WriteAsync(UITestHost testHost, RuntimeResolution resolution, string componentId, UIProperty property, object? value)
        => testHost.Host.ProcessChangeSetAsync(
            resolution.Handle,
            new ClientChangeSet
            {
                Updates =
                [
                    new ClientValueUIUpdate
                    {
                        Address = new UIPropertyAddress(resolution.CompiledView.Graph.GetRequiredComponentId(componentId), property),
                        Value = value
                    }
                ]
            },
            TestContext.Current.CancellationToken
        );
}
