using System.Globalization;

namespace NE.Standard.UI.Web.Abstractions.Rendering;

/// <summary>Caches invariant decimal strings for small non-negative component, binding, and parameter-count integers emitted during HTML rendering.</summary>
public static class WebIntStrings
{
    private const int CachedCount = 512;
    private static readonly string[] Cached = CreateCached();

    /// <summary>Returns the invariant decimal representation of <paramref name="value"/>, reusing a cached string for small non-negative integers.</summary>
    public static string Format(int value)
        => (uint)value < CachedCount
            ? Cached[value]
            : value.ToString(CultureInfo.InvariantCulture);

    private static string[] CreateCached()
    {
        var values = new string[CachedCount];

        for (var i = 0; i < values.Length; i++)
            values[i] = i.ToString(CultureInfo.InvariantCulture);

        return values;
    }
}
