using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using NE.Standard.UI.Shell.Files;
using NE.Standard.UI.Shell.Runtime;

namespace NE.Standard.UI.Shell.Services;

/// <summary>
/// Provides file upload access for a connected UI client.
/// </summary>
public interface IUIUploadService
{
    /// <summary>
    /// Gets files selected by the client for a selection id.
    /// </summary>
    Task<UIUploadSelection> GetSelectionAsync(UIHandle handle, string selectionId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Opens an uploaded file for reading.
    /// </summary>
    Task<UIUploadedFile> OpenAsync(UIHandle handle, string fileId, IProgress<double>? progress = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Opens multiple uploaded files for reading.
    /// </summary>
    Task<UIUploadedFile[]> OpenManyAsync(UIHandle handle, string[] fileIds, IProgress<double>? progress = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Copies an uploaded file to a destination stream.
    /// </summary>
    Task<UITransferResult> CopyToAsync(UIHandle handle, string fileId, Stream destination, IProgress<double>? progress = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Copies multiple uploaded files to destination streams created per file.
    /// </summary>
    Task<UITransferResult[]> CopyManyToAsync(UIHandle handle, string[] fileIds, Func<UIUploadFile, Stream> destinationFactory, IProgress<double>? progress = null, CancellationToken cancellationToken = default);
}

/// <summary>
/// Context-bound upload service on <see cref="UIContext.Uploads"/> resolving the active invocation or attached connection automatically
/// while preserving explicit <see cref="UIHandle"/> overloads.
/// </summary>
public interface IUIContextUploadService : IUIUploadService
{
    /// <summary>Gets files selected by the active client for a selection id.</summary>
    Task<UIUploadSelection> GetSelectionAsync(string selectionId, CancellationToken cancellationToken = default);

    /// <summary>Opens an uploaded file of the active client for reading.</summary>
    Task<UIUploadedFile> OpenAsync(string fileId, IProgress<double>? progress = null, CancellationToken cancellationToken = default);

    /// <summary>Opens multiple uploaded files of the active client for reading.</summary>
    Task<UIUploadedFile[]> OpenManyAsync(string[] fileIds, IProgress<double>? progress = null, CancellationToken cancellationToken = default);

    /// <summary>Copies an uploaded file of the active client to a destination stream.</summary>
    Task<UITransferResult> CopyToAsync(string fileId, Stream destination, IProgress<double>? progress = null, CancellationToken cancellationToken = default);

    /// <summary>Copies multiple uploaded files of the active client to destination streams created per file.</summary>
    Task<UITransferResult[]> CopyManyToAsync(string[] fileIds, Func<UIUploadFile, Stream> destinationFactory, IProgress<double>? progress = null, CancellationToken cancellationToken = default);

    /// <summary>Opens the first uploaded file of <paramref name="selectionId"/> for the active connection, or <see langword="null"/> when none is selected.</summary>
    Task<UIUploadedFile?> OpenFirstAsync(string? selectionId, IProgress<double>? progress = null, CancellationToken cancellationToken = default);

    /// <summary>Opens the first uploaded file of <paramref name="selectionId"/> for <paramref name="handle"/>, or <see langword="null"/> when none is selected.</summary>
    Task<UIUploadedFile?> OpenFirstAsync(UIHandle handle, string? selectionId, IProgress<double>? progress = null, CancellationToken cancellationToken = default);

    /// <summary>Reads the first uploaded file of <paramref name="selectionId"/> into memory up to <paramref name="maxBytes"/> for the active connection, or <see langword="null"/> when none is selected.</summary>
    Task<UIUploadedBytes?> ReadBytesAsync(string? selectionId, long maxBytes, IProgress<double>? progress = null, CancellationToken cancellationToken = default);

    /// <summary>Reads the first uploaded file of <paramref name="selectionId"/> into memory up to <paramref name="maxBytes"/> for <paramref name="handle"/>, or <see langword="null"/> when none is selected.</summary>
    Task<UIUploadedBytes?> ReadBytesAsync(UIHandle handle, string? selectionId, long maxBytes, IProgress<double>? progress = null, CancellationToken cancellationToken = default);
}
