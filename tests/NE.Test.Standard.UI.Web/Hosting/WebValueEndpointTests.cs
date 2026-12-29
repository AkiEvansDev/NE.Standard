using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Files;
using NE.Standard.UI.Server.Hosting;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Shell.Sessions;
using NE.Standard.UI.Shell.Updates.Server;
using NE.Standard.UI.Startup;
using NE.Standard.UI.Web.Startup;
using Xunit;

namespace NE.Test.Standard.UI.Web.Hosting;

/// <summary>The real endpoint a value too large for the hub is staged through, and the store that hands it to the hub.</summary>
public sealed class WebValueEndpointTests : IAsyncDisposable
{
    private const string ValueRoute = "/_ne/values";
    private const long MaxValueSize = 64;
    private const long Entry = UIAllowanceCharge.EntryBytes;

    // Two values of 50 bytes, each with its entry; the total leaves a second session room for one.
    private const long MaxStagedBytesPerSession = 2 * (Entry + 50);
    private const long MaxStagedBytesTotal = MaxStagedBytesPerSession + 10;
    private const string SessionSecret = "value-staging-session";
    private static readonly string SessionId = UISessionSecret.ToSessionId(SessionSecret);
    private const string OtherSessionSecret = "value-staging-other-session";

    private readonly WebApplication _app;

    public WebValueEndpointTests()
    {
        _app = WebTestHostStart.Build<TestWebStartup, TestUIStartup>();
    }

    [Fact]
    public async Task StagesAValueItsSessionTakesOnce()
    {
        await WebTestHostStart.StartAsync(_app, SessionSecret);

        using HttpResponseMessage response = await PostAsync("\"a large text\"", SessionSecret);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        StageAnswer? answer = await response.Content.ReadFromJsonAsync<StageAnswer>(TestContext.Current.CancellationToken);
        WebValueStagingStore store = _app.Services.GetRequiredService<WebValueStagingStore>();

        Assert.NotNull(answer);
        Assert.False(store.Holds("another-session", answer.Token));
        Assert.True(store.Holds(SessionId, answer.Token));
        Assert.False(store.TryTake("another-session", answer.Token, out _));
        Assert.True(store.TryTake(SessionId, answer.Token, out var value));
        Assert.False(store.Holds(SessionId, answer.Token));
        Assert.Equal("a large text", value);
        Assert.False(store.TryTake(SessionId, answer.Token, out _));
    }

    /// <summary>Staged command keys are held to the element limit a value is, counted before any is built.</summary>
    [Fact]
    public async Task StagedCommandKeysPastTheElementLimitAreRefused()
    {
        await WebTestHostStart.StartAsync(_app, SessionSecret);

        WebValueStagingStore store = _app.Services.GetRequiredService<WebValueStagingStore>();

        using HttpResponseMessage many = await PostAsync("[1,\"b\",3]", SessionSecret);
        using HttpResponseMessage few = await PostAsync("[1,\"b\"]", SessionSecret);

        StageAnswer? past = await many.Content.ReadFromJsonAsync<StageAnswer>(TestContext.Current.CancellationToken);
        StageAnswer? within = await few.Content.ReadFromJsonAsync<StageAnswer>(TestContext.Current.CancellationToken);

        Assert.NotNull(past);
        Assert.NotNull(within);
        _ = Assert.Throws<JsonException>(() => store.TryTakeParameters(SessionId, past.Token, maxElements: 2, out _));
        Assert.True(store.TryTakeParameters(SessionId, within.Token, maxElements: 2, out var parameters));
        Assert.Equal<object?>([1, "b"], parameters);
    }

    [Fact]
    public async Task RefusesABodyLongerThanTheLimit()
    {
        await WebTestHostStart.StartAsync(_app, SessionSecret);

        using HttpResponseMessage response = await PostAsync($"\"{new string('x', (int)MaxValueSize)}\"", SessionSecret);

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
    }

