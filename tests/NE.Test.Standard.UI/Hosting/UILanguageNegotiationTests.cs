using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Application;
using NE.Standard.UI.Security;
using NE.Standard.UI.Sessions;
using NE.Standard.UI.Shell.Sessions;
using Xunit;

namespace NE.Test.Standard.UI.Hosting;

/// <summary>
/// A new session starts in the first language its client asks for that the translator has; a session that has one keeps it, and
/// an application in one language turns negotiation off.
/// </summary>
public sealed class UILanguageNegotiationTests
{
    [Theory]
    [InlineData(new[] { "fr-FR", "nl-BE", "en" }, "nl")]
    [InlineData(new[] { "DE" }, "de")]
    [InlineData(new[] { "de-AT", "nl" }, "de")]
    [InlineData(new[] { "fr" }, "en")]
    public async Task ANewSessionStartsInTheFirstLanguageTheTranslatorHas(string[] wanted, string expected)
    {
        (StoredUserSessionResolver resolver, _) = CreateResolver(negotiate: true);

        IUserSessionContext session = await resolver.ResolveAsync(InitData(sessionId: null, wanted), TestContext.Current.CancellationToken);

        Assert.Equal(expected, session.Language);
    }

    [Fact]
    public async Task NoLanguageAskedStartsInTheDefault()
    {
        (StoredUserSessionResolver resolver, _) = CreateResolver(negotiate: true);

        IUserSessionContext session = await resolver.ResolveAsync(InitData(sessionId: null, []), TestContext.Current.CancellationToken);

        Assert.Equal("en", session.Language);
    }

    [Fact]
    public async Task NegotiationTurnedOffStartsInTheDefault()
    {
        (StoredUserSessionResolver resolver, _) = CreateResolver(negotiate: false);

        IUserSessionContext session = await resolver.ResolveAsync(InitData(sessionId: null, ["nl"]), TestContext.Current.CancellationToken);

        Assert.Equal("en", session.Language);
    }

    [Fact]
    public async Task ASessionThatHasALanguageKeepsIt()
    {
        (StoredUserSessionResolver resolver, UserSessionMemoryStore store) = CreateResolver(negotiate: true);
        DateTime now = DateTime.UtcNow;

        await store.SaveAsync(new UserSessionState { SessionId = "known", Language = "de", CreatedAtUtc = now, LastSeenAtUtc = now }, TestContext.Current.CancellationToken);

        IUserSessionContext session = await resolver.ResolveAsync(InitData("known", ["nl"]), TestContext.Current.CancellationToken);

        Assert.Equal("de", session.Language);
    }

    private static (StoredUserSessionResolver Resolver, UserSessionMemoryStore Store) CreateResolver(bool negotiate)
    {
        ServiceCollection services = new();
        using ServiceProvider provider = services.BuildServiceProvider();

        UIApplicationBuilder builder = new();

        _ = builder.AddLocalizationSource(new Dictionary<string, IReadOnlyDictionary<string, string>>
        {
            ["nl"] = new Dictionary<string, string> { ["common.save"] = "Opslaan" },
            ["de"] = new Dictionary<string, string> { ["common.save"] = "Speichern" }
        });
        _ = builder.ConfigureLocalization(options => options.NegotiateLanguage = negotiate);

        UIApplication application = builder.Build(provider);
        UserSessionMemoryStore store = new();

        return (new StoredUserSessionResolver(store, application, new StandardUserClaimsMapper(application)), store);
    }

    private static UserSessionInitData InitData(string? sessionId, IReadOnlyList<string> languages)
        => new() { SessionId = sessionId, ConnectionId = "connection", ClientWindowId = "tab", Languages = languages };
}
