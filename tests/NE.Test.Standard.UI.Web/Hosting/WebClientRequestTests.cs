using Microsoft.AspNetCore.Http;
using NE.Standard.UI.Server.Hosting;
using Xunit;

namespace NE.Test.Standard.UI.Web.Hosting;

/// <summary>What the web edge reads off a request's <c>Accept-Language</c>.</summary>
public sealed class WebClientRequestTests
{
    [Fact]
    public void TheMostWantedLanguageIsKeptWhereverTheClientWroteIt()
    {
        DefaultHttpContext http = new();

        http.Request.Headers.AcceptLanguage = "a1;q=0.1, a2;q=0.1, a3;q=0.1, a4;q=0.1, a5;q=0.1, a6;q=0.1, a7;q=0.1, a8;q=0.1, de;q=0.9, en";

        Assert.Equal(["en", "de", "a1", "a2", "a3", "a4", "a5", "a6"], WebClientRequest.ReadLanguages(http));
    }

    [Fact]
    public void ARefusedLanguageAndTheWildcardAreLeftOutAndOneQualityKeepsItsOrder()
    {
        DefaultHttpContext http = new();

        http.Request.Headers.AcceptLanguage = "fr;q=0.5, *, ru;q=0, en-GB;q=0.5, en";

        Assert.Equal(["en", "fr", "en-GB"], WebClientRequest.ReadLanguages(http));
    }
}
