using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Abstractions.Interaction;
using NE.Standard.UI.Application;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Client;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.Foundation.Inputs;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Primitives.Interaction;
using NE.Standard.UI.Startup;
using NE.Standard.UI.Web.Abstractions.Html;
using NE.Standard.UI.Web.Abstractions.Rendering;
using NE.Standard.UI.Web.Hosting;
using NE.Standard.UI.Web.Renderers.DI;
using NE.Standard.UI.Web.Renderers.Foundation;
using NE.Standard.UI.Web.Startup;
using Xunit;

namespace NE.Test.Standard.UI.Web.Hosting;

public sealed partial class WebSelfSubmittingSaveTests
{
    [Fact]
    public async Task WebHostRendersAndSavesSelfSubmittingOnSubmitComponentWithoutFormIdOverRemoteSession()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        WebApplication app = WebTestHostStart.Build<SelfSubmitWebStartup, SelfSubmitUIStartup>(
            services: static services => _ = services
                .AddStandardRenderers()
                .AddSingleton<IWebComponentRenderer, WebSelfSubmitEditorRenderer>()
                .Configure<WebEndpointOptions>(static options => options.EnableClientViewEndpoint = true)
        );

        try
        {
            await WebTestHostStart.StartAsync(app);

            TestServer server = app.GetTestServer();
            using HttpClient http = server.CreateClient();
            using HttpRequestMessage docRequest = new(HttpMethod.Get, "/");
            docRequest.Headers.Add("Sec-Fetch-Dest", "document");
            using HttpResponseMessage docResponse = await http.SendAsync(docRequest, ct);
            var html = await docResponse.Content.ReadAsStringAsync(ct);

            Assert.DoesNotContain(WebAttributes.FormId, html, StringComparison.Ordinal);
            Assert.DoesNotContain("data-ui-forms", html, StringComparison.Ordinal);

            RemoteUIClientSession session = new(
                new Uri("http://localhost"),
                server.CreateHandler,
                HttpTransportType.LongPolling
            );

            try
            {
                UIClientPage page = await session.OpenPageAsync("/", cancellationToken: ct);
                UIClientComponent editor = page.Component("editor");

                Assert.Equal("seed", editor.Value);

                _ = await editor.SetValueAsync("", ct);
                UIClientCommandResult refused = await editor.SaveAsync("check", ct);
                Assert.False(refused.Succeeded);
                Assert.False(refused.Sent);

                _ = await editor.SetValueAsync("committed-doc", ct);
                UIClientCommandResult saved = await editor.SaveAsync("shortcut", ct);
                Assert.True(saved.Succeeded);
                Assert.True(saved.Sent);
                Assert.Equal("committed-doc:shortcut", page.Component("status").Title);
            }
            finally
            {
                await session.DisposeAsync();
            }
        }
        finally
        {
            await app.StopAsync(ct);
            await app.DisposeAsync();
        }
    }

    private sealed class SelfSubmitUIStartup : UIStartupBase
    {
        protected override void ConfigureApplication(UIApplicationBuilder builder)
            => _ = builder.Route<SelfSubmitView, SelfSubmitController>("/");
    }

    private sealed class SelfSubmitWebStartup : WebStartupBase<SelfSubmitUIStartup>;

    internal sealed partial class WebSelfSubmitEditorComponent(string? id = null)
        : InputComponentBase<WebSelfSubmitEditorComponent, string?>(id), IFormSubmittingComponent, IUIComponentDefinition
    {
        public const string SaveEventName = "self-editor-save";
        public static string ComponentTypeKey => "WebSelfSubmitEditor";

        public bool SubmitsForm(string eventName)
            => eventName == SaveEventName;

        public WebSelfSubmitEditorComponent OnSave(string command, params KeyValuePair<string, UIActionArgument>[] arguments)
            => On(SaveEventName, command, arguments);
    }

    private sealed class WebSelfSubmitEditorRenderer : WebComponentRendererBase
    {
        public override string ComponentTypeKey => WebSelfSubmitEditorComponent.ComponentTypeKey;

        protected override string ClassName => "ui-self-editor";

        protected override void RenderComponent(WebRenderContext context, IHtmlElementBuilder root)
        {
            _ = root.Element("textarea", textarea =>
            {
                NativeInputRendererBase.RenderFormId(context, textarea, joinsForm: true);
                _ = RenderProperty<string?>(context, textarea, IInputComponent.ValueProperty, static (target, val) => _ = target.Text(val ?? string.Empty), [WebDomOperation.Custom("self-editor")]);
            });
        }
    }

    private sealed class SelfSubmitView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.web.self-submitting-save";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new WebSelfSubmitEditorComponent("editor")
                    .BindValue<SelfSubmitController>(static c => c.Document, mode: UIBindingMode.OnSubmit)
                    .Validate(UIValidationTrigger.Submit, UIComparisonOperator.Required, null, "Required")
                    .OnSave(nameof(SelfSubmitController.Save), UIAction.ArgEventValue("reason", 0))
                )
                .AddChild(new NE.Standard.UI.Components.BuiltIns.Contents.TextComponent("status")
                    .BindTitle<SelfSubmitController>(static c => c.Status)
                    .AsContent(ITextBaseComponent.TitleProperty)
                );
    }

    internal sealed partial class SelfSubmitController : UIControllerBase
    {
        [RecursiveMember]
        public partial string Document { get; set; } = "seed";

        [RecursiveMember]
        public partial string Status { get; set; } = "idle";

        [UICommand]
        public void Save(string reason)
            => Status = $"{Document}:{reason}";
    }
}
