using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics.Metrics;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Application;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Updates.Client;
using Xunit;

namespace NE.Test.Standard.UI.Hosting;

/// <summary>The host's instruments report what it does, on a meter the host's own factory made.</summary>
public sealed class UIMetricsTests
{
    [Fact]
    public async Task CommandAndRuntimeAreMeasured()
    {
        using TestMeterFactory factory = new();
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost(configureServices: services => services.AddSingleton<IMeterFactory>(factory));
        ConcurrentQueue<(string Instrument, double Value, Dictionary<string, object?> Tags)> measurements = [];
        using MeterListener listener = Listen(factory, measurements);

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        CompiledUIEvent compiledEvent = UITestHostFactory.GetEvent(resolution.CompiledView, nameof(UIHostRuntimeScenarioController.SetTitleFromCommand));

        _ = await testHost.Host.ProcessEventAsync(resolution.Handle, new UICommandRequest { EventId = compiledEvent.Id, DynamicParameters = [] }, TestContext.Current.CancellationToken);

        listener.RecordObservableInstruments();

        Assert.Contains(measurements, static m => m.Instrument == "ne.ui.runtimes.created" && m.Value == 1);
        Assert.Contains(measurements, static m => m.Instrument == "ne.ui.runtimes" && m.Value == 1);
        Assert.Contains(measurements, static m => m.Instrument == "ne.ui.command.duration" && Equals(m.Tags["ne.ui.route"], "/runtime-scenario") && Equals(m.Tags["ne.ui.command.outcome"], "ok"));
    }

    /// <summary>A forged write and a resync are counted, each once.</summary>
    [Fact]
    public async Task AForgedValueAndAResyncAreCounted()
    {
        using TestMeterFactory factory = new();
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost(configureServices: services => services.AddSingleton<IMeterFactory>(factory));
        ConcurrentQueue<(string Instrument, double Value, Dictionary<string, object?> Tags)> measurements = [];
        using MeterListener listener = Listen(factory, measurements);

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);

        _ = await testHost.Host.ProcessChangeSetAsync(resolution.Handle, new ClientChangeSet { Updates = [new ClientValueUIUpdate { Address = new UIPropertyAddress(new UIComponentId(int.MaxValue), IInputComponent.ValueProperty), Value = "Forged" }] }, TestContext.Current.CancellationToken);

        resolution.Runtime!.RequestFullResync();
        resolution.Runtime.RequestFullResync();

        _ = Assert.Single(measurements, static m => m.Instrument == "ne.ui.values.refused" && Equals(m.Tags["ne.ui.value.outcome"], "forged"));
        _ = Assert.Single(measurements, static m => m.Instrument == "ne.ui.resyncs");
    }

    /// <summary>Hears this factory's meters alone, every measurement queued with its tags.</summary>
    private static MeterListener Listen(TestMeterFactory factory, ConcurrentQueue<(string Instrument, double Value, Dictionary<string, object?> Tags)> measurements)
    {
        MeterListener listener = new()
        {
            InstrumentPublished = (instrument, meterListener) =>
            {
                if (ReferenceEquals(instrument.Meter.Scope, factory) && instrument.Meter.Name == UIDiagnostics.Name)
                    meterListener.EnableMeasurementEvents(instrument);
            }
        };

        listener.SetMeasurementEventCallback<double>((instrument, value, tags, _) => measurements.Enqueue((instrument.Name, value, ToDictionary(tags))));
        listener.SetMeasurementEventCallback<long>((instrument, value, tags, _) => measurements.Enqueue((instrument.Name, value, ToDictionary(tags))));
        listener.SetMeasurementEventCallback<int>((instrument, value, tags, _) => measurements.Enqueue((instrument.Name, value, ToDictionary(tags))));
        listener.Start();

        return listener;
    }

    private static Dictionary<string, object?> ToDictionary(ReadOnlySpan<KeyValuePair<string, object?>> tags)
    {
        Dictionary<string, object?> result = [];

        foreach (KeyValuePair<string, object?> tag in tags)
            result[tag.Key] = tag.Value;

        return result;
    }

    /// <summary>A factory whose meters say it made them, so the listener hears this host alone and not a test running beside it.</summary>
    private sealed class TestMeterFactory : IMeterFactory
    {
        private readonly List<Meter> _meters = [];

        public Meter Create(MeterOptions options)
        {
            Meter meter = new(options.Name, options.Version, options.Tags, scope: this);
            _meters.Add(meter);

            return meter;
        }

        public void Dispose()
        {
            foreach (Meter meter in _meters)
                meter.Dispose();
        }
    }
}
