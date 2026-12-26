using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using NE.Colors;
using NE.Standard.UI.Abstractions.Effects;
using NE.Standard.UI.Abstractions.Navigation;
using NE.Standard.UI.Abstractions.Styling.Theme;
using NE.Standard.UI.Application;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Server.Hosting;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Shell.Runtime;
using NE.Standard.UI.Shell.Sessions;
using NE.Standard.UI.Shell.Transport;
using NE.Standard.UI.Shell.Updates;
using NE.Standard.UI.Shell.Updates.Server;
using NE.Standard.UI.Startup;
using NE.Standard.UI.Web.Abstractions.Theming;
using NE.Standard.UI.Web.Startup;
using Xunit;

namespace NE.Test.Standard.UI.Web.Hosting;

/// <summary>
/// A command's own switch of its session, pushed as a result: the effect goes out naming the words' table, so the page fetches them
/// without telling the session again — on a copy, the runtime's result left as it was.
/// </summary>
public sealed class StandardWebUpdateSinkTests
{
    [Fact]
    public async Task ASwitchToTheStoredLanguageNamesTheTableOnACopy()
    {
        CapturingClients hub = new();
        using ServiceProvider provider = CreateProvider(hub);
        UICommandExecutionResult result = new() { Command = UICommandResult.Ok([new SetLanguageEffect("zh-Hans")]), Changes = new ServerChangeSet { Updates = [] }, RequestId = 7 };

        await provider.GetRequiredService<IUIUpdateSink>().SendCommandResultAsync(Handle("zh-Hans"), result, TestContext.Current.CancellationToken);

        UICommandExecutionResult sent = Assert.IsType<UICommandExecutionResult>(hub.Sent);
        UIStoredLanguageWireEffect effect = Assert.IsType<UIStoredLanguageWireEffect>(Assert.Single(sent.Command.Effects));

        Assert.Equal("ui.commandResult", hub.Method);
        Assert.Equal("zh-Hans", effect.Language);
        Assert.Matches("^/_ne/words/zh-Hans\\.json\\?v=\\d+$", effect.Href);
        Assert.Equal(7, sent.RequestId);
        _ = Assert.IsType<SetLanguageEffect>(Assert.Single(result.Command.Effects));
    }

    [Fact]
    public async Task ASwitchToAnotherLanguageThanTheStoredOneIsSentAsItStands()
    {
        CapturingClients hub = new();
        using ServiceProvider provider = CreateProvider(hub);
        UICommandExecutionResult result = new() { Command = UICommandResult.Ok([new SetLanguageEffect("zh-Hans")]), Changes = new ServerChangeSet { Updates = [] } };

        await provider.GetRequiredService<IUIUpdateSink>().SendCommandResultAsync(Handle("en"), result, TestContext.Current.CancellationToken);

        Assert.Same(result, hub.Sent);
        _ = Assert.IsType<SetLanguageEffect>(Assert.Single(result.Command.Effects));
    }

    /// <summary>
    /// A theme or colours the session holds already go out marked stored — the colours with the stylesheet they make — so the page
    /// does not report them back, which would write them again and reach the session's pages once more.
    /// </summary>
    [Fact]
    public async Task AThemeAndColoursTheSessionHoldsGoOutMarkedStored()
    {
        CapturingClients hub = new();
        using ServiceProvider provider = CreateProvider(hub);
        UIThemeColors colors = UIThemeColors.Create(new ColorVariant(ColorName.Photon));
        UICommandExecutionResult result = new() { Command = UICommandResult.Ok([new SetThemeEffect(UIThemeMode.Dark), new SetThemeColorsEffect(colors)]), Changes = new ServerChangeSet { Updates = [] } };

        await provider.GetRequiredService<IUIUpdateSink>().SendCommandResultAsync(Handle("en", UIThemeMode.Dark, colors), result, TestContext.Current.CancellationToken);

        UICommandExecutionResult sent = Assert.IsType<UICommandExecutionResult>(hub.Sent);

        Assert.True(Assert.IsType<SetThemeEffect>(sent.Command.Effects[0]).Stored);
        Assert.Equal(WebThemeCssBuilder.BuildColors(provider.GetRequiredService<UIApplication>().Theme, colors), Assert.IsType<UIStoredThemeColorsWireEffect>(sent.Command.Effects[1]).Css);
        Assert.False(Assert.IsType<SetThemeEffect>(result.Command.Effects[0]).Stored);
        _ = Assert.IsType<SetThemeColorsEffect>(result.Command.Effects[1]);
    }

