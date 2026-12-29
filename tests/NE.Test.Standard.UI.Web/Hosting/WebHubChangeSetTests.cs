using System;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Application;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Server.Hosting;
using NE.Standard.UI.Shell.Sessions;
using NE.Standard.UI.Shell.Transport;
using NE.Standard.UI.Startup;
using NE.Standard.UI.Web.Renderers.DI;
using NE.Standard.UI.Web.Rendering;
using NE.Standard.UI.Web.Startup;
using Xunit;

namespace NE.Test.Standard.UI.Web.Hosting;

/// <summary>A change set the hub refuses has spent none of its staged values, whichever of its updates it fails on.</summary>
public sealed partial class WebHubChangeSetTests : IAsyncDisposable
{
    private const string SessionSecret = "hub-change-set-session";
    private static readonly string SessionId = UISessionSecret.ToSessionId(SessionSecret);

    private readonly TempDirectory _folder = new("ne.test.change-set");
    private readonly WebApplication _app;
    private HubConnection? _connection;

    private string SessionCookie => WebTestHostStart.SessionCookieName(_app);

    public WebHubChangeSetTests()
    {
        _app = WebTestHostStart.Build<TestWebStartup, TestUIStartup>(
            services: collection => _ = collection.Configure<WebViewRenderCacheOptions>(options => options.DirectoryPath = _folder.Path)
        );
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public async Task ABatchFailingOnALaterUpdateLeavesTheEarlierOnesStagedValues(string? laterPropertyName)
    {
        await WebTestHostStart.StartAsync(_app, SessionSecret);

        var token = await StageAsync("\"a large text\"");
        HubConnection connection = await AttachAsync();

        // The later update is malformed: an empty property name, or no update at all.
        object? later = laterPropertyName is null ? null : new { ComponentId = 1, PropertyName = laterPropertyName };
        object?[] updates = [new { ComponentId = 1, PropertyName = "Title", ValueToken = token }, later];

        _ = await Assert.ThrowsAsync<HubException>(() => connection.InvokeAsync<object>("ProcessChangeSetAsync", new { Updates = updates }, CancellationToken.None));

        Assert.True(_app.Services.GetRequiredService<WebValueStagingStore>().Holds(SessionId, token));
    }

    [Fact]
    public async Task ABatchNamingOneStagedValueTwiceIsRefusedBeforeSpendingIt()
    {
        await WebTestHostStart.StartAsync(_app, SessionSecret);

        var token = await StageAsync("\"a large text\"");
        HubConnection connection = await AttachAsync();
        object?[] updates = [new { ComponentId = 1, PropertyName = "Title", ValueToken = token }, new { ComponentId = 1, PropertyName = "Title", ValueToken = token }];

        _ = await Assert.ThrowsAsync<HubException>(() => connection.InvokeAsync<object>("ProcessChangeSetAsync", new { Updates = updates }, CancellationToken.None));

        Assert.True(_app.Services.GetRequiredService<WebValueStagingStore>().Holds(SessionId, token));
    }

    [Fact]
    public async Task ARowKeyThatIsNeitherAnIntNorAStringIsRefusedAsBadInput()
    {
        await WebTestHostStart.StartAsync(_app, SessionSecret);

        HubConnection connection = await AttachAsync();
        object?[] wellFormed = [new { ComponentId = 1, PropertyName = "Title", DynamicParameters = new object?[] { 3, "row", null }, Value = "kept" }];
        object?[] malformed = [new { ComponentId = 1, PropertyName = "Title", DynamicParameters = new object?[] { 1.5 }, Value = "refused" }];

        _ = await connection.InvokeAsync<object>("ProcessChangeSetAsync", new { Updates = wellFormed }, CancellationToken.None);
        _ = await Assert.ThrowsAsync<HubException>(() => connection.InvokeAsync<object>("ProcessChangeSetAsync", new { Updates = malformed }, CancellationToken.None));
    }

    [Theory]
    [InlineData("[1.5]")]
    [InlineData("[true]")]
    [InlineData("[{}]")]
    [InlineData("[2147483648]")]
    [InlineData("\"row\"")]
    public void TheHubsWireTypesReadRowKeysAsTheRuntimeTakesThem(string keys)
    {
        JsonSerializerOptions options = HubOptions();

        _ = Assert.ThrowsAny<JsonException>(() => JsonSerializer.Deserialize<UIHubValueChangeRequest>($$"""{"componentId":1,"propertyName":"Title","dynamicParameters":{{keys}}}""", options));
        _ = Assert.ThrowsAny<JsonException>(() => JsonSerializer.Deserialize<UIHubItemWindowRequest>($$"""{"componentId":1,"anchor":"a","dynamicParameters":{{keys}}}""", options));
    }

    [Fact]
    public void AnIntRowKeyStaysAnIntUnderTheHubsOptions()
    {
        UIHubValueChangeRequest? request = JsonSerializer.Deserialize<UIHubValueChangeRequest>("""{"componentId":1,"propertyName":"Title","dynamicParameters":[3,"row",null]}""", HubOptions());

        Assert.Equal([3, "row", null], request!.DynamicParameters);
        _ = Assert.IsType<int>(request.DynamicParameters[0]);
    }

    private static JsonSerializerOptions HubOptions()
    {
        JsonHubProtocolOptions protocol = new();

        WebHubProtocol.Configure(protocol);

        return protocol.PayloadSerializerOptions;
    }

    private async Task<string> StageAsync(string json)
    {
        using HttpClient client = _app.GetTestClient();
        using StringContent content = new(json, Encoding.UTF8, "application/json");

        client.DefaultRequestHeaders.Add("Cookie", $"{SessionCookie}={SessionSecret}");

        using HttpResponseMessage response = await client.PostAsync(new Uri("/_ne/values", UriKind.Relative), content, CancellationToken.None).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        StageAnswer? answer = await response.Content.ReadFromJsonAsync<StageAnswer>(CancellationToken.None).ConfigureAwait(true);

        return answer?.Token ?? throw new InvalidOperationException("The value was not staged.");
    }

    private async Task<HubConnection> AttachAsync()
    {
        _connection = WebTestHostStart.CreateConnection(_app, SessionSecret);

        await _connection.StartAsync(CancellationToken.None).ConfigureAwait(true);
        _ = await _connection.InvokeAsync<object>("AttachAsync", new { ClientWindowId = "tab-1", Route = "/plain" }, CancellationToken.None).ConfigureAwait(true);

        return _connection;
    }

    public async ValueTask DisposeAsync()
    {
        if (_connection is not null)
            await _connection.DisposeAsync().ConfigureAwait(false);

        await WebTestHostStart.StopAndDisposeAsync(_app).ConfigureAwait(false);

        _folder.Dispose();
    }

    private sealed record StageAnswer(string Token);

    private sealed class TestUIStartup : UIStartupBase
    {
        protected override void ConfigureApplication(UIApplicationBuilder application)
            => _ = application.Route<PlainView, PlainController>("/plain");
    }

    private sealed class TestWebStartup : WebStartupBase<TestUIStartup>
    {
        protected override void ConfigureServices(IServiceCollection services)
            => _ = services.AddStandardRenderers();
    }

    private sealed class PlainView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.change-set.plain";

        protected override IVisualComponent CreateContent()
            => new ContainerComponent().AddChild(new TextComponent().BindTitle(nameof(PlainController.Title)));
    }

    /// <summary>A controller, so the attach holds a runtime a change set can reach.</summary>
    private sealed partial class PlainController : UIControllerBase
    {
        [RecursiveMember]
        public partial string? Title { get; set; }
    }
}
