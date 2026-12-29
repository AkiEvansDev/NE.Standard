using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Application;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Startup;
using NE.Standard.UI.Web.Abstractions.Rendering;
using NE.Standard.UI.Web.Renderers.DI;
using NE.Standard.UI.Web.Rendering;
using NE.Standard.UI.Web.Startup;
using Xunit;

namespace NE.Test.Standard.UI.Web.Hosting;

/// <summary>
/// A FormId is a form of the browser's own: the page carries a hidden form per FormId beside its root, and every field and submit
/// button naming one joins it by <c>form</c> — in a dialog, in every row of a template (the rows share it), whether the page comes
/// from the render cache or is rendered with a session's values. A field with none stays in the page's own form.
/// </summary>
public sealed partial class WebPageFormsTests : IAsyncDisposable
{
    private const string SessionId = "page-forms-session";

    private readonly TempDirectory _folder = new("ne.test.page-forms");
    private readonly WebApplication _app;

    public WebPageFormsTests()
    {
        _app = WebTestHostStart.Build<TestWebStartup, TestUIStartup>(
            services: collection => _ = collection.Configure<WebViewRenderCacheOptions>(options => options.DirectoryPath = _folder.Path)
        );
    }

    [Fact]
    public async Task ACachedPageHoldsAHiddenFormPerFormIdBesideItsRoot()
    {
        var html = await GetPageAsync("/forms-plain");
        var holder = Holder(html);

        Assert.True(html.IndexOf("data-ui-forms", StringComparison.Ordinal) > RootEnd(html), "The forms stand inside the root's form, where the parser drops them.");
        Assert.Contains(" hidden", RenderedView.FirstTag(holder), StringComparison.Ordinal);
        Assert.Equal(["ui-form-invite", "ui-form-profile"], FormIds(holder));
        Assert.Contains("<form id=\"ui-form-profile\" method=\"dialog\" novalidate", holder, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AFieldJoinsItsFormAndOneWithoutStaysInThePages()
    {
        var html = await GetPageAsync("/forms-plain");

        Assert.Contains("form=\"ui-form-profile\"", Field(html, "plain-name"), StringComparison.Ordinal);
        Assert.Contains("form=\"ui-form-profile\"", Field(html, "plain-token"), StringComparison.Ordinal);
        Assert.Contains("form=\"ui-form-invite\"", Field(html, "dialog-invite"), StringComparison.Ordinal);
        Assert.DoesNotContain("form=", Field(html, "plain-free"), StringComparison.Ordinal);
        Assert.All(Fields(html, "plain-date"), input => Assert.Contains("form=\"ui-form-profile\"", input, StringComparison.Ordinal));
        Assert.All(Fields(html, "plain-tags"), input => Assert.Contains("form=\"ui-form-profile\"", input, StringComparison.Ordinal));
        Assert.All(Fields(html, "plain-color"), input => Assert.Contains("form=\"ui-form-profile\"", input, StringComparison.Ordinal));
    }

    /// <summary>A radio's name groups it only within its form, so the choice keeps its radios in the page's form, all of them.</summary>
    [Fact]
    public async Task ARadioGroupKeepsItsFormIdButNotTheBrowsersForm()
    {
        var html = await GetPageAsync("/forms-plain");
        var root = RootTag(html, "plain-choice");
        MatchCollection radios = RadioRegex().Matches(html, html.IndexOf(root, StringComparison.Ordinal));

        Assert.Contains($"{WebAttributes.FormId}=\"profile\"", root, StringComparison.Ordinal);
        Assert.DoesNotContain(" form=", root, StringComparison.Ordinal);
        Assert.Equal(2, radios.Count);
        Assert.All(radios, radio => Assert.DoesNotContain(" form=", radio.Value, StringComparison.Ordinal));
    }

    [Fact]
    public async Task ARenderedPagesRowsShareTheirTemplatesFormAndItsButtonJoinsIt()
    {
        var html = await GetPageAsync("/forms-live");
        var holder = Holder(html);

        Assert.Equal(["ui-form-chosen", "ui-form-row", "ui-form-sign_in"], FormIds(holder));
        Assert.True(Occurrences(html[..RootEnd(html)], "form=\"ui-form-row\"") >= 3, "Every drawn row's field, and the submit button, join the rows' one form.");
        Assert.Contains("form=\"ui-form-row\"", RootTag(html, "live-save"), StringComparison.Ordinal);
        Assert.Contains("form=\"ui-form-sign_in\"", Field(html, "live-spaced"), StringComparison.Ordinal);
    }

    /// <summary>A bound FormId is written with the session's value, and the rendered page carries its hidden form beside the static ones.</summary>
    [Fact]
    public async Task ABoundFormIdJoinsTheFormItsValueNames()
    {
        var html = await GetPageAsync("/forms-live");
        var holder = Holder(html);

        Assert.Contains("ui-form-chosen", FormIds(holder));
        Assert.Contains("form=\"ui-form-chosen\"", Field(html, "live-bound"), StringComparison.Ordinal);
        Assert.Contains($"{WebAttributes.FormId}=\"chosen\"", Field(html, "live-bound"), StringComparison.Ordinal);
    }

    private async Task<string> GetPageAsync(string route)
    {
        await WebTestHostStart.StartAsync(_app, SessionId).ConfigureAwait(false);

        using HttpClient client = _app.GetTestClient();

        client.DefaultRequestHeaders.Add("Cookie", $"{WebTestHostStart.SessionCookieName(_app)}={SessionId}");

        using HttpResponseMessage response = await client.GetAsync(new Uri(route, UriKind.Relative), CancellationToken.None).ConfigureAwait(false);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        return await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
    }

    /// <summary>Where the root's form closes: the first <c>&lt;/form&gt;</c> after it, since nothing inside it is a form.</summary>
    private static int RootEnd(string html)
        => html.IndexOf("</form>", html.IndexOf(WebAttributes.Root, StringComparison.Ordinal), StringComparison.Ordinal);

    private static string Holder(string html)
    {
        var start = html.IndexOf($"<div {WebAttributes.FormsHolder}", StringComparison.Ordinal);

        Assert.True(start >= 0, "The page carries no forms holder.");

        return html[start..(html.IndexOf("</div>", start, StringComparison.Ordinal) + "</div>".Length)];
    }

    private static List<string> FormIds(string holder)
    {
        List<string> ids = [];

        foreach (Match match in FormIdRegex().Matches(holder))
            ids.Add(match.Groups["id"].Value);

        return ids;
    }

    /// <summary>The opening tag of the named component's root.</summary>
    private static string RootTag(string html, string name)
    {
        var start = html.IndexOf($"{WebAttributes.Name}=\"{name}\"", StringComparison.Ordinal);

        Assert.True(start >= 0, $"No component named {name} in the page.");

        return RenderedView.FirstTag(html[html.LastIndexOf('<', start, StringComparison.Ordinal)..]);
    }

    /// <summary>The opening tag of the named field's own control: the first <c>input</c> from the component on.</summary>
    private static string Field(string html, string name)
    {
        var start = html.IndexOf($"{WebAttributes.Name}=\"{name}\"", StringComparison.Ordinal);

        Assert.True(start >= 0, $"No component named {name} in the page.");

        return RenderedView.FirstTag(html[html.IndexOf("<input", start, StringComparison.Ordinal)..]);
    }

    /// <summary>Every <c>input</c> tag inside the named component, up to the next named sibling component.</summary>
    private static List<string> Fields(string html, string name)
    {
        var start = html.IndexOf($"{WebAttributes.Name}=\"{name}\"", StringComparison.Ordinal);

        Assert.True(start >= 0, $"No component named {name} in the page.");

        var next = html.IndexOf($"{WebAttributes.Name}=\"", start + 1, StringComparison.Ordinal);
        var slice = next >= 0 ? html[start..next] : html[start..RootEnd(html)];
        List<string> inputs = [];

        foreach (Match match in InputRegex().Matches(slice))
            inputs.Add(match.Value);

        Assert.NotEmpty(inputs);
        return inputs;
    }

    private static int Occurrences(string text, string value)
    {
        var count = 0;

        for (var at = text.IndexOf(value, StringComparison.Ordinal); at >= 0; at = text.IndexOf(value, at + value.Length, StringComparison.Ordinal))
            count++;

        return count;
    }

    [GeneratedRegex("<form id=\"(?<id>[^\"]+)\"")]
    private static partial Regex FormIdRegex();

    [GeneratedRegex("<input [^>]*type=\"radio\"[^>]*>")]
    private static partial Regex RadioRegex();

    [GeneratedRegex("<input [^>]*>")]
    private static partial Regex InputRegex();

    public async ValueTask DisposeAsync()
    {
        await WebTestHostStart.StopAndDisposeAsync(_app).ConfigureAwait(false);

        _folder.Dispose();
    }

    private sealed class TestUIStartup : UIStartupBase
    {
        protected override void ConfigureApplication(UIApplicationBuilder application)
        {
            _ = application.Route<PlainFormsView>("/forms-plain");
            _ = application.Route<LiveFormsView, LiveFormsController>("/forms-live");
        }
    }

    private sealed class TestWebStartup : WebStartupBase<TestUIStartup>
    {
        protected override void ConfigureServices(IServiceCollection services)
            => _ = services.AddStandardRenderers();
    }

    private sealed class PlainFormsView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.page-forms.plain";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new TextInputComponent("plain-name").SetTitle("Name").SetFormId("profile"))
                .AddChild(new TextInputComponent("plain-token").SetTitle("Token").SetType(UITextInputType.Password).SetFormId("profile"))
                .AddChild(new TextInputComponent("plain-free").SetTitle("Free"))
                .AddChild(new DateInputComponent("plain-date").SetTitle("Period").SetIsRange(true).SetFormId("profile"))
                .AddChild(new MultiSelectComponent("plain-tags").SetTitle("Tags").SetAllowFreeText(true).SetFormId("profile"))
                .AddChild(new ColorInputComponent("plain-color").SetTitle("Color").SetFormId("profile"))
                .AddChild(new RadioGroupComponent("plain-choice")
                    .SetTitle("Choice")
                    .SetFormId("profile")
                    .SetOptions([new OptionItem { Id = "a", Title = "A" }, new OptionItem { Id = "b", Title = "B" }])
                );

        protected override IReadOnlyList<UIDialog> CreateDialogs()
            => [new UIDialog { Key = "invite", Content = new TextInputComponent("dialog-invite").SetTitle("Invite").SetFormId("invite") }];
    }

    private sealed class LiveFormsView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.page-forms.live";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new ItemsViewComponent()
                    .BindItems(nameof(LiveFormsController.Rows))
                    .SetTemplate(new TextInputComponent("live-note").SetFormId("row").BindValue(nameof(TextItem.Title), UIBindingScope.Relative))
                )
                .AddChild(new ButtonComponent("live-save").SetTitle("Save").OnSubmit("row", nameof(LiveFormsController.Save)))
                .AddChild(new TextInputComponent("live-spaced").SetTitle("Spaced").SetFormId("sign in"))
                .AddChild(new TextInputComponent("live-bound").SetTitle("Bound").BindFormId(nameof(LiveFormsController.FormName)));
    }

    private sealed partial class LiveFormsController : UIControllerBase
    {
        [RecursiveMember]
        public partial string FormName { get; set; } = "chosen";

        [RecursiveMember(false)]
        public RecursiveCollection<TextItem> Rows { get; } =
        [
            new TextItem { Id = "first", Title = "First" },
            new TextItem { Id = "second", Title = "Second" }
        ];

        [UICommand]
        internal void Save()
        {
        }
    }
}
