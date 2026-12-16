using System;
using System.Threading.Tasks;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>An author's separator is one CSS string whatever it holds: a line break or a quote cannot end it early.</summary>
public sealed class BreadcrumbsSeparatorRenderTests
{
    private const string Separator = "x\"\\\n;background:url(//evil/p.png);--a:\r\f\t\0\u007f";

    [Fact]
    public async Task ASeparatorStaysOneCssString()
    {
        var nav = RenderedView.FirstTag(RenderedView.From(await RenderedView.RenderAsync<SeparatorView>(), "ui-breadcrumbs"));

        Assert.Contains("--ui-breadcrumbs-separator: &quot;x\\&quot;\\\\\\a ;background:url(//evil/p.png);--a:\\d \\c \\9 \\0 \\7f &quot;", nav, StringComparison.Ordinal);

        Assert.DoesNotContain(nav, static c => char.IsControl(c));
    }

    internal sealed class SeparatorView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.breadcrumbs.separator";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent().AddChild(new BreadcrumbsComponent().SetSeparator(Separator));
    }
}
