using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Web.WebView2.Core;
using Microsoft.Win32;
using NE.Standard.UI.Server.Hosting;
using NE.Standard.UI.Shell.Files;

namespace NE.Standard.UI.Desktop.Hosting;

public sealed partial class DesktopShellControl
{
    private const int MaxSanitizedFileNameLength = 200;
    private const int MaxTempFileStemLength = 180;
    private const int MaxDialogExtensionLength = 32;
    private const int FileBufferSize = 64 * 1024;

    private static readonly HashSet<string> ReservedDosDeviceNames =
    [
        with(StringComparer.OrdinalIgnoreCase),
        "CON",
        "PRN",
        "AUX",
        "NUL",
        "CONIN$",
        "CONOUT$",
        "COM0",
        "COM1",
        "COM2",
        "COM3",
        "COM4",
        "COM5",
        "COM6",
        "COM7",
        "COM8",
        "COM9",
        "COM\u00B9",
        "COM\u00B2",
        "COM\u00B3",
        "LPT0",
        "LPT1",
        "LPT2",
        "LPT3",
        "LPT4",
        "LPT5",
        "LPT6",
        "LPT7",
        "LPT8",
        "LPT9",
        "LPT\u00B9",
        "LPT\u00B2",
        "LPT\u00B3"
    ];

    internal static string SanitizeWindowsFileName(string? rawName, string fallback = "download")
    {
        var safeFallback = string.IsNullOrWhiteSpace(fallback) ? "download" : SanitizeWindowsFileNameCore(fallback);
        if (safeFallback.Length == 0)
            safeFallback = "download";

        if (string.IsNullOrWhiteSpace(rawName))
            return safeFallback;

        var sanitized = SanitizeWindowsFileNameCore(rawName);
        return sanitized.Length == 0 ? safeFallback : sanitized;
    }

    private static string SanitizeWindowsFileNameCore(string rawName)
    {
        ReadOnlySpan<char> span = rawName.AsSpan().Trim();
        var lastSeparator = span.LastIndexOfAny('/', '\\');
        if (lastSeparator >= 0)
            span = span[(lastSeparator + 1)..];

        while (span.Length >= 2 && char.IsAsciiLetter(span[0]) && span[1] == ':')
            span = span[2..];

        if (span.IsEmpty)
            return string.Empty;

        StringBuilder builder = new(span.Length);
        for (var i = 0; i < span.Length; i++)
        {
            var ch = span[i];
            if (char.IsHighSurrogate(ch))
            {
                if (i + 1 < span.Length && char.IsLowSurrogate(span[i + 1]))
                    _ = builder.Append(ch).Append(span[++i]);
                else
                    _ = builder.Append('_');

                continue;
            }

            if (char.IsLowSurrogate(ch) || IsInvalidWindowsFileNameChar(ch))
            {
                _ = builder.Append('_');
                continue;
            }

            _ = builder.Append(ch);
        }

        var trimmed = TrimSurroundingSpacesAndTrailingDots(builder.ToString());
        if (trimmed.Length == 0)
            return string.Empty;

        if (IsReservedWindowsFileName(trimmed))
            trimmed = "_" + trimmed;

        if (trimmed.Length > MaxSanitizedFileNameLength)
            trimmed = TruncatePreservingExtension(trimmed, MaxSanitizedFileNameLength);

        return trimmed;
    }

    private static bool IsInvalidWindowsFileNameChar(char ch)
        => ch < (char)0x20 || char.IsControl(ch) || ch is '<' or '>' or ':' or '"' or '/' or '\\' or '|' or '?' or '*';

    private static string TrimSurroundingSpacesAndTrailingDots(ReadOnlySpan<char> span)
    {
        var start = 0;
        var end = span.Length;

        while (start < end && char.IsWhiteSpace(span[start]))
            start++;

        while (end > start && (span[end - 1] == '.' || char.IsWhiteSpace(span[end - 1])))
            end--;

        return start >= end ? string.Empty : span[start..end].ToString();
    }

