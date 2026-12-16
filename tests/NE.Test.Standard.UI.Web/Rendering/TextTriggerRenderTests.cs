using System;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Items;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Web.Abstractions.Rendering;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// Inline text triggers and table multi-selection checkboxes emit their client hooks on the first paint.
/// </summary>
public sealed class TextTriggerRenderTests
{
    [Fact]
    public async Task ATextFieldAndATextAreaWithTriggersEmitTriggerAttributesOnTheirRoot()
    {
        var html = await RenderedView.RenderAsync<TriggerAndSelectionView>();
        var inputRoot = RenderedView.FirstTag(RenderedView.From(html, "ui-text-input"));
        var areaRoot = RenderedView.FirstTag(RenderedView.From(html, "ui-text-area"));

        Assert.Contains(WebAttributes.Triggers, inputRoot, StringComparison.Ordinal);
        Assert.Contains(WebAttributes.TriggerItems, inputRoot, StringComparison.Ordinal);
        Assert.Contains(WebAttributes.TriggerSearch, inputRoot, StringComparison.Ordinal);
        Assert.Contains(WebAttributes.TriggerClick, inputRoot, StringComparison.Ordinal);
        Assert.DoesNotContain(WebAttributes.TriggerSearch, areaRoot, StringComparison.Ordinal);

        Assert.Contains(WebAttributes.Triggers, areaRoot, StringComparison.Ordinal);
        Assert.Contains(WebAttributes.TriggerClick, areaRoot, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ATableWithManySelectionRendersSelectAllHeaderAndRowCheckboxes()
    {
        var html = await RenderedView.RenderAsync<TriggerAndSelectionView>();
        var table = RenderedView.From(html, "ui-table");

        Assert.Contains($"{WebAttributes.TableColumnKey}=\"{TableComponent.SelectionColumnKey}\"", table, StringComparison.Ordinal);
        Assert.Contains(WebAttributes.TableSelectAll, table, StringComparison.Ordinal);
        Assert.Contains(WebAttributes.NoRowSelect, table, StringComparison.Ordinal);
        Assert.Contains("ui-table__cell--select", table, StringComparison.Ordinal);
    }

    internal sealed class TriggerAndSelectionView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.render-text-triggers-and-selection";

        protected override IVisualComponent CreateContent()
        {
            UITextTrigger mentions = new("@");

            return new StackPanelComponent()
                .AddChild(new TextInputComponent("chat-input")
                    .SetTriggers(mentions)
                    .SetTriggerItems(new UITextTriggerItem("doc-1", "Spec.pdf"))
                    .OnTriggerSearch(nameof(RenderedViewController.Act))
                    .OnTriggerSelect(nameof(RenderedViewController.Act))
                    .OnTriggerClick(nameof(RenderedViewController.Act))
                )
                .AddChild(new TextAreaComponent("chat-area")
                    .SetTriggers(mentions)
                    .OnTriggerClick(nameof(RenderedViewController.Act))
                )
                .AddChild(new TableComponent("selectable-table")
                    .SetSelectionMode(UISelectionMode.Many)
                    .AddTextColumn("Name", nameof(TextItem.Title), key: "name", content: true)
                    .SetItems([new TextItem { Id = "r1", Title = "Row 1", IsContent = true }])
                );
        }
    }
}
