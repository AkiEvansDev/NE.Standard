using System;
using System.Linq;
using System.Reflection;
using NE.Standard.UI.Application;
using Xunit;

namespace NE.Test.Standard.UI.Hosting;

/// <summary>
/// The builder copies each options object field by field, so a property added to the options and not to its copy is silently
/// dropped — the per-session limits were, until this pinned every copy.
/// </summary>
public sealed class UIApplicationOptionsCloneTests
{
    public static TheoryData<string> CloneMethods()
        => [.. typeof(UIApplicationBuilder).GetMethods(BindingFlags.NonPublic | BindingFlags.Static).Where(static method => method.Name.StartsWith("Clone", StringComparison.Ordinal) && method.Name.EndsWith("Options", StringComparison.Ordinal)).Select(static method => method.Name)];

    [Theory]
    [MemberData(nameof(CloneMethods))]
    public void CloneCarriesEverySettableProperty(string methodName)
    {
        MethodInfo clone = typeof(UIApplicationBuilder).GetMethod(methodName, BindingFlags.NonPublic | BindingFlags.Static)!;
        Type optionsType = clone.ReturnType;
        var source = Activator.CreateInstance(optionsType)!;
        PropertyInfo[] properties = [.. optionsType.GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(static property => property.CanRead && property.CanWrite)];

        foreach (PropertyInfo property in properties)
            property.SetValue(source, OtherThan(property.PropertyType, property.GetValue(source)));

        var copy = clone.Invoke(null, [source])!;

        foreach (PropertyInfo property in properties)
            Assert.True(Equals(property.GetValue(source), property.GetValue(copy)), $"{optionsType.Name}.{property.Name} is not copied by {methodName}.");
    }

    /// <summary>A value of the type that differs from the default the options start with.</summary>
    private static object OtherThan(Type type, object? current)
    {
        Type underlying = Nullable.GetUnderlyingType(type) ?? type;

        return underlying switch
        {
            _ when underlying == typeof(bool) => !(current as bool? ?? false),
            _ when underlying == typeof(int) => (current as int? ?? 0) + 7,
            _ when underlying == typeof(long) => (current as long? ?? 0) + 7,
            _ when underlying == typeof(double) => (current as double? ?? 0) + 7,
            _ when underlying == typeof(string) => $"{current}-changed",
            _ when underlying == typeof(TimeSpan) => (current as TimeSpan? ?? TimeSpan.Zero) + TimeSpan.FromSeconds(7),
            _ when underlying.IsEnum => NextEnumValue(underlying, current),
            _ => throw new NotSupportedException($"No test value for a {type.Name} option; teach {nameof(OtherThan)} one.")
        };
    }

    private static object NextEnumValue(Type enumType, object? current)
    {
        Array values = Enum.GetValues(enumType);

        foreach (var value in values)
        {
            if (!Equals(value, current))
                return value!;
        }

        return values.GetValue(0)!;
    }
}
