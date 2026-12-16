using System;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using NE.Standard.UI.Application;
using Xunit;

namespace NE.Test.Standard.UI.Hosting;

/// <summary>Covers the seam a platform builds on: what it reaches in the core is public, so a second platform needs no grant.</summary>
public sealed class UIPlatformSeamTests
{
    /// <summary>
    /// The core's internals are seen by its own tests, the presets' (whose alignment the compiler decides) and its benchmarks — never
    /// by a platform, the test package (a platform with no wire) included.
    /// </summary>
    [Fact]
    public void CoreGrantsItsInternalsToNoPlatform()
    {
        var granted = typeof(UIApplication).Assembly
            .GetCustomAttributes<InternalsVisibleToAttribute>()
            .Select(static attribute => attribute.AssemblyName)
            .Order(StringComparer.Ordinal)
            .ToArray();

        Assert.Equal(["NE.Benchmarks.Standard.UI", "NE.Test.Standard.UI", "NE.Test.Standard.UI.Extensions"], granted);
    }
}
