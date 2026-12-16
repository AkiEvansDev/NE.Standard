using System;
using System.Threading.Tasks;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>A clickable surface asked to answer the pointer quietly wears the class the stylesheet halves its wash on; no other does.</summary>
public sealed class SurfaceQuietHoverRenderTests
{
    private const string QuietHover = "ui-surface--quiet-hover";

    [Fact]
    public async Task AQuietSurfaceWearsTheClass()
        => Assert.Contains(QuietHover, await TagAsync("quiet"), StringComparison.Ordinal);

    [Fact]
    public async Task ASurfaceLeftAsItIsDoesNot()
        => Assert.DoesNotContain(QuietHover, await TagAsync("plain"), StringComparison.Ordinal);

    private static async Task<string> TagAsync(string name)
        => RenderedView.NamedTag(await RenderedView.RenderAsync<QuietView>().ConfigureAwait(true), name);

    internal sealed class QuietView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.surface-quiet-hover";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new SurfaceComponent("quiet").SetClickable(true).SetQuietHover(true))
                .AddChild(new SurfaceComponent("plain").SetClickable(true));
    }
}
