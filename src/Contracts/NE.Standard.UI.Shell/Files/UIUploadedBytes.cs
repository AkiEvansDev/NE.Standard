namespace NE.Standard.UI.Shell.Files;

/// <summary>
/// Represents an uploaded file read whole into memory alongside its metadata.
/// </summary>
public sealed class UIUploadedBytes
{
    /// <summary>
    /// Gets the uploaded file metadata.
    /// </summary>
    public required UIUploadFile Metadata { get; init; }

    /// <summary>
    /// Gets the uploaded file content bytes.
    /// </summary>
    public required byte[] Content { get; init; }
}
