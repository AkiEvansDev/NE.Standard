using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// A closed list kept as a <c>static readonly</c> list draws in every select, multi-select, radio group and menu given it, page after
/// page: a static list stays on the component, so nothing takes its items over as a controller's collection would.
/// </summary>
public sealed class SharedOptionsRenderTests
{
    [Fact]
    public async Task OneStaticListDrawsInEveryInputGivenItOnEveryPage()
    {
        for (var page = 0; page < 2; page++)
        {
            var html = await RenderedView.RenderAsync<SharedOptionsView>();

            foreach (var input in new[] { "ui-select", "ui-multi-select", "ui-radio-group" })
            {
                var part = RenderedView.From(html, input);

                Assert.Contains("Low", part, StringComparison.Ordinal);
                Assert.Contains("High", part, StringComparison.Ordinal);
            }

            // Both menus draw the list's entries.
            Assert.Equal(2, html.Split(">Archive<").Length - 1);
        }
    }

    internal sealed class SharedOptionsView : UIViewBase, IUIViewDefinition
    {
        private static readonly IReadOnlyList<OptionItem> Tiers =
        [
            new OptionItem { Id = "low", Title = "Low" },
            new OptionItem { Id = "high", Title = "High" }
        ];

        private static readonly IReadOnlyList<MenuItem> Folders =
        [
            new MenuItem { Id = "inbox", Title = "Inbox" },
            new MenuItem { Id = "archive", Title = "Archive" }
        ];

        public static string ViewKey => "test.shared-options-render";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new SelectComponent().SetOptions(Tiers))
                .AddChild(new MultiSelectComponent().SetOptions(Tiers))
                .AddChild(new RadioGroupComponent().SetOptions(Tiers))
                .AddChild(new MenuComponent().SetItems(Folders))
                .AddChild(new MenuComponent().SetItems(Folders));
    }
}