    private static bool IsReservedWindowsFileName(string candidate)
    {
        var dotIndex = candidate.IndexOf('.', StringComparison.Ordinal);
        ReadOnlySpan<char> stem = dotIndex >= 0 ? candidate.AsSpan(0, dotIndex) : candidate.AsSpan();
        while (!stem.IsEmpty && (stem[^1] == '.' || char.IsWhiteSpace(stem[^1])))
            stem = stem[..^1];

        return !stem.IsEmpty && ReservedDosDeviceNames.GetAlternateLookup<ReadOnlySpan<char>>().Contains(stem);
    }

    private static string TruncatePreservingExtension(string fileName, int maxLength)
    {
        var ext = Path.GetExtension(fileName);
        if (ext.Length >= maxLength / 2)
            ext = string.Empty;

        var keepStemLength = maxLength - ext.Length;
        if (keepStemLength > 0 && char.IsHighSurrogate(fileName[keepStemLength - 1]))
            keepStemLength--;

        var stem = TrimSurroundingSpacesAndTrailingDots(fileName.AsSpan(0, keepStemLength));
        if (stem.Length == 0)
            stem = "_";

        return TrimSurroundingSpacesAndTrailingDots((stem + ext).AsSpan());
    }

    internal static string? TryBuildSaveDialogFilter(string? fileName, out string? defaultExtension)
    {
        defaultExtension = null;
        if (string.IsNullOrWhiteSpace(fileName))
            return null;

        var rawExtension = Path.GetExtension(fileName);
        if (string.IsNullOrWhiteSpace(rawExtension))
            return null;

        StringBuilder clean = new(rawExtension.Length);
        for (var i = 0; i < rawExtension.Length && clean.Length < MaxDialogExtensionLength; i++)
        {
            var ch = rawExtension[i];
            if (ch == '.' || char.IsWhiteSpace(ch) || IsInvalidWindowsFileNameChar(ch) || ch == ';')
                continue;

            _ = clean.Append(ch);
        }

        if (clean.Length == 0)
            return null;

        var ext = clean.ToString();
        defaultExtension = "." + ext;
        return $"*.{ext}|*.{ext}|*.*|*.*";
    }

    internal static string ResolveUniqueFilePath(string directory, string? rawFileName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);

        var fullDirectory = Path.GetFullPath(directory);
        var directoryPrefix = Path.EndsInDirectorySeparator(fullDirectory)
            ? fullDirectory
            : fullDirectory + Path.DirectorySeparatorChar;
        var safeFileName = SanitizeWindowsFileName(rawFileName);

        var firstCandidate = EnsureContainedFilePath(fullDirectory, directoryPrefix, safeFileName);
        if (!File.Exists(firstCandidate))
            return firstCandidate;

        var stem = Path.GetFileNameWithoutExtension(safeFileName);
        var ext = Path.GetExtension(safeFileName);
        for (var i = 2; i < 10000; i++)
        {
            var numberedName = string.Create(CultureInfo.InvariantCulture, $"{stem} ({i}){ext}");
            var next = EnsureContainedFilePath(fullDirectory, directoryPrefix, numberedName);
            if (!File.Exists(next))
                return next;
        }