    [Fact]
    public async Task ClearedColoursTheSessionHoldsGoOutWithAnEmptyStylesheet()
    {
        CapturingClients hub = new();
        using ServiceProvider provider = CreateProvider(hub);
        UICommandExecutionResult result = new() { Command = UICommandResult.Ok([new SetThemeColorsEffect()]), Changes = new ServerChangeSet { Updates = [] } };

        await provider.GetRequiredService<IUIUpdateSink>().SendCommandResultAsync(Handle("en"), result, TestContext.Current.CancellationToken);

        Assert.Equal(string.Empty, Assert.IsType<UIStoredThemeColorsWireEffect>(Assert.Single(Assert.IsType<UICommandExecutionResult>(hub.Sent).Command.Effects)).Css);
    }

    /// <summary>
    /// The neutral effects carry the language and the colours alone; the Web's stored shapes travel with the fields the page's effect
    /// handlers read — <c>href</c> and <c>css</c> beside the kind.
    /// </summary>
    [Fact]
    public async Task StoredSwitchesTravelWithTheFieldsThePageReads()
    {
        CapturingClients hub = new();
        using ServiceProvider provider = CreateProvider(hub);
        UICommandExecutionResult result = new() { Command = UICommandResult.Ok([new SetLanguageEffect("zh-Hans"), new SetThemeColorsEffect()]), Changes = new ServerChangeSet { Updates = [] } };

        await provider.GetRequiredService<IUIUpdateSink>().SendCommandResultAsync(Handle("zh-Hans"), result, TestContext.Current.CancellationToken);

        JsonSerializerOptions options = provider.GetRequiredService<IOptions<JsonHubProtocolOptions>>().Value.PayloadSerializerOptions;
        using JsonDocument wire = JsonDocument.Parse(JsonSerializer.Serialize(Assert.IsType<UICommandExecutionResult>(hub.Sent).Command.Effects, options));
        JsonElement language = wire.RootElement[0];
        JsonElement colors = wire.RootElement[1];

        Assert.Equal(ClientEffectKinds.SetLanguage, language.GetProperty("kind").GetString());
        Assert.Equal("zh-Hans", language.GetProperty("language").GetString());
        Assert.StartsWith("/_ne/words/zh-Hans.json", language.GetProperty("href").GetString(), StringComparison.Ordinal);
        Assert.Equal(ClientEffectKinds.SetThemeColors, colors.GetProperty("kind").GetString());
        Assert.Equal(string.Empty, colors.GetProperty("css").GetString());
    }

    /// <summary>What the page itself raises, or a switch the session does not hold, goes as it stands: the page tells the session.</summary>
    [Fact]
    public async Task AThemeOrColoursTheSessionDoesNotHoldAreSentAsTheyStand()
    {
        CapturingClients hub = new();
        using ServiceProvider provider = CreateProvider(hub);
        UICommandExecutionResult result = new() { Command = UICommandResult.Ok([new SetThemeEffect(UIThemeMode.Dark), new SetThemeColorsEffect(UIThemeColors.Create(new ColorVariant(ColorName.Photon)))]), Changes = new ServerChangeSet { Updates = [] } };

        await provider.GetRequiredService<IUIUpdateSink>().SendCommandResultAsync(Handle("en"), result, TestContext.Current.CancellationToken);

        Assert.Same(result, hub.Sent);
    }

