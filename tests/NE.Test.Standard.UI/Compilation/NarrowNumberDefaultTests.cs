using NE.Standard.UI.Abstractions.Binding.Properties;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Infrastructure;
using NE.Standard.UI.Components.Foundation;
using NE.Standard.UI.Primitives.Annotations;
using Xunit;

namespace NE.Test.Standard.UI.Compilation;

/// <summary>A default of a number type with no literal suffix registers as that type, not as the int its bare literal would box.</summary>
public sealed class NarrowNumberDefaultTests
{
    [Fact]
    public void ANarrowNumberDefaultRegistersAsItsOwnType()
    {
        UIPropertyRegister.EnsureRegistered(typeof(UITestNarrowDefaultsComponent));

        Assert.Equal((byte)1, Default(nameof(UITestNarrowDefaultsComponent.Tiny)));
        Assert.Equal((sbyte)-2, Default(nameof(UITestNarrowDefaultsComponent.Signed)));
        Assert.Equal((short)3, Default(nameof(UITestNarrowDefaultsComponent.Small)));
        Assert.Equal((ushort)4, Default(nameof(UITestNarrowDefaultsComponent.Unsigned)));
    }

    private static object? Default(string propertyName)
        => UIPropertyRegister.GetRequired(UITestNarrowDefaultsComponent.ComponentTypeKey, new UIProperty(propertyName)).DefaultValue;
}

internal abstract partial class UITestNarrowDefaultsComponent<T>(string? id = null) : VisualComponentBase<T>(id)
    where T : UITestNarrowDefaultsComponent<T>, IUIComponentDefinition
{
    [UIComponentProperty(DefaultValue = (byte)1)]
    public byte? Tiny { get; set; }

    [UIComponentProperty(DefaultValue = (sbyte)-2)]
    public sbyte Signed { get; set; }

    [UIComponentProperty(DefaultValue = (short)3)]
    public short? Small { get; set; }

    [UIComponentProperty(DefaultValue = (ushort)4)]
    public ushort Unsigned { get; set; }
}

internal sealed class UITestNarrowDefaultsComponent(string? id = null) : UITestNarrowDefaultsComponent<UITestNarrowDefaultsComponent>(id), IUIComponentDefinition
{
    public static string ComponentTypeKey => "test.narrow.defaults";
}