        var fallbackName = string.Create(CultureInfo.InvariantCulture, $"{stem}-{Guid.NewGuid():N}{ext}");
        return EnsureContainedFilePath(fullDirectory, directoryPrefix, fallbackName);
    }

    private static string EnsureContainedFilePath(string fullDirectory, string directoryPrefix, string candidateFileName)
    {
        var fullCandidate = Path.GetFullPath(Path.Combine(fullDirectory, candidateFileName));
        var candidateParent = Path.GetDirectoryName(fullCandidate);
        var expectedParent = Path.TrimEndingDirectorySeparator(fullDirectory);

        if (!fullCandidate.StartsWith(directoryPrefix, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(candidateParent, expectedParent, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Resolved download path escaped the configured downloads directory.");
        }

        return fullCandidate;
    }

    internal async Task<bool> DeliverStagedDownloadAsync(IUIFileStore store, string sessionId, Uri downloadUri, string token, string? fileName, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentException.ThrowIfNullOrWhiteSpace(sessionId);
        ArgumentNullException.ThrowIfNull(downloadUri);
        ArgumentException.ThrowIfNullOrWhiteSpace(token);

        UIStagedDownload? staged = await store.TakeDownloadAsync(sessionId, token, cancellationToken).ConfigureAwait(true);
        if (staged is null)
            return false;

        await using (staged.ConfigureAwait(true))
        {
            var rawName = !string.IsNullOrWhiteSpace(fileName) ? fileName : staged.FileName;
            var suggestedName = SanitizeWindowsFileName(rawName);
            var initialDirectory = ResolveDownloadsDirectory(Host.Options);
            string? targetPath;

            if (Host.Options.DownloadMode == DesktopDownloadMode.Directory)
            {
                _ = Directory.CreateDirectory(initialDirectory);
                targetPath = ResolveUniqueFilePath(initialDirectory, suggestedName);
            }
            else
            {
                targetPath = (SaveFileDialogPrompt ?? ShowSaveFileDialog)(initialDirectory, suggestedName);
                if (string.IsNullOrWhiteSpace(targetPath))
                    return true;
            }

            var fullTargetPath = Path.GetFullPath(targetPath);
            try
            {
                var bytesWritten = await Task
                    .Run(() => SaveStagedDownloadAtomicallyAsync(staged, fullTargetPath, cancellationToken), cancellationToken)
                    .ConfigureAwait(true);

                if (Host.Services.GetService<WebUIMetrics>() is { } metrics)
                    metrics.FileDownloaded(bytesWritten);

                DownloadCompleted?.Invoke(this, new DesktopDownloadCompletedEventArgs(downloadUri, fullTargetPath, succeeded: true));
            }
            catch (Exception ex)
            {
                Host.LogHostWarning(typeof(DesktopShellControl).FullName!, $"Saving download '{suggestedName}' to '{fullTargetPath}' failed.", ex);
                DownloadCompleted?.Invoke(this, new DesktopDownloadCompletedEventArgs(downloadUri, fullTargetPath, succeeded: false));
            }

            return true;
        }
    }

    private static string ResolveDownloadsDirectory(DesktopHostOptions options)
    {
        if (!string.IsNullOrWhiteSpace(options.DownloadsDirectory))
            return Path.GetFullPath(options.DownloadsDirectory);

        var userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return Path.Combine(userProfile, "Downloads");
    }

    private string? ShowSaveFileDialog(string initialDirectory, string suggestedName)
    {
        var safeSuggested = SanitizeWindowsFileName(suggestedName);
        SaveFileDialog dialog = new()
        {
            FileName = safeSuggested,
            InitialDirectory = Directory.Exists(initialDirectory) ? initialDirectory : null,
            OverwritePrompt = true
        };

        if (TryBuildSaveDialogFilter(safeSuggested, out var defaultExtension) is { } filter && defaultExtension is not null)
        {
            dialog.DefaultExt = defaultExtension;
            dialog.Filter = filter;
        }

        Window? owner = Window.GetWindow(this);
        var accepted = owner is not null ? dialog.ShowDialog(owner) : dialog.ShowDialog();
        return accepted == true && !string.IsNullOrWhiteSpace(dialog.FileName) ? dialog.FileName : null;
    }

    private static async Task<long> SaveStagedDownloadAtomicallyAsync(UIStagedDownload staged, string fullDestination, CancellationToken cancellationToken)
    {
        var directory = Path.GetDirectoryName(fullDestination);
        if (!string.IsNullOrEmpty(directory))
            _ = Directory.CreateDirectory(directory);

        var tempPath = CreateSiblingTempPath(fullDestination);
        try
        {
            long bytesWritten;
            FileStream destination = new(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, FileBufferSize, FileOptions.Asynchronous | FileOptions.SequentialScan);
            await using (destination.ConfigureAwait(false))
            {
                if (staged.WriteToAsync is not null)
                {
                    bytesWritten = await staged.WriteBoundedToAsync(destination, cancellationToken).ConfigureAwait(false);
                }
                else
                {
                    await staged.Content.CopyToAsync(destination, FileBufferSize, cancellationToken).ConfigureAwait(false);
                    bytesWritten = destination.Length;
                }
            }

            File.Move(tempPath, fullDestination, overwrite: true);
            return bytesWritten;
        }
        catch
        {
            TryDeleteTempFile(tempPath);
            throw;
        }
    }

    private static string CreateSiblingTempPath(string fullDestination)
    {
        var directory = Path.GetDirectoryName(fullDestination);
        var targetDir = string.IsNullOrEmpty(directory) ? "." : directory;
        var baseName = Path.GetFileName(fullDestination);
        if (baseName.Length > MaxTempFileStemLength)
        {
            var cut = char.IsHighSurrogate(baseName[MaxTempFileStemLength - 1]) ? MaxTempFileStemLength - 1 : MaxTempFileStemLength;
            baseName = baseName[..cut];
        }

        return Path.Combine(targetDir, string.Create(CultureInfo.InvariantCulture, $".{baseName}.{Guid.NewGuid():N}.tmp"));
    }

    private static void TryDeleteTempFile(string path)
    {
        try
        {
            if (File.Exists(path))
                File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }

    private void OnDownloadStarting(object? sender, CoreWebView2DownloadStartingEventArgs e)
    {
        e.Handled = true;

        var suggestedName = SanitizeWindowsFileName(e.ResultFilePath);
        Uri sourceUri = Uri.TryCreate(e.DownloadOperation.Uri, UriKind.Absolute, out Uri? parsed)
            ? parsed
            : Host.BrowserBaseUri;

        var initialDirectory = ResolveDownloadsDirectory(Host.Options);

        if (Host.Options.DownloadMode == DesktopDownloadMode.Directory)
        {
            _ = Directory.CreateDirectory(initialDirectory);
            var targetPath = ResolveUniqueFilePath(initialDirectory, suggestedName);
            e.ResultFilePath = targetPath;
            TrackDownload(e.DownloadOperation, sourceUri, targetPath);
            return;
        }

        CoreWebView2Deferral deferral = e.GetDeferral();
        _ = Dispatcher.InvokeAsync(() => PromptSaveDownload(e, deferral, sourceUri, initialDirectory, suggestedName));
    }

    private void TrackDownload(CoreWebView2DownloadOperation operation, Uri sourceUri, string targetPath)
    {
        void OnStateChanged(object? sender, object args)
        {
            if (operation.State == CoreWebView2DownloadState.InProgress)
                return;

            operation.StateChanged -= OnStateChanged;
            var succeeded = operation.State == CoreWebView2DownloadState.Completed;
            DownloadCompleted?.Invoke(this, new DesktopDownloadCompletedEventArgs(sourceUri, targetPath, succeeded));
        }

        operation.StateChanged += OnStateChanged;
    }

    private void PromptSaveDownload(CoreWebView2DownloadStartingEventArgs e, CoreWebView2Deferral deferral, Uri sourceUri, string initialDirectory, string suggestedName)
    {
        using (deferral)
        {
            if (_disposed)
            {
                e.Cancel = true;
                return;
            }

            var chosenPath = (SaveFileDialogPrompt ?? ShowSaveFileDialog)(initialDirectory, suggestedName);
            if (string.IsNullOrWhiteSpace(chosenPath))
            {
                e.Cancel = true;
                return;
            }

            e.ResultFilePath = chosenPath;
            TrackDownload(e.DownloadOperation, sourceUri, chosenPath);
        }
    }
}
