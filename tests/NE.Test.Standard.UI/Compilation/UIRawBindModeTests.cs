using NE.Standard.UI.Abstractions.Binding;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Primitives.Binding;
using Xunit;

namespace NE.Test.Standard.UI.Compilation;

/// <summary>The raw <c>Bind</c> takes the property's own default mode unless one is named, as the generated <c>Bind*</c> does.</summary>
public sealed class UIRawBindModeTests
{
    [Fact]
    public void RawBindOfAnInputValueIsTwoWay()
    {
        TextInputComponent input = new TextInputComponent().Bind(IInputComponent.ValueProperty, "Name");

        Assert.Equal(UIBindingMode.TwoWay, Assert.Single(input.Bindings).Mode);
    }

    [Fact]
    public void RawBindOfADisplayedPropertyIsOneWay()
    {
        TextComponent text = new TextComponent().Bind(TextComponent.TitleProperty, "Name");

        Assert.Equal(UIBindingMode.OneWay, Assert.Single(text.Bindings).Mode);
    }

    [Fact]
    public void RawBindKeepsANamedMode()
    {
        TextInputComponent input = new TextInputComponent().Bind(IInputComponent.ValueProperty, "Name", mode: UIBindingMode.OneWay);

        Assert.Equal(UIBindingMode.OneWay, Assert.Single(input.Bindings).Mode);
    }

    [Fact]
    public void GeneratedBinderAndRawBindAgree()
    {
        UIBinding generated = Assert.Single(new TextInputComponent().BindValue("Name").Bindings);
        UIBinding raw = Assert.Single(new TextInputComponent().Bind(IInputComponent.ValueProperty, "Name").Bindings);

        Assert.Equal(generated.Mode, raw.Mode);
    }
}
