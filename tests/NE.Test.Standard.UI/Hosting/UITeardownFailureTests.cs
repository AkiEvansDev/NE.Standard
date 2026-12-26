using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NE.Standard.UI.Abstractions.Effects;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Scheduling;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Shell.Controllers;
using NE.Standard.UI.Shell.Files;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Runtime;
using NE.Standard.UI.Shell.Sessions;
using Xunit;

namespace NE.Test.Standard.UI.Hosting;

/// <summary>A session or a runtime torn down while something fails is still torn down whole (#111).</summary>
public sealed class UITeardownFailureTests
{
    [Fact]
    public async Task ASessionEndWhoseFileStoreThrowsStillSendsItsOtherTabsAway()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost(
            static application => _ = application
                .ConfigurePersistence(static persistence => persistence.Lifetime = UIRuntimeLifetime.PerClient)
                .SignInView<UITestRoleCommandView, UITestController>("/sign-in"),
            static services => _ = services.AddSingleton<IUIFileStore, FailingFileStore>()
        );

        RuntimeResolution asking = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-scenario", "tab-1");
        RuntimeResolution other = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-scenario", "tab-2");

        _ = await Assert.ThrowsAsync<IOException>(() => testHost.Host.EndSessionAsync(asking.Handle.Session.SessionId, except: asking.Handle, TestContext.Current.CancellationToken));

        (UIHandle viewer, UICommandExecutionResult result) = Assert.Single(testHost.Updates.CommandResults);

        Assert.Equal(other.Handle.Instance.Id, viewer.Instance.Id);
        _ = Assert.IsType<NavigateEffect>(Assert.Single(result.Command.Effects));
    }

    [Fact]
    public async Task TheSweepEndsEveryRemovedSessionWhenOneFails()
    {
        List<string> ended = [];
        UISessionCleanupTask sweep = new(
            static () => new SweptStore(["a", "b", "c"]),
            (sessionId, _) =>
            {
                ended.Add(sessionId);

                return sessionId == "a" ? throw new IOException("The first end failed.") : Task.FromResult(0);
            },
            NullLogger.Instance,
            TimeSpan.FromMinutes(1),
            new UISessionOptions()
        );

        await sweep.ExecuteAsync(DateTime.UtcNow, TestContext.Current.CancellationToken);

        Assert.Equal(["a", "b", "c"], ended);
    }

    /// <summary>A runtime disposed at once by its failed initialization takes no posted detach: the handler hears the failure once.</summary>
    [Fact]
    public async Task AnInitializationThatThrowsReachesTheHandlerOnce()
    {
        using UIFailingInitializeController controller = new();
        using UITestHost testHost = UITestHostFactory.Create(
            configureServices: services => _ = services.AddTransient(_ => controller),
            configureApplication: static application => _ = application.Route<UIFailingInitializeView, UIFailingInitializeController>("/failing-initialize")
        );

        _ = await Assert.ThrowsAnyAsync<Exception>(() => UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/failing-initialize", "tab-1"));

        // Whatever was posted to the disposed runtime has run, or been dropped, by now.
        await controller.Context.Runtime.WhenPostedRanAsync().WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        Assert.Equal(["Initialize"], controller.Operations);
    }

    /// <summary>A store that answers a sweep with the sessions it was given.</summary>
    private sealed class SweptStore(IReadOnlyList<string> removed) : DelegatingSessionStore
    {
        public override ValueTask<IReadOnlyList<string>> CleanupAsync(DateTime utcNow, UISessionOptions options, CancellationToken cancellationToken = default)
            => ValueTask.FromResult(removed);
    }

    /// <summary>A file store whose session removal fails, as a custom store on a broken disk would.</summary>
    private sealed class FailingFileStore : IUIFileStore
    {
        public Task<UIUploadFile> SaveUploadAsync(string sessionId, string selectionId, string fileName, string? contentType, Stream content, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<IReadOnlyList<UIUploadFile>> GetSelectionAsync(string sessionId, string selectionId, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<UIUploadFile>>([]);

        public Task<UIUploadFile?> GetUploadAsync(string sessionId, string fileId, CancellationToken cancellationToken = default)
            => Task.FromResult<UIUploadFile?>(null);

        public Task<Stream?> OpenUploadAsync(string sessionId, string fileId, CancellationToken cancellationToken = default)
            => Task.FromResult<Stream?>(null);

        public Task<string> StageDownloadAsync(string sessionId, string fileName, string contentType, Stream content, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<string> StageDownloadAsync(string sessionId, string fileName, string contentType, Func<Stream, CancellationToken, ValueTask> writeAsync, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<UIStagedDownload?> TakeDownloadAsync(string sessionId, string token, CancellationToken cancellationToken = default)
            => Task.FromResult<UIStagedDownload?>(null);

        public Task RemoveSelectionAsync(string sessionId, string selectionId, CancellationToken cancellationToken = default)
            => Task.CompletedTask;

        public Task RemoveSessionAsync(string sessionId, CancellationToken cancellationToken = default)
            => throw new IOException("The disk is gone.");

        public Task MoveSessionAsync(string fromSessionId, string toSessionId, CancellationToken cancellationToken = default)
            => Task.CompletedTask;

        public Task<int> CleanupAsync(DateTime utcNow, TimeSpan uploadRetention, TimeSpan downloadRetention, CancellationToken cancellationToken = default)
            => Task.FromResult(0);
    }
}

/// <summary>A controller whose initialization fails, recording every operation its handler hears.</summary>
internal sealed partial class UIFailingInitializeController : UIControllerBase
{
    private readonly ConcurrentQueue<string> _operations = new();

    public string[] Operations => [.. _operations];

    [RecursiveMember]
    public partial string Title { get; set; } = "Initial";

    protected override Task OnInitializeAsync(CancellationToken cancellationToken)
        => throw new InvalidOperationException("Initialization failed.");

    public override Task<RuntimeExceptionResult> HandleRuntimeExceptionAsync(RuntimeExceptionContext context, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);

        _operations.Enqueue(context.Operation);

        return base.HandleRuntimeExceptionAsync(context, cancellationToken);
    }
}

internal sealed class UIFailingInitializeView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "failing-initialize";

    protected override IVisualComponent CreateContent()
        => new TextComponent().BindTitle(nameof(UIFailingInitializeController.Title));
}
