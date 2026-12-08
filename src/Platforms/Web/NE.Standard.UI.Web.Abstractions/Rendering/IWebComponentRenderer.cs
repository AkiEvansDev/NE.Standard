using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Compiled.Views;

namespace NE.Standard.UI.Web.Abstractions.Rendering;

public interface IWebComponentRenderer
{
    string ComponentTypeKey { get; }

    void Render(WebRenderContext context);

    /// <summary>Reports how far this component's interactive chrome protrudes past its layout box when unframed.</summary>
    WebClipReach GetClipReach(CompiledView view, UIComponentId componentId)
        => WebClipReach.None;
}
