using System.Threading.Tasks;
using DemoApp;
using DemoApp.Controllers.Screens;
using NE.Standard.UI.Client;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Testing;
using Xunit;

namespace NE.Test.DemoApp.Screens;

/// <summary>The sign-up: the browser's rules on its fields hold a submit back, and the server says what only it knows.</summary>
public sealed class SignUpScreenTests
{
    [Fact]
    public async Task AnInvalidEmailShowsTheRuleAndTheSubmitIsRefused()
    {
        await using UITestApp app = UITestApp.Create<DemoAppStartup>();
        UITestPage page = await app.OpenAsync("/screens/sign-up", cancellationToken: TestContext.Current.CancellationToken);
        UIClientComponent email = page.ComponentBoundTo(nameof(SignUpController.Email));

        _ = await email.SetValueAsync("not-an-email", TestContext.Current.CancellationToken);
        UIClientCommandResult submit = await page.ComponentNamed("Create account").ClickAsync(TestContext.Current.CancellationToken);

        Assert.Equal("That does not look like an email address.", email.ValidationMessage);
        Assert.False(submit.Sent);
        Assert.Equal("Your name goes on what you send.", page.ComponentBoundTo(nameof(SignUpController.FullName)).ValidationMessage);
    }

    [Fact]
    public async Task TheCompanyPartShowsWhileTheSwitchIsOn()
    {
        await using UITestApp app = UITestApp.Create<DemoAppStartup>();
        UITestPage page = await app.OpenAsync("/screens/sign-up", cancellationToken: TestContext.Current.CancellationToken);
        UIClientComponent company = page.ComponentBoundTo(nameof(SignUpController.CompanyName));

        Assert.False(company.IsVisible);

        _ = await page.ComponentNamed("I'm signing up for a company").SetValueAsync(true, TestContext.Current.CancellationToken);

        Assert.True(company.IsVisible);
    }

    [Fact]
    public async Task AFilledFormIsSwappedForTheConfirmation()
    {
        await using UITestApp app = UITestApp.Create<DemoAppStartup>();
        UITestPage page = await app.OpenAsync("/screens/sign-up", cancellationToken: TestContext.Current.CancellationToken);

        await FillAsync(page, "robin@orvane.example");
        UIClientCommandResult submit = await page.ComponentNamed("Create account").ClickAsync(TestContext.Current.CancellationToken);

        Assert.True(submit.Succeeded);
        Assert.False(page.ComponentBoundTo(nameof(SignUpController.Email)).IsVisible);
        Assert.True(page.ComponentNamed("Check your inbox").IsVisible);
        Assert.Equal(UIVisibility.Visible, page.Controller<SignUpController>().DoneVisibility);
    }

    [Fact]
    public async Task ATakenAddressIsRefusedOnItsField()
    {
        await using UITestApp app = UITestApp.Create<DemoAppStartup>();
        UITestPage page = await app.OpenAsync("/screens/sign-up", cancellationToken: TestContext.Current.CancellationToken);

        await FillAsync(page, "ops@bramble.example");
        UIClientCommandResult submit = await page.ComponentNamed("Create account").ClickAsync(TestContext.Current.CancellationToken);

        Assert.Equal("There is already an account with that address. Sign in instead?", page.ComponentBoundTo(nameof(SignUpController.Email)).ValidationMessage);
        Assert.True(submit.Sent);
        Assert.True(page.ComponentNamed("Create account").IsVisible);
    }

    /// <summary>The password typed again is judged against the first in the browser, as either changes, and holds the submit back.</summary>
    [Fact]
    public async Task APasswordTypedAgainDifferentlyHoldsTheSubmitBack()
    {
        await using UITestApp app = UITestApp.Create<DemoAppStartup>();
        UITestPage page = await app.OpenAsync("/screens/sign-up", cancellationToken: TestContext.Current.CancellationToken);
        UIClientComponent again = page.ComponentBoundTo(nameof(SignUpController.PasswordAgain));

        await FillAsync(page, "robin@orvane.example");
        _ = await page.ComponentBoundTo(nameof(SignUpController.Password)).SetValueAsync("another horse battery", TestContext.Current.CancellationToken);
        UIClientCommandResult submit = await page.ComponentNamed("Create account").ClickAsync(TestContext.Current.CancellationToken);

        Assert.Equal("The two passwords differ.", again.ValidationMessage);
        Assert.False(submit.Sent);
    }

    private static async Task FillAsync(UITestPage page, string email)
    {
        _ = await page.ComponentBoundTo(nameof(SignUpController.FullName)).SetValueAsync("Robin Hale", TestContext.Current.CancellationToken).ConfigureAwait(true);
        _ = await page.ComponentBoundTo(nameof(SignUpController.Email)).SetValueAsync(email, TestContext.Current.CancellationToken).ConfigureAwait(true);
        _ = await page.ComponentBoundTo(nameof(SignUpController.Password)).SetValueAsync("correct horse battery", TestContext.Current.CancellationToken).ConfigureAwait(true);
        _ = await page.ComponentBoundTo(nameof(SignUpController.PasswordAgain)).SetValueAsync("correct horse battery", TestContext.Current.CancellationToken).ConfigureAwait(true);
        _ = await page.ComponentBoundTo(nameof(SignUpController.AcceptsTerms)).SetValueAsync(true, TestContext.Current.CancellationToken).ConfigureAwait(true);
    }
}