    /// <summary>
    /// What a runtime pushes names it, read off the handle its attach made: a page gone to another runtime over the same connection
    /// drops what the left one still sends. A handle no attach made names none.
    /// </summary>
    [Fact]
    public async Task APushNamesTheRuntimeItsHandleWasAttachedTo()
    {
        CapturingClients hub = new();
        using ServiceProvider provider = CreateProvider(hub);
        IUIUpdateSink sink = provider.GetRequiredService<IUIUpdateSink>();
        UIHandle attached = Handle("en");
        ServerChangeSet changes = new() { Updates = [] };

        provider.GetRequiredService<WebRuntimeStamps>().Remember(attached, "runtime-a");

        await sink.SendChangesAsync(attached, ["connection-1"], changes, TestContext.Current.CancellationToken);

        Assert.Equal("ui.changes", hub.Method);
        Assert.Equal("runtime-a", hub.Sender);

        await sink.SendCommandResultAsync(attached, new UICommandExecutionResult { Command = UICommandResult.Ok(), Changes = changes }, TestContext.Current.CancellationToken);

        Assert.Equal("runtime-a", hub.Sender);

        await sink.SendChangesAsync(Handle("en"), ["connection-1"], changes, TestContext.Current.CancellationToken);

        Assert.Null(hub.Sender);
    }

    private static ServiceProvider CreateProvider(CapturingClients clients)
    {
        ServiceCollection services = new();

        _ = services.AddLogging();

        WebStartupBuilder.Configure<SinkWebStartup, SinkUIStartup>(services);

        _ = services.AddSingleton<IHubContext<WebUIHub>>(new CapturingHub(clients));

        ServiceProvider provider = services.BuildServiceProvider();

        // The application is built before the sink reads it, as the host builds it at start.
        _ = provider.GetRequiredService<UIApplication>();

        return provider;
    }

    private static UIHandle Handle(string language, UIThemeMode? themeMode = null, UIThemeColors? themeColors = null)
    {
        DateTime now = DateTime.UtcNow;

        return new UIHandle(
            new UIInstance { Id = "connection-1", WindowId = "tab-1", Navigation = new UINavigationRequest { Route = "/" } },
            new UserSessionState { SessionId = "sink-session", Language = language, ThemeMode = themeMode, ThemeColors = themeColors, CreatedAtUtc = now, LastSeenAtUtc = now }
        );
    }

    private sealed class SinkUIStartup : UIStartupBase
    {
        protected override void ConfigureApplication(UIApplicationBuilder application)
            => _ = application.AddLocalizationSource(new Dictionary<string, IReadOnlyDictionary<string, string>>
            {
                ["en"] = new Dictionary<string, string> { ["page.cards"] = "Cards" },
                ["zh-Hans"] = new Dictionary<string, string> { ["page.cards"] = "卡牌" }
            });
    }

    private sealed class SinkWebStartup : WebStartupBase<SinkUIStartup>;

    private sealed class CapturingHub(CapturingClients clients) : IHubContext<WebUIHub>
    {
        public IHubClients Clients => clients;

        public IGroupManager Groups => throw new NotSupportedException();
    }

    /// <summary>A hub's clients as one proxy that keeps the last message sent through it.</summary>
    private sealed class CapturingClients : IHubClients, IClientProxy
    {
        public string? Method { get; private set; }

        public object? Sent { get; private set; }

        /// <summary>The runtime the last message named as its sender.</summary>
        public object? Sender { get; private set; }

        public IClientProxy All => this;

        public IClientProxy AllExcept(IReadOnlyList<string> excludedConnectionIds) => this;

        public IClientProxy Client(string connectionId) => this;

        public IClientProxy Clients(IReadOnlyList<string> connectionIds) => this;

        public IClientProxy Group(string groupName) => this;

        public IClientProxy GroupExcept(string groupName, IReadOnlyList<string> excludedConnectionIds) => this;

        public IClientProxy Groups(IReadOnlyList<string> groupNames) => this;

        public IClientProxy User(string userId) => this;

        public IClientProxy Users(IReadOnlyList<string> userIds) => this;

        public Task SendCoreAsync(string method, object?[] args, CancellationToken cancellationToken = default)
        {
            Method = method;
            Sent = args.Length > 0 ? args[0] : null;
            Sender = args.Length > 1 ? args[1] : null;
            return Task.CompletedTask;
        }
    }
}
