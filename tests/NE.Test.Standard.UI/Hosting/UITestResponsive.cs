using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;

namespace NE.Test.Standard.UI.Hosting;

/// <summary>Declares a plain <c>double</c> against a <c>UIResponsive&lt;double&gt;</c> component property.</summary>
internal sealed partial class UITestResponsiveController : UIControllerBase
{
    public UITestResponsiveController() { }

    [RecursiveMember]
    public partial double Spacing { get; set; } = 4d;
}

internal sealed class UITestResponsiveView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.responsive";

    protected override IVisualComponent CreateContent()
        => new StackPanelComponent()
            .BindSpacing(nameof(UITestResponsiveController.Spacing));
}
