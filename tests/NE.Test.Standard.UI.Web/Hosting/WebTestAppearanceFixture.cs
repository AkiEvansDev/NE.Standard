using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Application;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Startup;
using NE.Standard.UI.Web.Startup;

namespace NE.Test.Standard.UI.Web.Hosting;

/// <summary>A colour and an appearance, each bound so a parity test can drive them through the real renderers.</summary>
internal sealed partial class WebTestAppearanceController : UIControllerBase
{
    [RecursiveMember]
    public partial UIThemeColor Color { get; set; } = UIThemeColor.FromStyle(UIColorStyle.Primary);

    [RecursiveMember]
    public partial UITextAppearance Appearance { get; set; } = UITextAppearance.Body;
}

internal sealed class WebTestAppearanceView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.appearance";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new TextComponent("color-target").BindIconColor(nameof(WebTestAppearanceController.Color)))
            .AddChild(new TextComponent("appearance-target").BindTitleType(nameof(WebTestAppearanceController.Appearance)));
}

internal sealed class WebTestAppearanceUIStartup : UIStartupBase
{
    protected override void ConfigureApplication(UIApplicationBuilder application)
        => application.Route<WebTestAppearanceView, WebTestAppearanceController>("/appearance");
}

internal sealed class WebTestAppearanceWebStartup : WebStartupBase<WebTestAppearanceUIStartup>;
