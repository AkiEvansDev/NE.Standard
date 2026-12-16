using System;
using System.Collections.Frozen;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Application;
using NE.Standard.UI.Primitives.Security;
using NE.Standard.UI.Security;
using NE.Standard.UI.Sessions;
using NE.Standard.UI.Shell.Sessions;
using Xunit;

namespace NE.Test.Standard.UI.Hosting;

/// <summary>The seam between the host's authentication and this framework's authorization, as <c>IdentitySource</c> sets it.</summary>
public sealed class UserClaimsMappingTests
{
    [Fact]
    public void MapperShouldReadRolesAndPermissionsFromThePrincipal()
    {
        StandardUserClaimsMapper mapper = new(BuildApplication(UIIdentitySource.Claims));

        UserClaimsIdentity identity = mapper.Map(CreatePrincipal("user-7", roles: ["admin", "member"], permissions: ["reports.view"]));

        Assert.True(identity.IsAuthenticated);
        Assert.Equal("user-7", identity.UserId);
        Assert.Contains("admin", identity.Roles);
        Assert.Contains("member", identity.Roles);
        Assert.Contains("reports.view", identity.Permissions);
    }

    [Fact]
    public void MapperShouldTreatAnUnauthenticatedPrincipalAsAnonymous()
    {
        StandardUserClaimsMapper mapper = new(BuildApplication(UIIdentitySource.Claims));

        UserClaimsIdentity identity = mapper.Map(new ClaimsPrincipal(new ClaimsIdentity()));

        Assert.False(identity.IsAuthenticated);
        Assert.Empty(identity.Roles);
    }

    [Fact]
    public async Task ResolverShouldAdoptThePrincipalUnderTheClaimsIdentitySource()
    {
        (StoredUserSessionResolver resolver, UserSessionMemoryStore store) = CreateResolver(UIIdentitySource.Claims);

        await store.SaveAsync(CreateStoredSession("known"), TestContext.Current.CancellationToken);

        IUserSessionContext resolved = await resolver.ResolveAsync(
            InitData("known", CreatePrincipal("user-7", roles: ["admin"], permissions: ["reports.export"])),
            TestContext.Current.CancellationToken
        );

        Assert.True(resolved.IsAuthenticated);
        Assert.Equal("user-7", resolved.UserId);
        Assert.Contains("admin", resolved.Roles);
        Assert.Contains("reports.export", resolved.Permissions);
    }

    /// <summary>A revocation in the identity provider has to reach the session, not only an addition.</summary>
    [Fact]
    public async Task ResolverShouldDropIdentityWhenThePrincipalIsNoLongerAuthenticated()
    {
        (StoredUserSessionResolver resolver, UserSessionMemoryStore store) = CreateResolver(UIIdentitySource.Claims);

        await store.SaveAsync(
            CreateStoredSession("known") with
            {
                IsAuthenticated = true,
                UserId = "user-7",
                Roles = FrozenSet.ToFrozenSet(["admin"], StringComparer.Ordinal)
            },
            TestContext.Current.CancellationToken
        );

        IUserSessionContext resolved = await resolver.ResolveAsync(
            InitData("known", new ClaimsPrincipal(new ClaimsIdentity())),
            TestContext.Current.CancellationToken
        );

        Assert.False(resolved.IsAuthenticated);
        Assert.Null(resolved.UserId);
        Assert.Empty(resolved.Roles);
    }

    /// <summary>Under the default source the application owns the session, so a platform principal must not sign anyone in.</summary>
    [Fact]
    public async Task ResolverShouldIgnoreThePrincipalUnderTheSessionIdentitySource()
    {
        (StoredUserSessionResolver resolver, UserSessionMemoryStore store) = CreateResolver(UIIdentitySource.Session);

        await store.SaveAsync(CreateStoredSession("known"), TestContext.Current.CancellationToken);

        IUserSessionContext resolved = await resolver.ResolveAsync(
            InitData("known", CreatePrincipal("user-7", roles: ["admin"], permissions: [])),
            TestContext.Current.CancellationToken
        );

        Assert.False(resolved.IsAuthenticated);
        Assert.Empty(resolved.Roles);
    }

    private static ClaimsPrincipal CreatePrincipal(string userId, string[] roles, string[] permissions)
    {
        ClaimsIdentity identity = new(authenticationType: "test", nameType: ClaimTypes.Name, roleType: ClaimTypes.Role);

        identity.AddClaim(new Claim(ClaimTypes.NameIdentifier, userId));

        foreach (var role in roles)
            identity.AddClaim(new Claim(ClaimTypes.Role, role));

        foreach (var permission in permissions)
            identity.AddClaim(new Claim("permission", permission));

        return new ClaimsPrincipal(identity);
    }

    private static (StoredUserSessionResolver Resolver, UserSessionMemoryStore Store) CreateResolver(UIIdentitySource source)
    {
        UIApplication application = BuildApplication(source);
        UserSessionMemoryStore store = new();

        return (new StoredUserSessionResolver(store, application, new StandardUserClaimsMapper(application)), store);
    }

    private static UIApplication BuildApplication(UIIdentitySource source)
    {
        ServiceCollection services = new();
        using ServiceProvider provider = services.BuildServiceProvider();

        UIApplicationBuilder builder = new();

        _ = builder.ConfigureSecurity(security => security.IdentitySource = source);

        return builder.Build(provider);
    }

    private static UserSessionInitData InitData(string sessionId, ClaimsPrincipal principal)
        => new() { SessionId = sessionId, ConnectionId = "connection", ClientWindowId = "tab", Principal = principal };

    private static UserSessionState CreateStoredSession(string sessionId)
        => new()
        {
            SessionId = sessionId,
            Language = "en",
            CreatedAtUtc = DateTime.UtcNow,
            LastSeenAtUtc = DateTime.UtcNow
        };
}