    /// <summary>The session's staged values share one allowance, and a value taken gives its bytes back.</summary>
    [Fact]
    public async Task RefusesAValuePastTheSessionsStagedLimitUntilOneIsTaken()
    {
        await WebTestHostStart.StartAsync(_app, SessionSecret);

        var json = $"\"{new string('x', 48)}\"";

        using HttpResponseMessage first = await PostAsync(json, SessionSecret);
        using HttpResponseMessage second = await PostAsync(json, SessionSecret);
        using HttpResponseMessage crossing = await PostAsync(json, SessionSecret);

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, crossing.StatusCode);
        Assert.Equal("application/problem+json", crossing.Content.Headers.ContentType?.MediaType);

        StageAnswer? answer = await first.Content.ReadFromJsonAsync<StageAnswer>(TestContext.Current.CancellationToken);

        Assert.NotNull(answer);
        Assert.True(_app.Services.GetRequiredService<WebValueStagingStore>().TryTake(SessionId, answer.Token, out _));

        using HttpResponseMessage fitting = await PostAsync(json, SessionSecret);

        Assert.Equal(HttpStatusCode.OK, fitting.StatusCode);
    }

    [Fact]
    public async Task RefusesARequestWithoutASession()
    {
        await WebTestHostStart.StartAsync(_app, SessionSecret);

        using HttpResponseMessage response = await PostAsync("\"text\"", sessionSecret: null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task RefusesACrossSiteRequest()
    {
        await WebTestHostStart.StartAsync(_app, SessionSecret);

        using HttpResponseMessage response = await PostAsync("\"text\"", SessionSecret, crossSite: true);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task RefusesABodyThatIsNotJson()
    {
        await WebTestHostStart.StartAsync(_app, SessionSecret);

        using HttpResponseMessage response = await PostAsync("{not json", SessionSecret);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    /// <summary>
    /// A server value goes once every tab it was sent to has read it, each read its own: one tab fetching twice — a retry, a
    /// reconnect — does not spend another's, and a read naming no tab spends nothing.
    /// </summary>
    [Fact]
    public async Task ServesAStagedServerValueToEveryTabItWentTo()
    {
        await WebTestHostStart.StartAsync(_app, SessionSecret);

        WebValueStagingStore store = _app.Services.GetRequiredService<WebValueStagingStore>();

        Assert.True(store.TryStageOutgoing(SessionId, Encoding.UTF8.GetBytes("\"a large text\""), ["tab-a", "tab-b"], attachOf: null, out var token));

        using HttpResponseMessage another = await GetAsync(token, "another-session", "tab-a");
        using HttpResponseMessage first = await GetAsync(token, SessionSecret, "tab-a");
        using HttpResponseMessage again = await GetAsync(token, SessionSecret, "tab-a");
        using HttpResponseMessage unnamed = await GetAsync(token, SessionSecret, instance: null);
        using HttpResponseMessage second = await GetAsync(token, SessionSecret, "tab-b");
        using HttpResponseMessage spent = await GetAsync(token, SessionSecret, "tab-a");

        Assert.Equal(HttpStatusCode.Unauthorized, another.StatusCode);
        Assert.Equal("\"a large text\"", await first.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
        Assert.Equal(HttpStatusCode.OK, unnamed.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, spent.StatusCode);
    }

    /// <summary>Medium outgoing payloads up to 64 KB ride the hub inline without an extra HTTP GET round trip; larger ones stage.</summary>
    [Fact]
    public void AnOutgoingValueBelowSixtyFourKilobytesTravelsInline()
    {
        JsonHubProtocolOptions protocol = new();
        WebHubProtocol.Configure(protocol);
        WebValueStagingStore store = new(Options.Create(new UIValueOptions()), Options.Create(protocol), TimeProvider.System);
        WebOutgoingValues outgoing = new(store, Options.Create(protocol));
        var medium = new string('x', 32 * 1024);
        var large = new string('x', WebOutgoingValues.LargeValueBytes);

        ServerValueUIUpdate inlineUpdate = Assert.IsType<ServerValueUIUpdate>(Assert.Single(outgoing.Stage(new ServerChangeSet { Updates = [new ServerValueUIUpdate { Address = new(new UIComponentId(1), "Value"), Value = medium }] }, SessionId, ["tab-a"]).Updates));

        Assert.Null(inlineUpdate.ValueToken);
        Assert.Equal(0, store.Count);

        ServerValueUIUpdate stagedUpdate = Assert.IsType<ServerValueUIUpdate>(Assert.Single(outgoing.Stage(new ServerChangeSet { Updates = [new ServerValueUIUpdate { Address = new(new UIComponentId(1), "Value"), Value = large }] }, SessionId, ["tab-a"]).Updates));

        Assert.NotNull(stagedUpdate.ValueToken);
        Assert.Equal(1, store.Count);
    }

    /// <summary>The server's values have an allowance of their own; one past it travels inline rather than staged.</summary>
    [Fact]
    public void AnOutgoingValuePastItsAllowanceTravelsInline()
    {
        JsonHubProtocolOptions protocol = new();
        WebHubProtocol.Configure(protocol);
        var large = new string('x', WebOutgoingValues.LargeValueBytes);
        WebValueStagingStore store = new(Options.Create(new UIValueOptions { MaxOutgoingStagedBytesPerSession = WebOutgoingValues.LargeValueBytes + Entry + 2 }), Options.Create(protocol), TimeProvider.System);
        WebOutgoingValues outgoing = new(store, Options.Create(protocol));
        ServerChangeSet changes = new() { Updates = [new ServerValueUIUpdate { Address = new(new UIComponentId(1), "Value"), Value = large }] };

        ServerValueUIUpdate staged = Assert.IsType<ServerValueUIUpdate>(Assert.Single(outgoing.Stage(changes, SessionId, ["tab-a"]).Updates));
        ServerValueUIUpdate inline = Assert.IsType<ServerValueUIUpdate>(Assert.Single(outgoing.Stage(changes, SessionId, ["tab-a"]).Updates));

        Assert.NotNull(staged.ValueToken);
        Assert.Null(inline.ValueToken);
        Assert.Equal(JsonSerializer.Serialize(large, protocol.PayloadSerializerOptions), JsonSerializer.Serialize(inline.Value, protocol.PayloadSerializerOptions));
        Assert.Equal(1, store.Count);

        // Read by its one tab, the first gives its bytes back.
        Assert.True(store.TryRead(SessionId, staged.ValueToken, "tab-a", out _));
        Assert.NotNull(Assert.IsType<ServerValueUIUpdate>(Assert.Single(outgoing.Stage(changes, SessionId, ["tab-a"]).Updates)).ValueToken);
    }

    /// <summary>A connection's attach replaces the one before it: N attaches of one connection hold one snapshot's values.</summary>
    [Fact]
    public void AnAttachLetsGoOfWhatTheConnectionsLastAttachStaged()
    {
        JsonHubProtocolOptions protocol = new();
        WebHubProtocol.Configure(protocol);
        WebValueStagingStore store = new(Options.Create(new UIValueOptions()), Options.Create(protocol), TimeProvider.System);
        WebOutgoingValues outgoing = new(store, Options.Create(protocol));
        ServerChangeSet changes = new() { Updates = [new ServerValueUIUpdate { Address = new(new UIComponentId(1), "Value"), Value = new string('x', 100 * 1024) }] };

        for (var i = 0; i < 20; i++)
            _ = outgoing.StageAttach(changes, SessionId, "connection-1");

        _ = outgoing.StageAttach(changes, SessionId, "connection-2");

        Assert.Equal(2, store.Count);

        store.ReleaseAttach("connection-1");
        store.ReleaseAttach("connection-2");

        Assert.Equal(0, store.Count);
    }

    /// <summary>A one-byte value still holds an entry, so it counts one: bytes alone left such values free.</summary>
    [Fact]
    public async Task EveryStagedValueIsChargedItsEntry()
    {
        await WebTestHostStart.StartAsync(_app, SessionSecret);

        using HttpResponseMessage first = await PostAsync("0", SessionSecret);
        using HttpResponseMessage second = await PostAsync("0", SessionSecret);
        using HttpResponseMessage third = await PostAsync("0", SessionSecret);

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, third.StatusCode);
    }

    /// <summary>Expiry is swept off a queue in staging order: what expired goes, what is younger stays, each giving its bytes back.</summary>
    [Fact]
    public void ExpiryTakesTheOlderValuesAndLeavesTheYounger()
    {
        ManualTime time = new();
        WebValueStagingStore store = CreateStore(new UIValueOptions { StagingRetention = TimeSpan.FromMinutes(2) }, time);
        string older;
        string younger;

        using (WebSessionAllowance.Claim claim = store.Open(SessionId))
            older = store.Stage(claim, Encoding.UTF8.GetBytes("\"older\""));

        time.Advance(TimeSpan.FromMinutes(1));

        using (WebSessionAllowance.Claim claim = store.Open(SessionId))
            younger = store.Stage(claim, Encoding.UTF8.GetBytes("\"younger\""));

        time.Advance(TimeSpan.FromSeconds(90));

        // Opening a claim is what sweeps.
        store.Open(SessionId).Dispose();

        Assert.Equal(1, store.Count);

        Assert.False(store.Holds(SessionId, older));
        Assert.True(store.TryTake(SessionId, younger, out var value));
        Assert.Equal("younger", value);
    }

    [Fact]
    public void OutgoingChangeSetStagesOnlyItsLargeValues()
    {
        JsonHubProtocolOptions protocol = new();
        WebHubProtocol.Configure(protocol);
        WebValueStagingStore store = new(Options.Create(new UIValueOptions()), Options.Create(protocol), TimeProvider.System);
        WebOutgoingValues outgoing = new(store, Options.Create(protocol));
        var large = new string('x', WebOutgoingValues.LargeValueBytes);
        ServerChangeSet small = new() { Updates = [new ServerValueUIUpdate { Address = new(new UIComponentId(1), "Value"), Value = "short" }] };
        ServerChangeSet changes = new()
        {
            Updates =
            [
                new ServerValueUIUpdate { Address = new(new UIComponentId(1), "Value"), Value = large },
                new ServerValueUIUpdate { Address = new(new UIComponentId(2), "Title"), Value = 42 },
                new ServerValueUIUpdate { Address = new(new UIComponentId(3), "Document"), Value = new Dictionary<string, object?> { ["nodes"] = new[] { 1, 2 }, ["name"] = "sheet" } }
            ]
        };

        ServerChangeSet staged = outgoing.Stage(changes, SessionId, ["tab-a"]);
        ServerValueUIUpdate first = Assert.IsType<ServerValueUIUpdate>(staged.Updates[0]);
        ServerValueUIUpdate third = Assert.IsType<ServerValueUIUpdate>(staged.Updates[2]);

        Assert.Same(small, outgoing.Stage(small, SessionId, ["tab-a"]));
        Assert.Null(first.Value);
        Assert.NotNull(first.ValueToken);
        Assert.Same(changes.Updates[1], staged.Updates[1]);
        Assert.True(store.TryRead(SessionId, first.ValueToken, "tab-a", out var json));
        Assert.Equal(large, JsonSerializer.Deserialize<string>(json));

        // A measured value that stayed small goes on as the bytes it was measured by, and the hub writes the same JSON for it.
        _ = Assert.IsType<WebRawJsonValue>(third.Value);
        Assert.Null(third.ValueToken);
        Assert.Equal(
            JsonSerializer.Serialize(changes.Updates[2], protocol.PayloadSerializerOptions),
            JsonSerializer.Serialize(staged.Updates[2], protocol.PayloadSerializerOptions)
        );
    }

    /// <summary>A background command's pushed result keeps its request id through staging, and an ordinary one carries neither field.</summary>
    [Fact]
    public void OutgoingCommandResultKeepsItsRequestIdAndSendsNoDefaults()
    {
        JsonHubProtocolOptions protocol = new();
        WebHubProtocol.Configure(protocol);
        WebValueStagingStore store = new(Options.Create(new UIValueOptions()), Options.Create(protocol), TimeProvider.System);
        WebOutgoingValues outgoing = new(store, Options.Create(protocol));
        ServerChangeSet large = new() { Updates = [new ServerValueUIUpdate { Address = new(new UIComponentId(1), "Value"), Value = new string('x', WebOutgoingValues.LargeValueBytes) }] };

        UICommandExecutionResult pushed = outgoing.Stage(new UICommandExecutionResult { Command = UICommandResult.Ok(), Changes = large, RequestId = 3 }, SessionId, ["tab-a"]);
        UICommandExecutionResult ordinary = new() { Command = UICommandResult.Ok(), Changes = ServerChangeSet.Empty };
        UICommandExecutionResult accepted = new() { Command = UICommandResult.Ok(), Changes = ServerChangeSet.Empty, Accepted = true };

        Assert.NotSame(large, pushed.Changes);
        Assert.Equal(3, pushed.RequestId);
        Assert.Contains("\"requestId\":3", JsonSerializer.Serialize(pushed, protocol.PayloadSerializerOptions), StringComparison.Ordinal);
        Assert.Contains("\"accepted\":true", JsonSerializer.Serialize(accepted, protocol.PayloadSerializerOptions), StringComparison.Ordinal);

        var json = JsonSerializer.Serialize(ordinary, protocol.PayloadSerializerOptions);

        Assert.DoesNotContain("accepted", json, StringComparison.Ordinal);
        Assert.DoesNotContain("requestId", json, StringComparison.Ordinal);
        Assert.DoesNotContain("completion", json, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void StagedValueExpires()
    {
        ManualTime time = new();
        WebValueStagingStore store = CreateStore(new UIValueOptions { StagingRetention = TimeSpan.FromMinutes(2) }, time);
        string token;

        using (WebSessionAllowance.Claim claim = store.Open(SessionId))
            token = store.Stage(claim, Encoding.UTF8.GetBytes("\"text\""));

        time.Advance(TimeSpan.FromMinutes(3));

        Assert.False(store.TryTake(SessionId, token, out _));
    }

    [Fact]
    public void ExpiredValueGivesItsBytesBack()
    {
        ManualTime time = new();
        WebValueStagingStore store = CreateStore(new UIValueOptions { MaxStagedBytesPerSession = 10 }, time);

        using (WebSessionAllowance.Claim claim = store.Open(SessionId))
        {
            Assert.True(claim.TryReserve(10));
            _ = store.Stage(claim, Encoding.UTF8.GetBytes("\"text\""));
        }

        using (WebSessionAllowance.Claim held = store.Open(SessionId))
            Assert.Equal(0, held.Remaining);

        time.Advance(TimeSpan.FromMinutes(3));

        using WebSessionAllowance.Claim after = store.Open(SessionId);

        Assert.Equal(10, after.Remaining);
    }

    /// <summary>A sibling subdomain is sent the session's cookie too: only the page's own origin may stage a value.</summary>
    [Theory]
    [InlineData("same-site", HttpStatusCode.Forbidden)]
    [InlineData("same-origin", HttpStatusCode.OK)]
    [InlineData("none", HttpStatusCode.OK)]
    public async Task OnlyTheSameOriginMayStage(string fetchSite, HttpStatusCode expected)
    {
        await WebTestHostStart.StartAsync(_app, SessionSecret);

        using HttpResponseMessage response = await PostAsync("\"text\"", SessionSecret, fetchSite: fetchSite);

        Assert.Equal(expected, response.StatusCode);
    }

    /// <summary>A text/plain body is a request any page may send without a preflight, so the endpoint takes JSON alone.</summary>
    [Fact]
    public async Task RefusesABodyThatIsNotDeclaredJson()
    {
        await WebTestHostStart.StartAsync(_app, SessionSecret);

        using HttpResponseMessage response = await PostAsync("\"text\"", SessionSecret, mediaType: "text/plain");

        Assert.Equal(HttpStatusCode.UnsupportedMediaType, response.StatusCode);
    }

    /// <summary>
    /// Every session's staged values share one process-wide limit, past which the server is full: 503, whatever the session has left.
    /// </summary>
    [Fact]
    public async Task RefusesAValuePastTheProcessWideLimitAsUnavailable()
    {
        await WebTestHostStart.StartAsync(_app, SessionSecret);
        await WebTestHostStart.SeedSessionAsync(_app, OtherSessionSecret);

        var json = $"\"{new string('x', 48)}\"";

        using HttpResponseMessage first = await PostAsync(json, SessionSecret);
        using HttpResponseMessage second = await PostAsync(json, OtherSessionSecret);
        using HttpResponseMessage crossing = await PostAsync(json, OtherSessionSecret);

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, crossing.StatusCode);

        StageAnswer? answer = await first.Content.ReadFromJsonAsync<StageAnswer>(TestContext.Current.CancellationToken);

        Assert.NotNull(answer);
        Assert.True(_app.Services.GetRequiredService<WebValueStagingStore>().TryTake(SessionId, answer.Token, out _));

        using HttpResponseMessage fitting = await PostAsync(json, OtherSessionSecret);

        Assert.Equal(HttpStatusCode.OK, fitting.StatusCode);
    }

    /// <summary>A declared length is a claim, not bytes: the buffer it presizes stays small until the body actually arrives.</summary>
    [Theory]
    [InlineData(null, 0)]
    [InlineData(0L, 0)]
    [InlineData(100L, 100)]
    [InlineData(16L * 1024 * 1024, WebValueEndpoint.MaxPresizeBytes)]
    [InlineData(long.MaxValue, WebValueEndpoint.MaxPresizeBytes)]
    public void DeclaredLengthPresizesNoMoreThanTheCap(long? contentLength, int expected)
        => Assert.Equal(expected, WebValueEndpoint.InitialCapacity(contentLength));

    [Fact]
    public void LargeOutgoingCollectionChangesAreStagedViaItemsToken()
    {
        JsonHubProtocolOptions protocol = new();
        WebHubProtocol.Configure(protocol);
        WebValueStagingStore store = new(Options.Create(new UIValueOptions()), Options.Create(protocol), TimeProvider.System);
        WebOutgoingValues outgoing = new(store, Options.Create(protocol));
        var payload = new string('z', WebOutgoingValues.LargeValueBytes);
        ServerChangeSet changes = new()
        {
            Updates =
            [
                new ServerCollectionChangeUIUpdate
                {
                    Action = CollectionUpdateAction.Insert,
                    Component = new(new UIComponentId(12)),
                    Items = [new ServerCollectionItemChange { Key = "k1", Item = payload }]
                }
            ]
        };

        ServerCollectionChangeUIUpdate staged = Assert.IsType<ServerCollectionChangeUIUpdate>(Assert.Single(outgoing.Stage(changes, SessionId, ["tab-a"]).Updates));

        Assert.NotNull(staged.ItemsToken);
        Assert.Empty(staged.Items);
        staged.Validate();
        Assert.True(store.TryRead(SessionId, staged.ItemsToken, "tab-a", out var json));
        Assert.Contains(payload, Encoding.UTF8.GetString(json), StringComparison.Ordinal);
    }

    [Fact]
    public void ANegativeProcessWideLimitIsRefused()
        => Assert.Throws<InvalidOperationException>(() => CreateStore(new UIValueOptions { MaxStagedBytesTotal = -1 }, TimeProvider.System));

    [Fact]
    public async Task GzipCompressedValuesStageAndEnforceDecompressedLimits()
    {
        await WebTestHostStart.StartAsync(_app, SessionSecret);

        var validPayload = new string('a', 48);
        using HttpResponseMessage accepted = await PostEncodedAsync(JsonSerializer.SerializeToUtf8Bytes(validPayload), "gzip", compress: true);
        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);

        StageAnswer? answer = await accepted.Content.ReadFromJsonAsync<StageAnswer>(TestContext.Current.CancellationToken);
        WebValueStagingStore store = _app.Services.GetRequiredService<WebValueStagingStore>();
        Assert.NotNull(answer);
        Assert.True(store.TryTake(SessionId, answer.Token, out var taken));
        Assert.Equal(validPayload, taken);

        // Compressed wire bytes are under MaxValueSize (64 B), while decompressed JSON (202 B) exceeds it.
        var bombPayload = new string('a', 200);
        using HttpResponseMessage oversized = await PostEncodedAsync(JsonSerializer.SerializeToUtf8Bytes(bombPayload), "gzip", compress: true);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, oversized.StatusCode);

        using HttpResponseMessage unsupported = await PostEncodedAsync(Encoding.UTF8.GetBytes("\"ok\""), "br", compress: false);
        Assert.Equal(HttpStatusCode.UnsupportedMediaType, unsupported.StatusCode);

        using HttpResponseMessage corrupted = await PostEncodedAsync([0x01, 0x02, 0x03], "gzip", compress: false);
        Assert.Equal(HttpStatusCode.BadRequest, corrupted.StatusCode);
    }

    [Fact]
    public void MoveAndRemoveSessionMigrateIncomingAndOutgoingTokensAndReleaseAllowances()
    {
        ManualTime clock = new();
        const long Limit = Entry + 64;
        WebValueStagingStore store = CreateStore(
            new UIValueOptions
            {
                MaxValueSize = 64,
                MaxStagedBytesPerSession = Limit,
                MaxStagedBytesTotal = Limit,
                MaxOutgoingStagedBytesPerSession = Limit,
                MaxOutgoingStagedBytesTotal = Limit
            },
            clock
        );

        var incomingBytes = Encoding.UTF8.GetBytes("\"migrated-in\"");
        string incomingToken;
        using (WebSessionAllowance.Claim claim = store.Open("old-session"))
        {
            Assert.True(claim.TryReserve(incomingBytes.LongLength + Entry));
            incomingToken = store.Stage(claim, incomingBytes);
        }

        var outgoingBytes = Encoding.UTF8.GetBytes("\"migrated-out\"");
        Assert.True(store.TryStageOutgoing("old-session", outgoingBytes, ["tab-1"], attachOf: null, out var outgoingToken));

        store.MoveSession("old-session", "new-session");

        Assert.False(store.Holds("old-session", incomingToken));
        Assert.True(store.Holds("new-session", incomingToken));
        Assert.False(store.TryRead("old-session", outgoingToken, "tab-1", out _));

        // Quota moved to new-session: staging another 50-byte payload under new-session exceeds Limit until new-session consumes or ends.
        using (WebSessionAllowance.Claim overClaim = store.Open("new-session"))
            Assert.False(overClaim.TryReserve(50 + Entry));

        Assert.False(store.TryStageOutgoing("new-session", Encoding.UTF8.GetBytes(new string('q', 50)), ["tab-1"], attachOf: null, out _));

        Assert.True(store.TryTake("new-session", incomingToken, out var takenIncoming));
        Assert.Equal("migrated-in", takenIncoming);

        Assert.True(store.TryRead("new-session", outgoingToken, "tab-1", out var readOutgoing));
        Assert.Equal("\"migrated-out\"", Encoding.UTF8.GetString(readOutgoing));
        Assert.Equal(0, store.Count);

        // Removing an ended session purges remaining tokens and returns total process-wide reserved bytes to zero.
        string endedIncomingToken;
        using (WebSessionAllowance.Claim endedClaim = store.Open("ended-session"))
        {
            Assert.True(endedClaim.TryReserve(incomingBytes.LongLength + Entry));
            endedIncomingToken = store.Stage(endedClaim, incomingBytes);
        }

        Assert.True(store.TryStageOutgoing("ended-session", outgoingBytes, ["tab-2"], attachOf: null, out var endedOutgoingToken));
        Assert.Equal(2, store.Count);

        store.RemoveSession("ended-session");
        Assert.Equal(0, store.Count);
        Assert.Equal(0, store.Size);
        Assert.False(store.Holds("ended-session", endedIncomingToken));
        Assert.False(store.TryRead("ended-session", endedOutgoingToken, "tab-2", out _));

        // Another session can immediately reserve the full process-wide Limit without leaked _totalReserved bytes.
        using (WebSessionAllowance.Claim freshClaim = store.Open("fresh-session"))
            Assert.True(freshClaim.TryReserve(50 + Entry));

        Assert.True(store.TryStageOutgoing("fresh-session", outgoingBytes, ["tab-3"], attachOf: null, out _));
    }

    private async Task<HttpResponseMessage> PostEncodedAsync(byte[] payload, string contentEncoding, bool compress)
    {
        var wireBytes = compress ? CompressGzip(payload) : payload;

        using HttpClient client = _app.GetTestClient();
        client.DefaultRequestHeaders.Add("Cookie", $"{WebTestHostStart.SessionCookieName(_app)}={SessionSecret}");

        using ByteArrayContent content = new(wireBytes);
        content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        content.Headers.ContentEncoding.Add(contentEncoding);

        return await client.PostAsync(new Uri(ValueRoute, UriKind.Relative), content, CancellationToken.None).ConfigureAwait(false);
    }

    private static byte[] CompressGzip(byte[] payload)
    {
        using MemoryStream output = new();

        using (GZipStream gzip = new(output, CompressionLevel.SmallestSize, leaveOpen: true))
            gzip.Write(payload, 0, payload.Length);

        return output.ToArray();
    }

    private static WebValueStagingStore CreateStore(UIValueOptions options, TimeProvider time)
    {
        JsonHubProtocolOptions protocol = new();
        WebHubProtocol.Configure(protocol);

        return new WebValueStagingStore(Options.Create(options), Options.Create(protocol), time);
    }

    private async Task<HttpResponseMessage> PostAsync(string json, string? sessionSecret, bool crossSite = false, string? fetchSite = null, string mediaType = "application/json")
    {
        using HttpClient client = _app.GetTestClient();

        if (sessionSecret is not null)
            client.DefaultRequestHeaders.Add("Cookie", $"{WebTestHostStart.SessionCookieName(_app)}={sessionSecret}");

        if (crossSite)
            client.DefaultRequestHeaders.Add("Sec-Fetch-Site", "cross-site");

        if (fetchSite is not null)
            client.DefaultRequestHeaders.Add("Sec-Fetch-Site", fetchSite);

        using StringContent content = new(json, Encoding.UTF8, mediaType);

        return await client.PostAsync(new Uri(ValueRoute, UriKind.Relative), content, CancellationToken.None).ConfigureAwait(false);
    }

    private async Task<HttpResponseMessage> GetAsync(string token, string sessionSecret, string? instance)
    {
        using HttpClient client = _app.GetTestClient();

        client.DefaultRequestHeaders.Add("Cookie", $"{WebTestHostStart.SessionCookieName(_app)}={sessionSecret}");

        var reader = instance is null ? string.Empty : $"?instance={Uri.EscapeDataString(instance)}";

        return await client.GetAsync(new Uri($"{ValueRoute}/{token}{reader}", UriKind.Relative), CancellationToken.None).ConfigureAwait(false);
    }

    public async ValueTask DisposeAsync()
        => await WebTestHostStart.StopAndDisposeAsync(_app).ConfigureAwait(false);

    private sealed record StageAnswer(string Token);

    private sealed class ManualTime : TimeProvider
    {
        private DateTimeOffset _now = DateTimeOffset.UtcNow;

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan by) => _now += by;
    }

    private sealed class TestUIStartup : UIStartupBase;

    private sealed class TestWebStartup : WebStartupBase<TestUIStartup>
    {
        protected override void ConfigureServices(IServiceCollection services)
            => services.Configure<UIValueOptions>(options =>
            {
                options.MaxValueSize = MaxValueSize;
                options.MaxStagedBytesPerSession = MaxStagedBytesPerSession;
                options.MaxStagedBytesTotal = MaxStagedBytesTotal;
            });
    }
}
