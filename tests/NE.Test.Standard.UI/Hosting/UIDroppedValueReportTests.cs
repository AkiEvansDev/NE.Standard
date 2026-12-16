using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Application;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Runtime;
using NE.Standard.UI.Shell.Updates;
using NE.Standard.UI.Shell.Updates.Server;
using Xunit;

namespace NE.Test.Standard.UI.Hosting;

/// <summary>The page's report of a value dropped in Development goes out with nobody waiting for it: a send that fails is not left unobserved.</summary>
public sealed class UIDroppedValueReportTests
{
    [Fact]
    public async Task AReportWhoseSendFailsIsNotLeftUnobserved()
    {
        FailingResultSink sink = new();
        List<AggregateException> unobserved = [];

        void Record(object? sender, UnobservedTaskExceptionEventArgs args)
        {
            if (args.Exception.Flatten().InnerExceptions.Any(static exception => exception.Message == FailingResultSink.Failure))
            {
                lock (unobserved)
                    unobserved.Add(args.Exception);
            }
        }

        TaskScheduler.UnobservedTaskException += Record;

        try
        {
            await ReportThroughAFailingSendAsync(sink);

            // The failed send's task is now nobody's: collected, it would say so here.
            for (var i = 0; i < 3; i++)
            {
                GC.Collect();
                GC.WaitForPendingFinalizers();
            }

            lock (unobserved)
                Assert.Empty(unobserved);
        }
        finally
        {
            TaskScheduler.UnobservedTaskException -= Record;
        }
    }

    /// <summary>Drops a value in Development, whose report the sink fails, and waits for the send to have failed and the queue to have moved on.</summary>
    private static async Task ReportThroughAFailingSendAsync(FailingResultSink sink)
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost(configureServices: services =>
        {
            _ = services.AddSingleton(new UIPlatformDefaults { ReportsToPage = true });
            _ = services.AddSingleton<IUIUpdateSink>(sink);
        });

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-resolvable-items-view", "tab-1").ConfigureAwait(false);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        controller.RuntimeResolvableValue = new ThrowingResolvableValue();

        _ = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken).ConfigureAwait(false);

        await sink.Failed.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken).ConfigureAwait(false);

        // The dispatcher fails the push's task once the sink has thrown; past that, nothing holds it.
        await Task.Delay(100, TestContext.Current.CancellationToken).ConfigureAwait(false);
    }

    /// <summary>Takes every change set, and fails every pushed result.</summary>
    private sealed class FailingResultSink : IUIUpdateSink
    {
        public const string Failure = "The report's send failed on purpose.";

        private readonly TaskCompletionSource _failed = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task Failed => _failed.Task;

        public Task SendChangesAsync(UIHandle handle, IReadOnlyCollection<string> instanceIds, ServerChangeSet changes, CancellationToken cancellationToken = default)
            => Task.CompletedTask;

        public Task SendCommandResultAsync(UIHandle handle, UICommandExecutionResult result, CancellationToken cancellationToken = default)
        {
            _ = _failed.TrySetResult();

            return Task.FromException(new InvalidOperationException(Failure));
        }
    }
}
