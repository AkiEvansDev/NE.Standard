using System;
using NE.Standard.UI.Abstractions.Effects;
using NE.Standard.UI.Abstractions.Navigation;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Compilation;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Primitives.Constants;
using NE.Test.Standard.UI.Hosting;
using Xunit;

namespace NE.Test.Standard.UI.Commands;

/// <summary>
/// An address an effect goes to is read as the route registry reads a route, so the constant a route was registered under leads there;
/// a language an interaction switches to must be one the application translates into.
/// </summary>
public sealed class UIEffectAddressTests
{
    [Fact]
    public void ABareRouteGainsItsLeadingSlash()
    {
        Assert.Equal("/settings", new NavigateEffect("settings").Request.Route);
        Assert.Equal("/settings?tab=2", new NavigateEffect(new UINavigationRequest { Route = "settings?tab=2" }).Request.Route);
        Assert.Equal("/notes", new NavigateBackEffect("notes").Fallback);
        Assert.Equal("/notes", new ConfirmLeaveEffect("notes").Target);
        Assert.Equal("/chat/4", new ShowSystemNotificationEffect("New message") { Address = "chat/4" }.Address);
    }

    [Theory]
    [InlineData(" settings ", "/settings")]
    [InlineData(" /settings ", "/settings")]
    public void TheSpaceAroundAnAddressGoes(string route, string expected)
        => Assert.Equal(expected, new NavigateEffect(route).Request.Route);

    /// <summary>A query or a fragment alone names no page: the page would go nowhere and say so only in its console.</summary>
    [Fact]
    public void AQueryOrAFragmentAloneIsRefusedNamingTheEffectThatDoesIt()
    {
        ArgumentException query = Assert.Throws<ArgumentException>(() => new NavigateEffect("?page=2"));
        ArgumentException fragment = Assert.Throws<ArgumentException>(() => new NavigateBackEffect("#top"));

        Assert.Contains(nameof(ReplaceAddressEffect), query.Message, StringComparison.Ordinal);
        Assert.Contains(nameof(ScrollToEffect), fragment.Message, StringComparison.Ordinal);
        _ = Assert.Throws<ArgumentException>(() => new ConfirmLeaveEffect("?tab=2"));
        _ = Assert.Throws<ArgumentException>(() => new ShowSystemNotificationEffect("New message") { Address = "#chat" });
    }

    [Fact]
    public void AnAddressWithASlashOrASchemeIsLeftAsWritten()
    {
        UINavigationRequest request = new() { Route = "/settings" };

        Assert.Same(request, new NavigateEffect(request).Request);
        Assert.Equal("https://example.com/a", new NavigateEffect("https://example.com/a").Request.Route);
        Assert.Equal("//example.com", new NavigateEffect("//example.com").Request.Route);
    }

    [Fact]
    public void AnInteractionSwitchingToALanguageTheApplicationLacksFailsTheBuild()
    {
        InvalidOperationException refused = Assert.Throws<InvalidOperationException>(() => UITestHostFactory.Create(
            configureApplication: application => application.Route<UITestUnknownLanguageView>("/unknown-language")
        ));

        Assert.Contains("'xx'", refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void PressedRowEffectsOutsideItemTemplatesFailCompilation()
    {
        _ = Assert.Throws<InvalidOperationException>(() => UIViewCompiler.Compile(new UITestEffectCompileView(
            new ContainerComponent()
                .AddChild(new TextInputComponent("editor"))
                .AddChild(new ButtonComponent("insert-key").InteractOn(EventNames.Click, InsertTextEffect.CurrentItemKey("editor")))
        )));

        _ = Assert.Throws<InvalidOperationException>(() => UIViewCompiler.Compile(new UITestEffectCompileView(
            new ContainerComponent()
                .AddChild(new TextInputComponent("editor"))
                .AddChild(new ButtonComponent("insert-val").InteractOn(EventNames.Click, InsertTextEffect.CurrentItemValue("editor")))
        )));

        _ = Assert.Throws<InvalidOperationException>(() => UIViewCompiler.Compile(new UITestEffectCompileView(
            new ContainerComponent()
                .AddChild(new ImageComponent("top-pic").SetSource("/img/a.png"))
                .AddChild(new ButtonComponent("zoom").InteractOn(EventNames.Click, ShowImageEffect.AmongRows("top-pic")))
        )));
    }
}

internal sealed class UITestEffectCompileView(IVisualComponent content) : UIViewBase
{
    protected override IVisualComponent CreateContent()
        => content;
}

internal sealed class UITestUnknownLanguageView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.unknown-language";

    protected override IVisualComponent CreateContent()
        => new ButtonComponent().InteractOn(EventNames.Click, new SetLanguageEffect("xx"));
}
