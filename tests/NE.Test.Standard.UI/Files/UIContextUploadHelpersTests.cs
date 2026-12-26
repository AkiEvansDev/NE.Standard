using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NE.Standard.UI.Application;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Files;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Shell.Files;
using NE.Standard.UI.Shell.Runtime;
using NE.Standard.UI.Shell.Services;
using NE.Standard.UI.Startup;
using NE.Standard.UI.Testing;
using Xunit;

namespace NE.Test.Standard.UI.Files;

public sealed class UIContextUploadHelpersTests
{
    [Fact]
    public async Task OpenFirstUploadAndReadUploadBytesWorkInsideExclusiveAndBackgroundCommands()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        FakeUploadFileStore store = new();

        await using UITestApp app = UITestApp.Create<UploadHelpersStartup>(services =>
        {
            _ = services.RemoveAll<IUIUploadService>();
            _ = services.AddSingleton<IUIFileStore>(store);
            _ = services.AddSingleton<IUIUploadService, StandardUploadService>();
        });

        UITestPage page = await app.OpenAsync("/uploads", cancellationToken: ct);
        UploadHelpersController controller = page.Controller<UploadHelpersController>();
        var sessionId = controller.Context.Handle.Session.SessionId;

        // Null, whitespace, and empty selections return null without throwing, while invalid maxBytes throws immediately.
        _ = await page.Component("check-empty").ClickAsync(ct);
        Assert.True(controller.EmptyChecksPassed);

        // Multi-file selection opens/reads the first file, across multi-chunk payloads (> 64 KB) with monotonic progress.
        var payload = new byte[160 * 1024];
        for (var i = 0; i < payload.Length; i++)
            payload[i] = (byte)((i * 31) & 0xFF);

        _ = await store.SaveUploadAsync(sessionId, "multi", "first.bin", "application/octet-stream", new MemoryStream(payload), ct);
        _ = await store.SaveUploadAsync(sessionId, "multi", "second.bin", "text/plain", new MemoryStream([1, 2, 3]), ct);

        controller.SelectionId = "multi";
        controller.MaxBytes = payload.Length;
        _ = await page.Component("read-exclusive").ClickAsync(ct);

        Assert.Equal("first.bin", controller.OpenedFileName);
        Assert.Equal("first.bin", controller.ReadResult?.Metadata.FileName);
        Assert.Equal(payload, controller.ReadResult?.Content);
        Assert.NotEmpty(controller.ProgressReports);
        Assert.Equal(1d, controller.ProgressReports[^1]);

        // Zero-byte file succeeds and reports completion.
        _ = await store.SaveUploadAsync(sessionId, "zero", "empty.txt", "text/plain", new MemoryStream([]), ct);
        controller.SelectionId = "zero";
        controller.MaxBytes = 8;
        _ = await page.Component("read-background").ClickAsync(ct);

        Assert.Equal("empty.txt", controller.BackgroundResult?.Metadata.FileName);
        Assert.Empty(controller.BackgroundResult?.Content ?? [1]);

        // Declared size above maxBytes is refused before opening the stream.
        store.OpenCalls = 0;
        controller.SelectionId = "multi";
        controller.MaxBytes = payload.Length - 1;
        _ = await page.Component("check-oversized").ClickAsync(ct);

        Assert.True(controller.DeclaredOversizedRefused);
        Assert.Equal(0, store.OpenCalls);

        // Lying/growing stream whose declared Size fits maxBytes but whose stream yields maxBytes + 1 bytes is refused and disposed.
        using TrackingMemoryStream growingStream = new([1, 2, 3, 4, 5, 6, 7, 8, 9]);
        store.RegisterRaw(sessionId, "lying", new UIUploadFile { FileId = "lying-1", FileName = "growing.log", Size = 4 }, growingStream);

        controller.SelectionId = "lying";
        controller.MaxBytes = 8;
        _ = await page.Component("check-oversized").ClickAsync(ct);

        Assert.True(controller.DeclaredOversizedRefused);
        Assert.True(growingStream.Disposed);

