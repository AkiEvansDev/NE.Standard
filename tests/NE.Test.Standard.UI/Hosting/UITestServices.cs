using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Effects;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Sessions;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Shell.Files;
using NE.Standard.UI.Shell.Runtime;
using NE.Standard.UI.Shell.Services;
using NE.Standard.UI.Shell.Sessions;
using NE.Standard.UI.Shell.Updates;
using NE.Standard.UI.Shell.Updates.Server;

namespace NE.Test.Standard.UI.Hosting;

internal sealed class UITestSessionResolver : UserSessionResolverBase
{
    public const string AuthenticatedCredential = "authenticated";
    public const string AnonymousCredential = "anonymous";

    protected override Task<UserSessionContext> ResolveCoreAsync(UserSessionInitData initData, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(initData);

        UserSessionContext session = string.Equals(initData.Credential, AnonymousCredential, StringComparison.Ordinal)
            ? UserSessionContext.Anonymous(
                sessionId: "test-anonymous-session",
                language: "en",
                themeMode: UIThemeMode.Dark)
            : UserSessionContext.Authenticated(
                sessionId: "test-authenticated-session",
                language: "en",
                themeMode: UIThemeMode.Dark,
                roles: FrozenSet.ToFrozenSet(["user"], StringComparer.Ordinal),
                permissions: FrozenSet<string>.Empty);

        return Task.FromResult(session);
    }
}

internal sealed class UITestUpdateSink : IUIUpdateSink
{
    private readonly Lock _sync = new();

    private readonly List<(UIHandle Handle, ServerChangeSet Changes)> _changes = [];
    private readonly List<(IReadOnlyCollection<string> InstanceIds, ServerChangeSet Changes)> _deliveries = [];
    private readonly List<(UIHandle Handle, UICommandExecutionResult Result)> _commandResults = [];
    private readonly List<object> _sequence = [];

    private TaskCompletionSource<(UIHandle Handle, ServerChangeSet Changes)> _nextChanges =
        new(TaskCreationOptions.RunContinuationsAsynchronously);

    private TaskCompletionSource<(UIHandle Handle, UICommandExecutionResult Result)> _nextCommandResult =
        new(TaskCreationOptions.RunContinuationsAsynchronously);

    public IReadOnlyList<(UIHandle Handle, ServerChangeSet Changes)> Changes
    {
        get
        {
            lock (_sync)
                return [.. _changes];
        }
    }

    /// <summary>Every send so far with the instances it named, in the order it was sent.</summary>
    public IReadOnlyList<(IReadOnlyCollection<string> InstanceIds, ServerChangeSet Changes)> Deliveries
    {
        get
        {
            lock (_sync)
                return [.. _deliveries];
        }
    }

    /// <summary>Every change set and command result sent so far, in the one order they were sent.</summary>
    public IReadOnlyList<object> Sequence
    {
        get
        {
            lock (_sync)
                return [.. _sequence];
        }
    }

    public IReadOnlyList<(UIHandle Handle, UICommandExecutionResult Result)> CommandResults
    {
        get
        {
            lock (_sync)
                return [.. _commandResults];
        }
    }

    public Task SendChangesAsync(UIHandle handle, IReadOnlyCollection<string> instanceIds, ServerChangeSet changes, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(handle);
        ArgumentNullException.ThrowIfNull(instanceIds);
        ArgumentNullException.ThrowIfNull(changes);

        changes.Validate();

        lock (_sync)
        {
            (UIHandle handle, ServerChangeSet changes) entry = (handle, changes);

            _changes.Add(entry);
            _sequence.Add(changes);
            _deliveries.Add(([.. instanceIds], changes));
            _ = _nextChanges.TrySetResult(entry);
        }

        return Task.CompletedTask;
    }

    /// <summary>Every update pushed to one instance so far, in the order it was sent: an answer's own share among them.</summary>
    public ServerChangeSet SentTo(string instanceId)
    {
        List<ServerUIUpdate> updates = [];

        lock (_sync)
        {
            foreach ((IReadOnlyCollection<string> instanceIds, ServerChangeSet changes) in _deliveries)
            {
                if (instanceIds.Contains(instanceId))
                    updates.AddRange(changes.For(instanceId).Updates);
            }
        }

        return new ServerChangeSet { Updates = [.. updates] };
    }

