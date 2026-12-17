using System;
using System.Threading;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Binding;
using NE.Standard.UI.Abstractions.Data;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Data;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Web.Abstractions.Rendering;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// Verifies <see cref="ContainerComponent{T}.WrapEnds"/>, <see cref="StackPanelComponent{T}.ControlOnTextLine"/>, and
/// <see cref="CardComponent"/> header wrapping attribute emission across compact and wide header actions.
/// </summary>
public sealed partial class EndsWrapRenderTests
{
    [Fact]
    public async Task WrapEndsControlOnTextLineAndCardHeaderWrapRenderExpectedHooks()
    {
        var html = await RenderedView.RenderAsync<EndsWrapRenderView, EndsWrapRenderController>().ConfigureAwait(true);

        var endsWrap = RenderedView.NamedTag(html, "ends-wrap");
        Assert.Contains(WebAttributes.EndsWrap, endsWrap, StringComparison.Ordinal);

        var lineStack = RenderedView.NamedTag(html, "line-stack");
        Assert.Contains("ui-stack-panel--on-line-title", lineStack, StringComparison.Ordinal);
        Assert.Contains($"{WebAttributes.TierLayout}=\"ui-stack-panel--on-line-title ui-stack-panel--on-line-title ui-stack-panel--on-line-display ui-stack-panel--on-line-display ui-stack-panel--on-line-display\"", lineStack, StringComparison.Ordinal);

        Assert.Contains($"class=\"ui-card__header ui-card__header--content ui-card__header--action\" {WebAttributes.EndsWrap}", CardHeader(html, "card-worded"), StringComparison.Ordinal);
        Assert.Contains($"class=\"ui-card__header ui-card__header--content ui-card__header--action\" {WebAttributes.EndsWrap}", CardHeader(html, "card-nested-row"), StringComparison.Ordinal);
        Assert.Contains($"class=\"ui-card__header ui-card__header--content ui-card__header--action\" {WebAttributes.EndsWrap}", CardHeader(html, "card-pager"), StringComparison.Ordinal);
        Assert.Contains($"class=\"ui-card__header ui-card__header--content ui-card__header--action\" {WebAttributes.EndsWrap}", CardHeader(html, "card-icons"), StringComparison.Ordinal);
        Assert.Contains($"class=\"ui-card__header ui-card__header--content ui-card__header--action\" {WebAttributes.EndsWrap}", CardHeader(html, "card-switch"), StringComparison.Ordinal);
        Assert.DoesNotContain(WebAttributes.EndsWrap, CardHeader(html, "card-action-only"), StringComparison.Ordinal);
    }

    private static string CardHeader(string html, string cardName)
    {
        var start = html.IndexOf($"data-ui-name=\"{cardName}\"", StringComparison.Ordinal);
        Assert.True(start >= 0, $"Card '{cardName}' not found.");

        var headerStart = html.IndexOf("<div class=\"ui-card__header", start, StringComparison.Ordinal);
        Assert.True(headerStart >= 0, $"Header for card '{cardName}' not found.");

        var headerLength = html.AsSpan(headerStart).IndexOf('>');
        Assert.True(headerLength >= 0, $"Header tag for card '{cardName}' was not closed.");

        return html.Substring(headerStart, headerLength + 1);
    }

    internal sealed class EndsWrapRenderView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.ends-wrap-render";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new ContainerComponent("ends-wrap")
                    .SetWrapEnds(true)
                    .AddChild(new TextComponent().SetTitle("Start"))
                    .AddChild(new ButtonComponent().SetTitle("Create"))
                )
                .AddChild(new StackPanelComponent("line-stack")
                    .SetOrientation(UIOrientation.Horizontal)
                    .SetControlOnTextLine(UIResponsive<UITextType>.Create(UITextType.Title, md: UITextType.Display))
                    .AddChild(new ButtonComponent().SetTitle("New"))
                )
                .AddChild(new CardComponent("card-worded")
                    .ConfigureDefaultHeader(header => header.SetTitle("Logs"))
                    .SetHeaderAction(new ButtonComponent().SetTitle("Export"))
                    .SetContent(new TextComponent().SetTitle("Body"))
                )
                .AddChild(new CardComponent("card-nested-row")
                    .ConfigureDefaultHeader(header => header.SetTitle("Telemetry"))
                    .SetHeaderAction(new StackPanelComponent()
                        .SetOrientation(UIOrientation.Horizontal)
                        .AddChild(new ButtonGroupComponent())
                    )
                    .SetContent(new TextComponent().SetTitle("Body"))
                )
                .AddChild(new CardComponent("card-pager")
                    .ConfigureDefaultHeader(header => header.SetTitle("Fleet"))
                    .SetHeaderAction(new PagerComponent().SetTarget("fleet-items"))
                    .SetContent(new ItemsViewComponent("fleet-items")
                        .BindSource(nameof(EndsWrapRenderController.Rows))
                        .SetWindowSize(20)
                        .SetPaging(true)
                        .SetTemplate(new TextComponent().BindTitle(nameof(FleetRow.Id), UIBindingScope.Relative))
                    )
                )
                .AddChild(new CardComponent("card-icons")
                    .ConfigureDefaultHeader(header => header.SetTitle("Profile"))
                    .SetHeaderAction(new ButtonComponent().SetVariant(UIButtonVariant.Ghost).SetIcon("ms-edit").SetTooltip("Edit"))
                    .SetContent(new TextComponent().SetTitle("Body"))
                )
                .AddChild(new CardComponent("card-switch")
                    .ConfigureDefaultHeader(header => header.SetTitle("Alerts"))
                    .SetHeaderAction(new SwitchComponent().SetTitle("Enabled"))
                    .SetContent(new TextComponent().SetTitle("Body"))
                )
                .AddChild(new CardComponent("card-action-only")
                    .SetHeaderAction(new ButtonComponent().SetTitle("Run"))
                    .SetContent(new TextComponent().SetTitle("Body"))
                );
    }

    internal sealed partial class FleetRow(string id) : RecursiveObservable, IBindableItem
    {
        [RecursiveMember(false)]
        public string Id { get; } = id;
    }

    internal sealed class FleetSource : UIItemSourceBase<FleetRow>
    {
        protected override Task<UIItemWindow<FleetRow>> GetWindowAsync(UIItemWindowRequest request, CancellationToken cancellationToken)
            => Task.FromResult(new UIItemWindow<FleetRow>([]));
    }

    internal sealed partial class EndsWrapRenderController : UIControllerBase
    {
        [RecursiveMember(false)]
        public FleetSource Rows { get; } = new();
    }
}
