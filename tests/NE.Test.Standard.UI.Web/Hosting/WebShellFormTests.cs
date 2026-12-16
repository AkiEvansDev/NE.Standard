using System;
using System.IO;
using NE.Standard.UI.Abstractions.Styling.Theme;
using NE.Standard.UI.Web.Abstractions.Rendering;
using NE.Standard.UI.Web.Assets;
using NE.Standard.UI.Web.Hosting;
using Xunit;

namespace NE.Test.Standard.UI.Web.Hosting;

/// <summary>
/// The page's root is a form, so a password field with no FormId stands in a form beside its login, and each FormId is a hidden form
/// beside it; a submission is a no-op of the <c>dialog</c> method, never a navigation carrying the fields, and the browser's own
/// checks stay off.
/// </summary>
public sealed class WebShellFormTests
{
    [Fact]
    public void ThePagesRootIsAFormThatSubmitsNowhere()
    {
        var html = WebShellRenderer.Render(new WebShellContext
        {
            ThemeMode = null,
            Theme = UIThemeDefaults.Default,
            Assets = [StandardWebAssetDescriptors.Css]
        });
        var body = html[html.IndexOf("<body", StringComparison.Ordinal)..];
        var root = body[body.IndexOf("<form", StringComparison.Ordinal)..body.IndexOf('>', body.IndexOf("<form", StringComparison.Ordinal), StringComparison.Ordinal)];

        Assert.Contains("data-ui-root", root, StringComparison.Ordinal);
        Assert.Contains("method=\"dialog\"", root, StringComparison.Ordinal);
        Assert.Contains("novalidate", root, StringComparison.Ordinal);
        Assert.Equal(1, CountOf(html, "<form"));
    }

    /// <summary>The whole page is no form to a screen reader: an unnamed form landmark would open its list of landmarks.</summary>
    [Fact]
    public void ThePagesRootFormIsNoLandmark()
    {
        var html = WebShellRenderer.Render(new WebShellContext
        {
            ThemeMode = null,
            Theme = UIThemeDefaults.Default,
            Assets = [StandardWebAssetDescriptors.Css]
        });
        var body = html[html.IndexOf("<body", StringComparison.Ordinal)..];
        var root = body[body.IndexOf("<form", StringComparison.Ordinal)..body.IndexOf('>', body.IndexOf("<form", StringComparison.Ordinal), StringComparison.Ordinal)];

        Assert.Contains("role=\"none\"", root, StringComparison.Ordinal);
    }

    [Fact]
    public void EachFormIdIsAHiddenFormBesideTheRoot()
    {
        var html = WebShellRenderer.Render(new WebShellContext
        {
            ThemeMode = null,
            Theme = UIThemeDefaults.Default,
            Assets = [StandardWebAssetDescriptors.Css],
            FormIds = ["profile", "sign in"]
        });
        var rootEnd = html.IndexOf("</form>", html.IndexOf(WebAttributes.Root, StringComparison.Ordinal), StringComparison.Ordinal);
        var holder = html.IndexOf($"<div {WebAttributes.FormsHolder} hidden>", StringComparison.Ordinal);

        Assert.True(holder > rootEnd, "The forms stand inside the root's form, where the parser drops them.");
        Assert.Contains("<form id=\"ui-form-profile\" method=\"dialog\" novalidate></form>", html[holder..], StringComparison.Ordinal);
        Assert.Contains("<form id=\"ui-form-sign_in\" method=\"dialog\" novalidate></form>", html[holder..], StringComparison.Ordinal);
        Assert.Equal(3, CountOf(html, "<form"));
    }

    [Fact]
    public void APageWithNoFormIdHasNoFormsHolder()
    {
        var html = WebShellRenderer.Render(new WebShellContext
        {
            ThemeMode = null,
            Theme = UIThemeDefaults.Default,
            Assets = [StandardWebAssetDescriptors.Css]
        });

        Assert.DoesNotContain(WebAttributes.FormsHolder, html, StringComparison.Ordinal);
    }

    /// <summary>The form's id and the operation a bound FormId patches through are one spelling on both sides.</summary>
    [Fact]
    public void TheClientNamesAFormAsTheServerDoes()
    {
        var client = Path.Combine(RepositoryPaths.Root(), "src", "Platforms", "Web", "NE.Standard.UI.Web", "Client", "src", "updates");
        var owner = File.ReadAllText(Path.Combine(client, "form-owner.ts"));
        var registry = File.ReadAllText(Path.Combine(client, "dom-operation-registry.ts"));

        Assert.Contains($"FormOwnerOperationKind = \"{WebForms.OwnerOperationKind}\"", owner, StringComparison.Ordinal);
        Assert.Contains($"FormElementIdPrefix = \"{WebForms.ElementId("x")[..^1]}\"", owner, StringComparison.Ordinal);
        Assert.Contains(@"formId.replace(/[ \t\n\f\r]/g, ""_"")", owner, StringComparison.Ordinal);
        Assert.Equal("ui-form-a_b_c_d_e_f", WebForms.ElementId("a b\tc\nd\fe\rf"));
        Assert.Contains("this.register(FormOwnerOperationKind,", registry, StringComparison.Ordinal);
    }

    private static int CountOf(string text, string value)
    {
        var count = 0;

        for (var at = text.IndexOf(value, StringComparison.Ordinal); at >= 0; at = text.IndexOf(value, at + value.Length, StringComparison.Ordinal))
            count++;

        return count;
    }
}