        // maxBytes above Array.MaxLength clamps effective read ceiling and error reporting to Array.MaxLength.
        store.OpenCalls = 0;
        store.RegisterRaw(sessionId, "over-array", new UIUploadFile { FileId = "over-array-1", FileName = "huge.bin", Size = (long)Array.MaxLength + 1 }, new MemoryStream([]));
        controller.SelectionId = "over-array";
        controller.MaxBytes = long.MaxValue;
        _ = await page.Component("check-oversized").ClickAsync(ct);

        Assert.True(controller.DeclaredOversizedRefused);
        Assert.Contains($"{Array.MaxLength}-byte", controller.OversizedErrorMessage, StringComparison.Ordinal);
        Assert.Equal(0, store.OpenCalls);
    }

    [Fact]
    public async Task ReadUploadBytesCapturesConnectionAtomicallyAcrossConcurrentPerClientRefreshConnection()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        FakeUploadFileStore initialStore = new();
        FakeUploadFileStore swappedStore = new();

        await using UITestApp app = UITestApp.Create<PerClientUploadHelpersStartup>(services =>
        {
            _ = services.RemoveAll<IUIUploadService>();
            _ = services.AddSingleton<IUIFileStore>(initialStore);
            _ = services.AddSingleton<IUIUploadService, StandardUploadService>();
        });

        UITestPage page = await app.OpenAsync("/uploads-shared", cancellationToken: ct);
        UploadHelpersController controller = page.Controller<UploadHelpersController>();
        var sessionId = controller.Context.Handle.Session.SessionId;

        using GatedReadStream gatedStream = new([10, 20, 30, 40, 50, 60]);
        initialStore.RegisterRaw(sessionId, "in-flight", new UIUploadFile { FileId = "gated-1", FileName = "packet.bin", Size = 6 }, gatedStream);

        // Call directly outside an active ambient Invocation (posted/background flow reading Context._connection) while RefreshConnection swaps _connection.
        Task<UIUploadedBytes?> readTask = controller.Context.Uploads.ReadBytesAsync("in-flight", maxBytes: 32, cancellationToken: ct);
        await gatedStream.FirstReadEntered.Task.WaitAsync(ct).ConfigureAwait(true);

        controller.Context.RefreshConnection(
            controller.Context.Handle,
            new NoOpDownloadStager(),
            new StandardUploadService(swappedStore)
        );

        _ = gatedStream.AllowReadToProceed.TrySetResult();
        UIUploadedBytes? result = await readTask.ConfigureAwait(true);

        Assert.NotNull(result);
        Assert.Equal("packet.bin", result.Metadata.FileName);
        Assert.Equal(new byte[] { 10, 20, 30, 40, 50, 60 }, result.Content);
        Assert.Equal(0, swappedStore.OpenCalls);
    }

    private sealed class PerClientUploadHelpersStartup : UIStartupBase
    {
        protected override void ConfigureApplication(UIApplicationBuilder builder)
            => _ = builder
                .ConfigurePersistence(static options => options.Lifetime = UIRuntimeLifetime.PerClient)
                .Route<UploadHelpersView, UploadHelpersController>("/uploads-shared");
    }

    private sealed class UploadHelpersStartup : UIStartupBase
    {
        protected override void ConfigureApplication(UIApplicationBuilder builder)
            => _ = builder.Route<UploadHelpersView, UploadHelpersController>("/uploads");
    }

    private sealed class UploadHelpersView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.context.upload-helpers";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new ButtonComponent("check-empty").OnClick(nameof(UploadHelpersController.CheckEmptySelectionsAsync)))
                .AddChild(new ButtonComponent("read-exclusive").OnClick(nameof(UploadHelpersController.ReadExclusiveAsync)))
                .AddChild(new ButtonComponent("read-background").OnClick(nameof(UploadHelpersController.ReadBackgroundAsync)))
                .AddChild(new ButtonComponent("check-oversized").OnClick(nameof(UploadHelpersController.CheckOversizedAsync)));
    }

    private sealed class UploadHelpersController : UIControllerBase
    {
        internal string? SelectionId { get; set; }
        internal long MaxBytes { get; set; } = 1024;
        public bool EmptyChecksPassed { get; private set; }
        public string? OpenedFileName { get; private set; }
        public UIUploadedBytes? ReadResult { get; private set; }
        public UIUploadedBytes? BackgroundResult { get; private set; }
        public bool DeclaredOversizedRefused { get; private set; }
        public string? OversizedErrorMessage { get; private set; }
        public List<double> ProgressReports { get; } = [];

        [UICommand]
        public async Task CheckEmptySelectionsAsync(CancellationToken cancellationToken)
        {
            _ = await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => Context.Uploads.ReadBytesAsync(null, 0, cancellationToken: cancellationToken)).ConfigureAwait(false);
            _ = await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => Context.Uploads.ReadBytesAsync("any", -4, cancellationToken: cancellationToken)).ConfigureAwait(false);

            EmptyChecksPassed = await Context.Uploads.OpenFirstAsync(null, cancellationToken: cancellationToken).ConfigureAwait(false) is null
                && await Context.Uploads.OpenFirstAsync("   ", cancellationToken: cancellationToken).ConfigureAwait(false) is null
                && await Context.Uploads.OpenFirstAsync("missing-selection", cancellationToken: cancellationToken).ConfigureAwait(false) is null
                && await Context.Uploads.ReadBytesAsync(null, 16, cancellationToken: cancellationToken).ConfigureAwait(false) is null
                && await Context.Uploads.ReadBytesAsync("  ", 16, cancellationToken: cancellationToken).ConfigureAwait(false) is null
                && await Context.Uploads.ReadBytesAsync("missing-selection", 16, cancellationToken: cancellationToken).ConfigureAwait(false) is null;
        }

        [UICommand]
        public async Task ReadExclusiveAsync(CancellationToken cancellationToken)
        {
            UIUploadedFile? opened = await Context.Uploads.OpenFirstAsync(SelectionId, cancellationToken: cancellationToken).ConfigureAwait(false);
            Assert.NotNull(opened);
            await using (opened.ConfigureAwait(false))
                OpenedFileName = opened.Metadata.FileName;

            ProgressReports.Clear();
            SynchronousProgress progress = new(ProgressReports.Add);
            ReadResult = await Context.Uploads.ReadBytesAsync(SelectionId, MaxBytes, progress, cancellationToken).ConfigureAwait(false);
        }

        [UICommand(ConcurrencyMode = UICommandConcurrencyMode.Background)]
        public async Task ReadBackgroundAsync(CancellationToken cancellationToken)
            => BackgroundResult = await Context.Uploads.ReadBytesAsync(SelectionId, MaxBytes, cancellationToken: cancellationToken).ConfigureAwait(false);

        [UICommand]
        public async Task CheckOversizedAsync(CancellationToken cancellationToken)
        {
            DeclaredOversizedRefused = false;
            InvalidOperationException ex = await Assert.ThrowsAsync<InvalidOperationException>(() => Context.Uploads.ReadBytesAsync(SelectionId, MaxBytes, cancellationToken: cancellationToken)).ConfigureAwait(false);
            OversizedErrorMessage = ex.Message;
            DeclaredOversizedRefused = true;
        }
    }

    private sealed class GatedReadStream(byte[] payload) : Stream
    {
        private int _offset;

        public TaskCompletionSource FirstReadEntered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource AllowReadToProceed { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => _offset; set => throw new NotSupportedException(); }

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            _ = FirstReadEntered.TrySetResult();
            await AllowReadToProceed.Task.WaitAsync(cancellationToken).ConfigureAwait(false);

            if (_offset >= payload.Length)
                return 0;

            var count = Math.Min(buffer.Length, payload.Length - _offset);
            payload.AsMemory(_offset, count).CopyTo(buffer);
            _offset += count;
            return count;
        }

        public override int Read(byte[] buffer, int offset, int count)
            => throw new NotSupportedException();

        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    private sealed class NoOpDownloadStager : IUIDownloadStager
    {
        public Task<NE.Standard.UI.Abstractions.Effects.ClientEffect?> StageAsync(UIHandle handle, string fileName, string contentType, Stream content, CancellationToken cancellationToken = default)
            => Task.FromResult<NE.Standard.UI.Abstractions.Effects.ClientEffect?>(null);

        public Task<NE.Standard.UI.Abstractions.Effects.ClientEffect?> StageAsync(UIHandle handle, string fileName, string contentType, Func<Stream, CancellationToken, ValueTask> writeAsync, CancellationToken cancellationToken = default)
            => Task.FromResult<NE.Standard.UI.Abstractions.Effects.ClientEffect?>(null);
    }

    private sealed class SynchronousProgress(Action<double> handler) : IProgress<double>
    {
        public void Report(double value)
            => handler(value);
    }

    private sealed class TrackingMemoryStream(byte[] buffer) : MemoryStream(buffer, writable: false)
    {
        public bool Disposed { get; private set; }

        protected override void Dispose(bool disposing)
        {
            Disposed = true;
            base.Dispose(disposing);
        }
    }

    private sealed class FakeUploadFileStore : IUIFileStore
    {
        private readonly Dictionary<(string SessionId, string SelectionId), List<UIUploadFile>> _selections = [];
        private readonly Dictionary<(string SessionId, string FileId), (UIUploadFile Metadata, Func<Stream> Open)> _files = [];
        private int _nextId;

        public int OpenCalls { get; set; }

        public void RegisterRaw(string sessionId, string selectionId, UIUploadFile metadata, Stream singleOpenStream)
        {
            if (!_selections.TryGetValue((sessionId, selectionId), out List<UIUploadFile>? list))
            {
                list = [];
                _selections[(sessionId, selectionId)] = list;
            }

            list.Add(metadata);
            _files[(sessionId, metadata.FileId)] = (metadata, () => singleOpenStream);
        }

        public async Task<UIUploadFile> SaveUploadAsync(string sessionId, string selectionId, string fileName, string? contentType, Stream content, CancellationToken cancellationToken = default)
        {
            using MemoryStream copy = new();
            await content.CopyToAsync(copy, cancellationToken).ConfigureAwait(false);
            var bytes = copy.ToArray();
            UIUploadFile metadata = new()
            {
                FileId = $"f-{++_nextId}",
                FileName = fileName,
                ContentType = contentType,
                Size = bytes.Length
            };

            if (!_selections.TryGetValue((sessionId, selectionId), out List<UIUploadFile>? list))
            {
                list = [];
                _selections[(sessionId, selectionId)] = list;
            }

            list.Add(metadata);
            _files[(sessionId, metadata.FileId)] = (metadata, () => new MemoryStream(bytes, writable: false));
            return metadata;
        }

        public Task<IReadOnlyList<UIUploadFile>> GetSelectionAsync(string sessionId, string selectionId, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<UIUploadFile>>(_selections.TryGetValue((sessionId, selectionId), out List<UIUploadFile>? list) ? [.. list] : []);

        public Task<UIUploadFile?> GetUploadAsync(string sessionId, string fileId, CancellationToken cancellationToken = default)
            => Task.FromResult(_files.TryGetValue((sessionId, fileId), out (UIUploadFile Metadata, Func<Stream> Open) entry) ? entry.Metadata : null);

        public Task<Stream?> OpenUploadAsync(string sessionId, string fileId, CancellationToken cancellationToken = default)
        {
            OpenCalls++;
            return Task.FromResult(_files.TryGetValue((sessionId, fileId), out (UIUploadFile Metadata, Func<Stream> Open) entry) ? entry.Open() : null);
        }

        public Task<string> StageDownloadAsync(string sessionId, string fileName, string contentType, Stream content, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<string> StageDownloadAsync(string sessionId, string fileName, string contentType, Func<Stream, CancellationToken, ValueTask> writeAsync, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<UIStagedDownload?> TakeDownloadAsync(string sessionId, string token, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task RemoveSelectionAsync(string sessionId, string selectionId, CancellationToken cancellationToken = default)
            => Task.CompletedTask;

        public Task RemoveSessionAsync(string sessionId, CancellationToken cancellationToken = default)
            => Task.CompletedTask;

        public Task MoveSessionAsync(string fromSessionId, string toSessionId, CancellationToken cancellationToken = default)
            => Task.CompletedTask;

        public Task<int> CleanupAsync(DateTime utcNow, TimeSpan uploadRetention, TimeSpan downloadRetention, CancellationToken cancellationToken = default)
            => Task.FromResult(0);
    }
}
