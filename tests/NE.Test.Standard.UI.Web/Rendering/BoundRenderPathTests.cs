using System;
using System.Threading.Tasks;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Web.Abstractions.Rendering;
using NE.Standard.UI.Web.Abstractions.Theming;
using NE.Test.Standard.UI.Web.Hosting;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// A bound value reaches the rendered page the same shape it reaches a live update: <c>RecursiveValueCoercion</c>
/// runs on the render path exactly as it does on the update path.
/// </summary>
public sealed class BoundRenderPathTests
{
    [Fact]
    public async Task ABoundTitleContainingMarkupComesOutEncoded()
    {
        var html = await RenderedView.RenderAsync<WebTestRenderView, WebTestRenderController>(WebTestRenderView.Values("<script>alert(1)</script>", UIVisibility.Visible));

        Assert.DoesNotContain("<script>", html, StringComparison.Ordinal);
        Assert.Contains("&lt;script&gt;", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task APlainVisibilityValueIsWrappedIntoItsResponsiveEnvelopeOnRender()
    {
        var html = await RenderedView.RenderAsync<WebTestRenderView, WebTestRenderController>(WebTestRenderView.Values("Title", UIVisibility.Hidden));

        Assert.Contains($"{WebAttributes.Visibility}=\"{WebClassNames.Visibility(UIVisibility.Hidden)}\"", html, StringComparison.Ordinal);
    }
}
