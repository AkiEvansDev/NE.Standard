using System;
using System.Threading.Tasks;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Web.Abstractions.Rendering;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>A password field is marked as a secret by what it is, so its value stays out of a reload's stash once shown in the clear.</summary>
public sealed class SecretFieldRenderTests
{
    [Fact]
    public async Task APasswordFieldIsMarkedAsASecretAndATextFieldIsNot()
    {
        var html = await RenderedView.RenderAsync<SecretFieldView>();
        var fields = RenderedView.From(html, "ui-text-input__field");
        var password = RenderedView.FirstTag(fields);
        var text = RenderedView.FirstTag(RenderedView.From(fields[password.Length..], "ui-text-input__field"));

        Assert.Contains("type=\"password\"", password, StringComparison.Ordinal);
        Assert.Contains(WebAttributes.SecretField, password, StringComparison.Ordinal);
        Assert.DoesNotContain(WebAttributes.SecretField, text, StringComparison.Ordinal);
    }

    internal sealed class SecretFieldView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.secret-field";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new TextInputComponent().SetTitle("Password").SetType(UITextInputType.Password))
                .AddChild(new TextInputComponent().SetTitle("Name"));
    }
}
