using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Web.Abstractions.Rendering;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// A number field's grouping in three states: unset, it carries no flag and its format says; told to group or not, one flag each.
/// </summary>
public sealed class NumberThousandsRenderTests
{
    [Fact]
    public async Task AFieldLeftToItsFormatCarriesNoFlagAndAToldOneCarriesItsOwn()
    {
        List<string> fields = FieldTags(await RenderedView.RenderAsync<NumberFieldsView>());

        Assert.Equal(3, fields.Count);
        Assert.DoesNotContain(WebAttributes.NumberThousands, fields[0], StringComparison.Ordinal);
        Assert.DoesNotContain(WebAttributes.NumberNoThousands, fields[0], StringComparison.Ordinal);
        Assert.Contains(WebAttributes.NumberThousands, fields[1], StringComparison.Ordinal);
        Assert.DoesNotContain(WebAttributes.NumberNoThousands, fields[1], StringComparison.Ordinal);
        Assert.Contains(WebAttributes.NumberNoThousands, fields[2], StringComparison.Ordinal);
    }

    [Fact]
    public void AFieldIsLeftToItsFormatUnlessTold()
        => Assert.Null(new NumberInputComponent().AllowThousandsSeparator);

    /// <summary>The opening tag of every number field's input, in page order.</summary>
    private static List<string> FieldTags(string html)
    {
        List<string> tags = [];

        for (var at = html.IndexOf("ui-number-input__field", StringComparison.Ordinal); at >= 0; at = html.IndexOf("ui-number-input__field", at + 1, StringComparison.Ordinal))
        {
            var start = html.LastIndexOf('<', at, StringComparison.Ordinal);

            tags.Add(html[start..(html.IndexOf('>', at, StringComparison.Ordinal) + 1)]);
        }

        return tags;
    }

    internal sealed class NumberFieldsView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.render-number-thousands";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new NumberInputComponent().SetValue(32768).SetDisplayFormat("N0"))
                .AddChild(new NumberInputComponent().SetValue(2400).SetAllowThousandsSeparator())
                .AddChild(new NumberInputComponent().SetValue(2400).SetDisplayFormat("C").SetAllowThousandsSeparator(false));
    }
}
