using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Web.Abstractions.Rendering;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// A view as deep as the compiler admits renders on a thread with the smallest stack a host gives one (1 MB, a Windows thread's), so
/// the depth limit stops a view before the render's walk of it could overflow the stack and take the process down.
/// </summary>
public sealed class RenderDepthLimitTests
{
    private const int StackSize = 1024 * 1024;

    [Fact]
    public async Task AViewAtTheDepthLimitRendersOnAOneMegabyteStack()
    {
        using ServiceProvider provider = RenderedView.CreateProvider<RenderedViewWebStartup<DeepView, RenderedViewController>, RenderedViewUIStartup<DeepView, RenderedViewController>>();
        UIViewResolution resolution = await RenderedView.ResolveAsync(provider).ConfigureAwait(true);
        IWebViewRenderer renderer = provider.GetRequiredService<IWebViewRenderer>();
        string? html = null;
        Exception? failure = null;

        Thread thread = new(() =>
        {
            try
            {
                using StringWriter writer = new();

                renderer.Render(resolution, null).Content.WriteTo(writer);
                html = writer.ToString();
            }
            catch (InvalidOperationException exception)
            {
                failure = exception;
            }
        }, StackSize);

        thread.Start();
        thread.Join();

        Assert.Null(failure);
        Assert.Contains("data-ui-name=\"bottom\"", html, StringComparison.Ordinal);
    }

    /// <summary>A chain of panels and grids as deep as a view may nest, a text at its bottom.</summary>
    private sealed class DeepView : UIViewBase, IUIViewDefinition
    {
        public const int Depth = 256;

        public static string ViewKey => "test.deep";

        protected override IVisualComponent CreateContent()
        {
            IVisualComponent inner = new TextComponent("bottom").SetTitle("Bottom");

            for (var level = 1; level < Depth; level++)
                inner = level % 2 == 0 ? new StackPanelComponent().AddChild(inner) : new ContainerComponent().AddChild(inner);

            return inner;
        }
    }
}
