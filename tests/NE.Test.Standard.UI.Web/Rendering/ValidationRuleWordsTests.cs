using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.Foundation.Inputs;
using NE.Standard.UI.Primitives.Interaction;
using NE.Standard.UI.Primitives.Localization;
using NE.Standard.UI.Web.Abstractions.Rendering;
using NE.Standard.UI.Web.Hosting;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// A validation rule's message reaches the page as the words wire carries any phrase — the author's text as <c>{"text":…}</c>, a key
/// with its arguments as <c>{"key":…,"args":…}</c> — for the client to resolve in the page's language and again after a switch.
/// </summary>
public sealed class ValidationRuleWordsTests
{
    [Fact]
    public async Task ARulesMessageIsCarriedAsItWasWritten()
    {
        (_, WebRenderMetadata metadata) = await RenderedView.RenderResultAsync<RuleWordsView>();

        WebRenderValidationMetadata required = Assert.Single(metadata.Validations, static rule => rule.Operator == UIComparisonOperator.Required);
        WebRenderValidationMetadata limit = Assert.Single(metadata.Validations, static rule => rule.Operator == UIComparisonOperator.Regex);

        Assert.Equal(UIPhrase.Text("form.required"), required.Message);
        Assert.Equal(UIPhrase.Of("form.name-max", ("max", 12)), limit.Message);
    }

    [Fact]
    public async Task TheShellWritesATextAndAPhraseAsTheWordsWireDoes()
    {
        (_, WebRenderMetadata metadata) = await RenderedView.RenderResultAsync<RuleWordsView>();

        using JsonDocument json = JsonDocument.Parse(WebShellRenderer.SerializeMetadata(metadata));
        JsonElement[] messages = [.. json.RootElement.GetProperty("validations").EnumerateArray().Select(static rule => rule.GetProperty("message"))];

        Assert.Contains(messages, static message => message.TryGetProperty("text", out JsonElement text) && text.GetString() == "form.required");
        Assert.Contains(messages, static message => message.TryGetProperty("key", out JsonElement key) && key.GetString() == "form.name-max" && message.GetProperty("args").GetProperty("max").GetInt32() == 12);
    }

    private sealed class RuleWordsView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.validation-rule-words";

        protected override IVisualComponent CreateContent()
            => new TextInputComponent("name")
                .BindValue(nameof(RenderedViewController.Text))
                .Required("form.required")
                .Regex("^.{0,12}$", UIPhrase.Of("form.name-max", ("max", 12)));
    }
}