    public Task SendCommandResultAsync(UIHandle handle, UICommandExecutionResult result, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(handle);
        ArgumentNullException.ThrowIfNull(result);

        result.Validate();

        lock (_sync)
        {
            (UIHandle handle, UICommandExecutionResult result) entry = (handle, result);

            _commandResults.Add(entry);
            _sequence.Add(result);
            _ = _nextCommandResult.TrySetResult(entry);
        }

        return Task.CompletedTask;
    }

    public async Task<(UIHandle Handle, ServerChangeSet Changes)> WaitForChangesAsync(CancellationToken cancellationToken)
    {
        Task<(UIHandle Handle, ServerChangeSet Changes)> task;

        lock (_sync)
        {
            if (_changes.Count > 0)
                return _changes[^1];

            task = _nextChanges.Task;
        }

        return await task.WaitAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<(UIHandle Handle, UICommandExecutionResult Result)> WaitForCommandResultAsync(CancellationToken cancellationToken)
    {
        Task<(UIHandle Handle, UICommandExecutionResult Result)> task;

        lock (_sync)
        {
            if (_commandResults.Count > 0)
                return _commandResults[^1];

            task = _nextCommandResult.Task;
        }

        return await task.WaitAsync(cancellationToken).ConfigureAwait(false);
    }

    public void Clear()
    {
        lock (_sync)
        {
            _changes.Clear();
            _deliveries.Clear();
            _commandResults.Clear();
            _sequence.Clear();

            _nextChanges = new TaskCompletionSource<(UIHandle Handle, ServerChangeSet Changes)>(TaskCreationOptions.RunContinuationsAsynchronously);

            _nextCommandResult = new TaskCompletionSource<(UIHandle Handle, UICommandExecutionResult Result)>(TaskCreationOptions.RunContinuationsAsynchronously);
        }
    }
}

/// <summary>Records what is staged and answers a fetch at a made-up address, as the web's stager answers one at its own.</summary>
internal sealed class UITestDownloadStager : IUIDownloadStager
{
    public List<(UIHandle Handle, string FileName, string ContentType)> Downloads { get; } = [];

    public Task<ClientEffect?> StageAsync(UIHandle handle, string fileName, string contentType, Stream content, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(handle);
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
        ArgumentException.ThrowIfNullOrWhiteSpace(contentType);
        ArgumentNullException.ThrowIfNull(content);
        cancellationToken.ThrowIfCancellationRequested();

        Downloads.Add((handle, fileName, contentType));

        return Task.FromResult<ClientEffect?>(new DownloadFileEffect($"/files/{fileName}", fileName));
    }

    public async Task<ClientEffect?> StageAsync(UIHandle handle, string fileName, string contentType, Func<Stream, CancellationToken, ValueTask> writeAsync, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(writeAsync);

        using MemoryStream buffer = new();
        await writeAsync(buffer, cancellationToken).ConfigureAwait(false);
        buffer.Position = 0;
        return await StageAsync(handle, fileName, contentType, buffer, cancellationToken).ConfigureAwait(false);
    }
}

internal sealed class UITestUploadService : IUIUploadService
{
    public UIUploadSelection Selection { get; set; } = new([]);

    public Task<UIUploadSelection> GetSelectionAsync(UIHandle handle, string selectionId, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(handle);
        ArgumentException.ThrowIfNullOrWhiteSpace(selectionId);

        return Task.FromResult(Selection);
    }

    public Task<UIUploadedFile> OpenAsync(UIHandle handle, string fileId, IProgress<double>? progress = null, CancellationToken cancellationToken = default)
        => throw new NotSupportedException();

    public Task<UIUploadedFile[]> OpenManyAsync(UIHandle handle, string[] fileIds, IProgress<double>? progress = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(handle);
        ArgumentNullException.ThrowIfNull(fileIds);

        return Task.FromResult(Array.Empty<UIUploadedFile>());
    }

    public Task<UITransferResult> CopyToAsync(UIHandle handle, string fileId, Stream destination, IProgress<double>? progress = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(handle);
        ArgumentException.ThrowIfNullOrWhiteSpace(fileId);
        ArgumentNullException.ThrowIfNull(destination);

        progress?.Report(1);

        return Task.FromResult(UITransferResult.Ok());
    }

    public Task<UITransferResult[]> CopyManyToAsync(UIHandle handle, string[] fileIds, Func<UIUploadFile, Stream> destinationFactory, IProgress<double>? progress = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(handle);
        ArgumentNullException.ThrowIfNull(fileIds);
        ArgumentNullException.ThrowIfNull(destinationFactory);

        progress?.Report(1);

        return Task.FromResult(Array.Empty<UITransferResult>());
    }
}
