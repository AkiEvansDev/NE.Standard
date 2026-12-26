using System;
using System.Linq;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Primitives.Interaction;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Updates.Client;
using NE.Standard.UI.Shell.Updates.Server;
using Xunit;

namespace NE.Test.Standard.UI.Hosting;

/// <summary>A value the format cannot read is invalid input, so it reaches the user as a validation message.</summary>
public sealed class UIHostFormattedInputRejectionTests
{
    private const string Unparseable = "31.02.2026";

    [Fact]
    public async Task RefusedValueShouldReturnAValidationUpdateAndLeaveTheControllerAlone()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await AttachAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        ServerChangeSet changes = await ProcessAsync(testHost, resolution, ValueUpdate(resolution, "ship-date", Unparseable));

        ServerValidationUIUpdate update = Assert.Single(changes.Updates.OfType<ServerValidationUIUpdate>());

        Assert.Equal(UITestFormattedInputView.RejectionMessage, update.Message?.Key);
        Assert.False(update.Content);
        Assert.Equal(UIValidationSeverity.Error, update.Severity);
        Assert.Equal(ComponentId(resolution, "ship-date"), update.Address.Component.Id);
        Assert.Equal(IInputComponent.ValueProperty, update.Address.Property);

        Assert.Null(controller.ShipDate);
        Assert.False(controller.RuntimeExceptionHandled);
    }

    [Fact]
    public async Task RefusedValueShouldNotStopTheRestOfTheChangeSet()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await AttachAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        ServerChangeSet changes = await ProcessAsync(
            testHost,
            resolution,
            ValueUpdate(resolution, "ship-date", Unparseable),
            ValueUpdate(resolution, "title-input", "Applied anyway")
        );

        _ = Assert.Single(changes.Updates.OfType<ServerValidationUIUpdate>());

        Assert.Equal("Applied anyway", controller.Title);
        Assert.Null(controller.ShipDate);
    }

    [Fact]
    public async Task ValueThatParsesShouldReachTheControllerWithNoValidationUpdate()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await AttachAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        ServerChangeSet changes = await ProcessAsync(testHost, resolution, ValueUpdate(resolution, "ship-date", "03.04.2026"));

        Assert.Empty(changes.Updates.OfType<ServerValidationUIUpdate>());
        Assert.Equal(new DateOnly(2026, 4, 3), controller.ShipDate);
    }

    /// <summary>Only the field that was refused sends a clear, and only on the first edit that succeeds.</summary>
    [Fact]
    public async Task LaterValidValueShouldClearTheMessageExactlyOnce()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await AttachAsync(testHost);

        _ = await ProcessAsync(testHost, resolution, ValueUpdate(resolution, "ship-date", Unparseable));

        ServerChangeSet cleared = await ProcessAsync(testHost, resolution, ValueUpdate(resolution, "ship-date", "03.04.2026"));
        ServerValidationUIUpdate update = Assert.Single(cleared.Updates.OfType<ServerValidationUIUpdate>());

        Assert.Null(update.Message);
        Assert.Equal(ComponentId(resolution, "ship-date"), update.Address.Component.Id);

        ServerChangeSet again = await ProcessAsync(testHost, resolution, ValueUpdate(resolution, "ship-date", "04.04.2026"));

        Assert.Empty(again.Updates.OfType<ServerValidationUIUpdate>());
    }

    [Fact]
    public async Task ComponentWithoutAFormatMessageShouldStillReportADefault()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await AttachAsync(testHost);

        ServerChangeSet changes = await ProcessAsync(testHost, resolution, ValueUpdate(resolution, "delivery-date", Unparseable));

        ServerValidationUIUpdate update = Assert.Single(changes.Updates.OfType<ServerValidationUIUpdate>());

        Assert.False(string.IsNullOrWhiteSpace(update.Message?.Key));
        Assert.NotEqual(UITestFormattedInputView.RejectionMessage, update.Message?.Key);
    }

    /// <summary>A message the input marks content goes out as written, and says so: the page must not look it up.</summary>
    [Fact]
    public async Task AFormatMessageMarkedContentShouldSaySo()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await AttachAsync(testHost);

        ServerChangeSet changes = await ProcessAsync(testHost, resolution, ValueUpdate(resolution, "pickup-date", Unparseable));
        ServerValidationUIUpdate update = Assert.Single(changes.Updates.OfType<ServerValidationUIUpdate>());

        Assert.Equal(UITestFormattedInputView.RejectionMessage, update.Message?.Key);
        Assert.True(update.Content);
    }

    private static Task<RuntimeResolution> AttachAsync(UITestHost testHost)
        => UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-formatted-input", "tab-formatted");

    private static Task<ServerChangeSet> ProcessAsync(UITestHost testHost, RuntimeResolution resolution, params ClientValueUIUpdate[] updates)
        => testHost.Host.ProcessChangeSetAsync(
            resolution.Handle,
            new ClientChangeSet { Updates = updates },
            TestContext.Current.CancellationToken
        );

    private static ClientValueUIUpdate ValueUpdate(RuntimeResolution resolution, string authoringId, object? value)
        => new()
        {
            Address = new UIPropertyAddress(ComponentId(resolution, authoringId), IInputComponent.ValueProperty),
            Value = value
        };

    private static UIComponentId ComponentId(RuntimeResolution resolution, string authoringId)
        => resolution.CompiledView.Graph.GetRequiredComponentId(authoringId);
}
