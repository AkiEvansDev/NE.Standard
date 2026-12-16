using System;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using NE.Standard.UI.Primitives.Constants;
using NE.Standard.UI.Web.Abstractions.Assets;
using NE.Standard.UI.Web.Abstractions.Theming;
using NE.Standard.UI.Web.Startup;
using Xunit;

namespace NE.Test.Standard.UI.Web.Styles;

/// <summary>
/// A framework glyph an application draws with its own pack's icon (<c>MapUIGlyph</c>): only a <see cref="UIGlyphs"/> name, only onto a
/// pack's glyph, and drawn by a stylesheet after the core's that restates the glyph's class with the pack's declarations — the class a
/// standard action's entry and button wear on the first paint, and a patch writes too (<c>icon-value-corpus.json</c>).
/// </summary>
public sealed class GlyphMapTests
{
    private const string Target = "test-copy-outlined";

    [Fact]
    public void AMappedGlyphsClassIsRestatedWithThePacksDeclarationsAfterTheCoresStylesheet()
    {
        ServiceCollection services = new();
        _ = services.AddSingleton<IWebIconPack>(new SkippedPack());
        _ = services.AddSingleton<IWebIconPack>(new TestPack());
        _ = services.MapUIGlyph(UIGlyphs.Copy, Target);
        _ = services.MapUIGlyph(UIGlyphs.Delete, " test-delete ");

        WebAssetDescriptor map = MapAsset(services);

        Assert.Equal(UIWebAssetKind.Css, map.Kind);
        Assert.True(map.Order > 0, "The map restates the core's rule at its specificity, so it loads after ui.css.");
        Assert.Contains(".ui-icon-glyph--ne-copy { --ui-icon-glyph: \"test_copy_outlined\"; }", map.Content, StringComparison.Ordinal);
        Assert.Contains(".ui-icon-glyph--ne-delete { --ui-icon-glyph: \"test_delete\"; }", map.Content, StringComparison.Ordinal);
    }

    [Fact]
    public void ATargetNoRegisteredPackDrawsFailsTheStartupNamingIt()
    {
        ServiceCollection services = new();
        _ = services.AddSingleton<IWebIconPack>(new TestPack());
        _ = services.MapUIGlyph(UIGlyphs.Copy, "ms-content-copy");

        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => MapAsset(services));

        Assert.Contains("'ms-content-copy'", error.Message, StringComparison.Ordinal);
        Assert.Contains($"'{UIGlyphs.Copy}'", error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("ms-content-copy")]
    [InlineData("ne-no-such-glyph")]
    [InlineData(UIGlyphs.Prefix)]
    public void OnlyAFrameworkGlyphIsMapped(string glyph)
    {
        ServiceCollection services = new();

        ArgumentException error = Assert.Throws<ArgumentException>(() => services.MapUIGlyph(glyph, Target));

        Assert.Equal("glyph", error.ParamName);
    }

    [Theory]
    [InlineData(UIGlyphs.Edit)]
    [InlineData("NE_Copy")]
    [InlineData("/icons/copy.svg")]
    [InlineData("mask:https://example.com/copy.svg")]
    [InlineData("—")]
    public void AGlyphIsMappedOnlyOntoAPacksGlyph(string icon)
    {
        ServiceCollection services = new();

        ArgumentException error = Assert.Throws<ArgumentException>(() => services.MapUIGlyph(UIGlyphs.Copy, icon));

        Assert.Equal("icon", error.ParamName);
    }

    [Fact]
    public void AGlyphIsDrawnOneWay()
    {
        ServiceCollection services = new();
        _ = services.MapUIGlyph(UIGlyphs.Copy, Target);
        _ = services.MapUIGlyph(UIGlyphs.Copy, Target);

        _ = Assert.Throws<InvalidOperationException>(() => services.MapUIGlyph(UIGlyphs.Copy, "test-copy"));
        _ = Assert.Single(services, static service => service.ServiceType == typeof(WebAssetDescriptor));
    }

    [Fact]
    public async Task AStandardActionsEntryAndButtonWearTheClassTheMapRestates()
    {
        var html = await RenderedView.RenderAsync<ActionsView>();
        var button = html.IndexOf("data-ui-name=\"copy-button\"", StringComparison.Ordinal);
        var glyphClass = WebIconClassName.FromIconName(UIGlyphs.Copy);

        Assert.True(button > 0);
        Assert.Contains(glyphClass, html[..button], StringComparison.Ordinal);
        Assert.Contains(glyphClass, html[button..], StringComparison.Ordinal);
    }

    private static WebAssetDescriptor MapAsset(ServiceCollection services)
    {
        using ServiceProvider provider = services.BuildServiceProvider();

        return Assert.Single(provider.GetServices<WebAssetDescriptor>(), static asset => asset.Key == "ui-glyph-map.css");
    }

    /// <summary>A pack drawing every <c>test-</c> name by its ligature alone.</summary>
    private sealed class TestPack : IWebIconPack
    {
        public bool TryWriteDeclarations(string icon, StringBuilder css)
        {
            if (!icon.StartsWith("test-", StringComparison.Ordinal))
                return false;

            _ = css.Append("--ui-icon-glyph: \"").Append(icon.Replace('-', '_')).Append("\"; ");
            return true;
        }
    }

    /// <summary>A pack that draws nothing, asked first: the map moves on to the next.</summary>
    private sealed class SkippedPack : IWebIconPack
    {
        public bool TryWriteDeclarations(string icon, StringBuilder css)
            => false;
    }

    internal sealed class ActionsView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.render-glyph-map";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new MenuComponent("actions").AddItems([UIStandardAction.Copy.ToMenuItem("copy")]))
                .AddChild(new ButtonComponent("copy-button").SetIcon(UIStandardAction.Copy.Icon));
    }
}
