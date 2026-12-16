using System;
using System.IO;

namespace NE.Test.Standard.UI.Shared;

/// <summary>
/// A folder of a test's own under the system's temp folder, named by <c>prefix</c> and a fresh id and not created until something
/// writes it; deleted on dispose as far as the system lets it, since a file still held open is no reason to fail the test.
/// </summary>
internal sealed class TempDirectory(string prefix) : IDisposable
{
    public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"{prefix}.{Guid.NewGuid():N}");

    public void Dispose()
    {
        try
        {
            Directory.Delete(Path, recursive: true);
        }
        catch (DirectoryNotFoundException)
        {
        }
        catch (IOException)
        {
        }
    }
}
