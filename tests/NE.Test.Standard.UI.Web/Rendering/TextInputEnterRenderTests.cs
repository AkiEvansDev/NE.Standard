using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Effects;
using NE.Standard.UI.Abstractions.Interaction;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Primitives.Constants;
using NE.Standard.UI.Web.Abstractions.Rendering;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// A text field or a text area with <c>OnEnter</c> or <c>OnEscape</c>, or an interaction on its <c>enter</c>, says so on its native field,
/// where the field keys engine reads it; one without does not.
/// </summary>
public sealed class TextInputEnterRenderTests
{
    [Fact]
    public async Task AFieldWithOnEnterMarksItsInput()
    {
        var html = await RenderedView.RenderAsync<EnterView>();

        Assert.Contains(WebAttributes.RunsOnEnter, InputOf(html, "entry"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AFieldWithAnInteractionOnItsEnterMarksItsInput()
    {
        var html = await RenderedView.RenderAsync<EnterView>();

        Assert.Contains(WebAttributes.RunsOnEnter, InputOf(html, "interacting"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AFieldWithoutOnEnterIsNotMarked()
    {
        var html = await RenderedView.RenderAsync<EnterView>();

        Assert.DoesNotContain(WebAttributes.RunsOnEnter, InputOf(html, "plain"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ATextAreaWithOnEnterMarksItsTextAreaAndOneWithoutDoesNot()
    {
        var html = await RenderedView.RenderAsync<EnterView>();

        Assert.Contains(WebAttributes.RunsOnEnter, InputOf(html, "comment", "ui-text-area__field"), StringComparison.Ordinal);
        Assert.DoesNotContain(WebAttributes.RunsOnEnter, InputOf(html, "notes", "ui-text-area__field"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ARowTemplatesFieldWithOnEnterIsMarkedInEveryRow()
    {
        var html = await RenderedView.RenderAsync<EnterView>();
        var rows = html[html.IndexOf($"{WebAttributes.Name}=\"rows\"", StringComparison.Ordinal)..];

        Assert.Contains(WebAttributes.RunsOnEnter, InputOf(rows, "row-entry"), StringComparison.Ordinal);
        // Both rows and the template the client draws a row it adds from.
        Assert.Equal(3, rows.Split(WebAttributes.RunsOnEnter).Length - 1);
    }

    [Fact]
    public async Task AFieldAndATextAreaWithOnEscapeMarkTheirFieldsAndOnesWithoutDoNot()
    {
        var html = await RenderedView.RenderAsync<EnterView>();

        Assert.Contains(WebAttributes.RunsOnEscape, InputOf(html, "cancel"), StringComparison.Ordinal);
        Assert.Contains(WebAttributes.RunsOnEscape, InputOf(html, "edit", "ui-text-area__field"), StringComparison.Ordinal);
        Assert.DoesNotContain(WebAttributes.RunsOnEscape, InputOf(html, "entry"), StringComparison.Ordinal);
        Assert.DoesNotContain(WebAttributes.RunsOnEscape, InputOf(html, "notes", "ui-text-area__field"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AFieldWhoseEscapeDoesNotCancelIsNotMarkedThoughItHasOnEscape()
    {
        var html = await RenderedView.RenderAsync<EnterView>();

        Assert.DoesNotContain(WebAttributes.RunsOnEscape, InputOf(html, "composer", "ui-text-area__field"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ARowTemplatesFieldWithOnEscapeIsMarkedInEveryRow()
    {
        var html = await RenderedView.RenderAsync<EnterView>();
        var rows = html[html.IndexOf($"{WebAttributes.Name}=\"rows\"", StringComparison.Ordinal)..];

        // Both rows and the template the client draws a row it adds from.
        Assert.Equal(3, rows.Split(WebAttributes.RunsOnEscape).Length - 1);
    }

    /// <summary>The opening tag of the native field inside the component whose id is <paramref name="id"/>.</summary>
    private static string InputOf(string html, string id, string className = "ui-text-input__field")
    {
        var start = html.IndexOf($"{WebAttributes.Name}=\"{id}\"", StringComparison.Ordinal);

        Assert.True(start >= 0, $"No text field '{id}' in the render.");

        return RenderedView.FirstTag(RenderedView.From(html[start..], className));
    }

    internal sealed class EnterView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.render-text-input-enter";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new TextInputComponent("plain"))
                .AddChild(new TextInputComponent("entry").OnEnter(nameof(RenderedViewController.Act)))
                .AddChild(new TextAreaComponent("comment").OnEnter(nameof(RenderedViewController.Act)))
                .AddChild(new TextAreaComponent("notes"))
                .AddChild(new TextInputComponent("cancel").OnEscape(nameof(RenderedViewController.Act)))
                .AddChild(new TextAreaComponent("edit").OnEscapeLiteral(nameof(RenderedViewController.Act), new KeyValuePair<string, object?>("reason", "cancel")))
                .AddChild(new TextAreaComponent("composer").OnEscape(nameof(RenderedViewController.Act)).SetCancelOnEscape(false))
                .AddChild(new TextInputComponent("interacting").InteractOn(EventNames.Enter, CopyToClipboardEffect.ValueOf("interacting")))
                .AddChild(new ItemsViewComponent("rows")
                    .SetItems([new TextItem { Id = "groceries", Title = "Groceries", IsContent = true }, new TextItem { Id = "trip", Title = "Trip", IsContent = true }])
                    .SetTemplate(new TextInputComponent("row-entry").OnEnter(nameof(RenderedViewController.Act)).OnEscape(nameof(RenderedViewController.Act), UIAction.ArgCurrentItemKey("key")))
                );
    }
}
