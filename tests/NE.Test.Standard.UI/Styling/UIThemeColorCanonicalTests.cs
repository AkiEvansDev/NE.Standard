using System.Collections;
using System.Linq;
using System.Reflection;
using NE.Colors;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Abstractions.Styling.Theme;
using Xunit;

namespace NE.Test.Standard.UI.Styling;

/// <summary>What a colour travels as, and the palette a theme starts from.</summary>
public sealed class UIThemeColorCanonicalTests
{
    [Fact]
    public void AnExplicitColourTravelsAsItselfOverItsRole()
    {
        Assert.True(ColorVariant.TryParseHex("#ff0000", out ColorVariant red));

        UIThemeColor color = UIThemeColor.Primary with { Light = red, Dark = red };

        Assert.Equal(red.ToHex(), color.ToCanonical());
    }

    [Fact]
    public void ARoleAloneTravelsAsItsName()
        => Assert.Equal("@Primary", UIThemeColor.Primary.ToCanonical());

    [Fact]
    public void ANewPaletteIsTheStandardDarkOne()
    {
        UIColorPalette created = new();
        UIColorPalette dark = UIThemeDefaults.DarkPalette;

        foreach (PropertyInfo property in typeof(UIColorPalette).GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            var mine = property.GetValue(created);
            var standard = property.GetValue(dark);

            if (mine is IEnumerable sequence and not string)
                Assert.Equal(sequence.Cast<object>(), ((IEnumerable)standard!).Cast<object>());
            else
                Assert.Equal(standard, mine);
        }
    }
}
