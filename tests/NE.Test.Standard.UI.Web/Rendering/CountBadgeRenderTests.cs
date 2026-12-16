using System;
using System.IO;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Web.Abstractions.Rendering;
using NE.Standard.UI.Web.Abstractions.Theming;
using NE.Standard.UI.Web.Html;
using NE.Standard.UI.Web.Renderers.Foundation;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>A bare count badge wears the framework badge's box and look, the package's own marks, and its figure in the text part.</summary>
public sealed class CountBadgeRenderTests
{
    private static readonly string Primary = WebClassNames.BadgeVariant(UIBadgeVariant.Primary);

    [Fact]
    public void ACountBadgeIsTheBadgesBoxWithItsFigure()
    {
        var html = Render(parent => BadgeRenderer.RenderCountBadge(parent, UIBadgeVariant.Primary, "3", badge => badge.Class("grid-filters-count")));

        Assert.Equal($"<div><span class=\"ui-badge {Primary} grid-filters-count\" {WebAttributes.BadgeTitle}=\"compact\"><span class=\"ui-badge__title\">3</span></span></div>", html);
    }

    [Fact]
    public void ACountBadgeTakesAFillAndWritesNoneForTheFilledDefault()
    {
        var outlined = Render(parent => BadgeRenderer.RenderCountBadge(parent, UIBadgeVariant.Surface, "3", fill: UIBadgeFill.Outline));
        var filled = Render(parent => BadgeRenderer.RenderCountBadge(parent, UIBadgeVariant.Surface, "3", fill: UIBadgeFill.Filled));

        Assert.Contains($"class=\"ui-badge {WebClassNames.BadgeVariant(UIBadgeVariant.Surface)} {WebClassNames.BadgeFill(UIBadgeFill.Outline)}\"", outlined, StringComparison.Ordinal);
        Assert.DoesNotContain("ui-badge-fill--", filled, StringComparison.Ordinal);
    }

    [Fact]
    public void ACountBadgeWithNoFigureYetLeavesItsTextEmpty()
    {
        var html = Render(parent => BadgeRenderer.RenderCountBadge(parent, UIBadgeVariant.Primary, configure: badge => badge.Attribute("hidden")));

        Assert.Equal($"<div><span class=\"ui-badge {Primary}\" hidden><span class=\"ui-badge__title\"></span></span></div>", html);
    }

    private static string Render(Action<HtmlElementBuilder> render)
    {
        HtmlElementBuilder parent = new("div");

        render(parent);

        using StringWriter writer = new();

        parent.WriteTo(writer);

        return writer.ToString();
    }
}
