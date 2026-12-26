using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Abstractions.Effects;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Client;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Components.Foundation.Inputs;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Primitives.Constants;
using NE.Standard.UI.Primitives.Interaction;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Shell.Controllers;
using NE.Standard.UI.Testing;
using NE.Test.Standard.UI.Hosting;
using Xunit;

namespace NE.Test.Standard.UI.Testing;

/// <summary>
/// A test page holds what the browser holds: a push waits behind a held edit until a discard, a refusal goes once the controller gives
/// its property again, a value past its bounds is the page's to refuse, and a refill keeps the rows it resends. The client's twins are
/// in <c>Client/tests</c>: <c>value-binding</c> (held), <c>validation-shown-value</c> (discard), <c>value-bounds</c> (refusal and
/// bounds), <c>collection-refill</c>.
/// </summary>
public sealed class UITestPageClientParityTests
{
    private const string Route = "/client-parity";

    [Fact]
    public async Task APushIntoAHeldFieldWaitsBehindTheEdit()
    {
        await using UITestApp app = CreateApp();
        UITestPage page = await OpenAsync(app);
        UIClientComponent editor = page.Component("editor");

        _ = await editor.SetValueAsync("draft", TestContext.Current.CancellationToken);
        _ = await page.Component("touch").ClickAsync(TestContext.Current.CancellationToken);

        Assert.Equal("draft", editor.Value);
        Assert.Equal("pushed", page.Controller<UITestParityController>().Text);
    }

    [Fact]
    public async Task AFullResyncKeepsTheHeldEdit()
    {
        await using UITestApp app = CreateApp();
        UITestPage page = await OpenAsync(app);
        UIClientComponent editor = page.Component("editor");

        _ = await editor.SetValueAsync("draft", TestContext.Current.CancellationToken);
        _ = await page.Component("break").ClickAsync(TestContext.Current.CancellationToken);

        Assert.Equal("draft", editor.Value);

        UIClientCommandResult save = await page.Component("save").ClickAsync(TestContext.Current.CancellationToken);

        Assert.True(save.Succeeded);
        Assert.Equal("draft", page.Controller<UITestParityController>().Saved);
    }

    [Fact]
    public async Task ADiscardShowsTheServersValueAndTheNextSaveSendsNoStaleDraft()
    {
        await using UITestApp app = CreateApp();
        UITestPage page = await OpenAsync(app);
        UIClientComponent editor = page.Component("editor");

        _ = await editor.SetValueAsync("draft", TestContext.Current.CancellationToken);
        _ = await page.Component("open").ClickAsync(TestContext.Current.CancellationToken);

        Assert.Equal("second file", editor.Value);

        UIClientCommandResult save = await page.Component("save").ClickAsync(TestContext.Current.CancellationToken);

        Assert.True(save.Succeeded);
        Assert.Equal("second file", page.Controller<UITestParityController>().Saved);
    }

    [Fact]
    public async Task ADiscardTakesOffWhatWasSaidOfTheForm()
    {
        await using UITestApp app = CreateApp();
        UITestPage page = await OpenAsync(app);
        UIClientComponent editor = page.Component("editor");

        _ = await editor.SetValueAsync("", TestContext.Current.CancellationToken);
        UIClientCommandResult save = await page.Component("save").ClickAsync(TestContext.Current.CancellationToken);

        Assert.False(save.Sent);
        Assert.Equal("Write something.", editor.ValidationMessage);

        _ = await page.Component("open").ClickAsync(TestContext.Current.CancellationToken);

        Assert.Null(editor.ValidationMessage);
        Assert.Equal("second file", editor.Value);
    }

    [Fact]
    public async Task AHeldEditIsSentByItsFormsSubmit()
    {
        await using UITestApp app = CreateApp();
        UITestPage page = await OpenAsync(app);

        _ = await page.Component("editor").SetValueAsync("draft", TestContext.Current.CancellationToken);
        _ = await page.Component("save").ClickAsync(TestContext.Current.CancellationToken);

        Assert.Equal("draft", page.Controller<UITestParityController>().Saved);
    }

    [Fact]
    public async Task ARefusalGoesOnceTheControllerGivesItsPropertyAgain()
    {
        await using UITestApp app = CreateApp();
        UITestPage page = await OpenAsync(app);
        UIClientComponent amount = page.Component("amount");

        _ = await amount.SetValueAsync("abc", TestContext.Current.CancellationToken);

        Assert.NotNull(amount.ValidationMessage);
        Assert.False((await page.Component("pay").ClickAsync(TestContext.Current.CancellationToken)).Sent);

        _ = await page.Component("reset").ClickAsync(TestContext.Current.CancellationToken);

        Assert.Null(amount.ValidationMessage);
        Assert.True((await page.Component("pay").ClickAsync(TestContext.Current.CancellationToken)).Succeeded);
    }

    [Fact]
    public async Task AValuePastItsMaxStaysInTheFieldIsRefusedInWordsAndRefusesTheSubmit()
    {
        await using UITestApp app = CreateApp();
        UITestPage page = await OpenAsync(app);
        UIClientComponent amount = page.Component("amount");

        _ = await amount.SetValueAsync(150m, TestContext.Current.CancellationToken);

        Assert.Equal(150m, amount.Value);
        Assert.Equal(10m, page.Controller<UITestParityController>().Amount);
        Assert.Contains("100", amount.ValidationMessage, StringComparison.Ordinal);
        Assert.False((await page.Component("pay").ClickAsync(TestContext.Current.CancellationToken)).Sent);

        _ = await amount.SetValueAsync(50m, TestContext.Current.CancellationToken);

        Assert.Null(amount.ValidationMessage);
        Assert.Equal(50m, page.Controller<UITestParityController>().Amount);
    }

    [Fact]
    public async Task APeriodsEndPastItsMaxIsRefusedOnThePage()
    {
        await using UITestApp app = CreateApp();
        UITestPage page = await OpenAsync(app);
        UIClientComponent period = page.Component("period");

        UIClientCommandResult written = await period.SetAsync(IPeriodInputComponent.EndValueProperty, new DateOnly(2027, 1, 5), TestContext.Current.CancellationToken);

        Assert.False(written.Succeeded);
        Assert.NotNull(period.ValidationMessage);
        Assert.Equal(new DateOnly(2026, 12, 31), page.Controller<UITestParityController>().PeriodEnd);
    }

    [Fact]
    public async Task ASliderMovedPastItsBoundsIsNoReadersGesture()
    {
        await using UITestApp app = CreateApp();
        UITestPage page = await OpenAsync(app);

        _ = await Assert.ThrowsAsync<InvalidOperationException>(() => page.Component("volume").SetValueAsync(150m, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ANumberItsFieldStripsAsItIsTypedIsNoReadersValue()
    {
        await using UITestApp app = CreateApp();
        UITestPage page = await OpenAsync(app);
        UIClientComponent amount = page.Component("amount");

        _ = await Assert.ThrowsAsync<InvalidOperationException>(() => amount.SetValueAsync(-5m, TestContext.Current.CancellationToken));
        _ = await Assert.ThrowsAsync<InvalidOperationException>(() => amount.SetValueAsync(2.5m, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ARefillKeepsWhatThePageHeldUnderTheRowsItResendsUnchanged()
    {
        await using UITestApp app = CreateApp();
        UITestPage page = await OpenAsync(app);

        _ = await page.Component("rows").Row("a").Component("note").SetValueAsync("kept", TestContext.Current.CancellationToken);
        _ = await page.Component("rows").Row("b").Component("note").SetValueAsync("kept too", TestContext.Current.CancellationToken);
        _ = await page.Component("reload").ClickAsync(TestContext.Current.CancellationToken);

        Assert.Equal(["a", "b"], page.Component("rows").Rows.Select(static row => row.Key));
        Assert.Equal("kept", page.Component("rows").Row("a").Component("note").Value);

        _ = await page.Component("rename").ClickAsync(TestContext.Current.CancellationToken);

        Assert.Null(page.Component("rows").Row("a").Component("note").Value);
        Assert.Equal("kept too", page.Component("rows").Row("b").Component("note").Value);
    }

    [Fact]
    public async Task AnEmptyFieldPassesEveryRuleButRequired()
    {
        await using UITestApp app = CreateApp();
        UITestPage page = await OpenAsync(app);
        UIClientComponent email = page.Component("email");

        _ = await email.SetValueAsync("", TestContext.Current.CancellationToken);

        Assert.Null(email.ValidationMessage);
        Assert.True((await page.Component("send").ClickAsync(TestContext.Current.CancellationToken)).Sent);

        _ = await email.SetValueAsync("ann", TestContext.Current.CancellationToken);

        Assert.Equal("Not an address.", email.ValidationMessage);
    }

    /// <summary>The client's twin is <c>validation-against</c>: the field compared with judges the other again as it changes.</summary>
    [Fact]
    public async Task ARuleAgainstAnotherFieldIsJudgedAsEitherChanges()
    {
        await using UITestApp app = CreateApp();
        UITestPage page = await OpenAsync(app);
        UIClientComponent password = page.Component("password");
        UIClientComponent again = page.Component("again");

        _ = await password.SetValueAsync("secret", TestContext.Current.CancellationToken);
        _ = await again.SetValueAsync("secret", TestContext.Current.CancellationToken);

        Assert.Null(again.ValidationMessage);

        _ = await password.SetValueAsync("changed", TestContext.Current.CancellationToken);

        Assert.Equal("The passwords differ.", again.ValidationMessage);

        _ = await again.SetValueAsync("", TestContext.Current.CancellationToken);

        Assert.Null(again.ValidationMessage);
    }

    /// <summary>A value typed and left is a settled one: a Blur rule against it is judged too, as the page judges it on a commit.</summary>
    [Fact]
    public async Task ABlurRuleAgainstAnotherFieldIsJudgedOnItsSettledValue()
    {
        await using UITestApp app = CreateApp();
        UITestPage page = await OpenAsync(app);
        UIClientComponent password = page.Component("password");
        UIClientComponent confirm = page.Component("confirm");

        _ = await password.SetValueAsync("secret", TestContext.Current.CancellationToken);
        _ = await confirm.SetValueAsync("secret", TestContext.Current.CancellationToken);
        _ = await password.SetValueAsync("changed", TestContext.Current.CancellationToken);

        Assert.Equal("Not the same.", confirm.ValidationMessage);
    }

    [Fact]
    public async Task APressOpensADialogTheViewDeclaresWithNoRoundTrip()
    {
        await using UITestApp app = CreateApp();
        UITestPage page = await OpenAsync(app);

        UIClientCommandResult press = await page.Component("show-filters").ClickAsync(TestContext.Current.CancellationToken);

        Assert.False(press.Sent);
        Assert.True(page.IsDialogOpen("filters"));
    }

    [Fact]
    public async Task AWriteRefusedByAServerGateRevertsTheFieldReturnsRefusedAndSkipsOnChange()
    {
        await using UITestApp app = CreateApp();
        UITestPage page = await OpenAsync(app);
        UIClientComponent choice = page.Component("choice");
        UITestParityController controller = page.Controller<UITestParityController>();

        UIClientCommandResult refused = await choice.SetValueAsync("locked", TestContext.Current.CancellationToken);

        Assert.False(refused.Sent);
        Assert.False(refused.Succeeded);
        Assert.Equal("open", choice.Value);
        Assert.Null(choice.ValidationMessage);
        Assert.Equal("open", controller.Choice);
        Assert.Equal(0, controller.ChoiceChanges);

        UIClientCommandResult accepted = await choice.SetValueAsync("closed", TestContext.Current.CancellationToken);

        Assert.True(accepted.Succeeded);
        Assert.Equal("closed", choice.Value);
        Assert.Equal("closed", controller.Choice);
        Assert.Equal(1, controller.ChoiceChanges);
    }

    private static UITestApp CreateApp()
        => UITestApp.Create<UITestStartup>(
            services => services.AddTransient(_ => new UITestParityController()),
            application => application.Route<UITestParityView, UITestParityController>(Route)
        );

    private static Task<UITestPage> OpenAsync(UITestApp app)
        => app.OpenAsync(Route, cancellationToken: TestContext.Current.CancellationToken);
}

internal sealed class UITestParityView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.client-parity";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new TextInputComponent("editor")
                .SetFormId("doc")
                .BindValue(nameof(UITestParityController.Text), mode: UIBindingMode.OnSubmit)
                .Required("Write something.", UIValidationTrigger.Submit)
            )
            .AddChild(new ButtonComponent("save").OnSubmit("doc", nameof(UITestParityController.Save)))
            .AddChild(new ButtonComponent("open").OnClick(nameof(UITestParityController.Open)))
            .AddChild(new ButtonComponent("touch").OnClick(nameof(UITestParityController.Touch)))
            .AddChild(new ButtonComponent("break").OnClick(nameof(UITestParityController.Break)))
            .AddChild(new NumberInputComponent("amount")
                .SetFormId("pay")
                .SetRange(0, 100)
                .SetAllowNegative(false)
                .SetAllowDecimals(false)
                .BindValue(nameof(UITestParityController.Amount))
            )
            .AddChild(new ButtonComponent("pay").OnSubmit("pay", nameof(UITestParityController.Pay)))
            .AddChild(new ButtonComponent("reset").OnClick(nameof(UITestParityController.Reset)))
            .AddChild(new TextInputComponent("email")
                .SetFormId("mail")
                .BindValue(nameof(UITestParityController.Email))
                .Regex("^[^@]+@[^@]+$", "Not an address.", UIValidationTrigger.Blur)
            )
            .AddChild(new ButtonComponent("send").OnSubmit("mail", nameof(UITestParityController.Send)))
            .AddChild(new DateInputComponent("period")
                .SetIsRange()
                .SetRange(new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31))
                .BindValue(nameof(UITestParityController.PeriodStart))
                .BindEndValue(nameof(UITestParityController.PeriodEnd))
            )
            .AddChild(new SliderComponent("volume").SetRange(0, 100).SetValue(50))
            .AddChild(new ItemsViewComponent("rows")
                .BindItems(nameof(UITestParityController.Items))
                .SetTemplate(new ContainerComponent().AddChild(new TextInputComponent("note")))
            )
            .AddChild(new ButtonComponent("reload").OnClick(nameof(UITestParityController.Reload)))
            .AddChild(new ButtonComponent("rename").OnClick(nameof(UITestParityController.Rename)))
            .AddChild(new TextInputComponent("password"))
            .AddChild(new TextInputComponent("again").ValidateAgainst("password", UIComparisonOperator.Equal, "The passwords differ."))
            .AddChild(new TextInputComponent("confirm").ValidateAgainst("password", UIComparisonOperator.Equal, "Not the same.", UIValidationTrigger.Blur))
            .AddChild(new SelectComponent("choice")
                .SetOptions([
                    new OptionItem { Id = "open", Title = "Open" },
                    new OptionItem { Id = "locked", Title = "Locked", Enabled = false },
                    new OptionItem { Id = "closed", Title = "Closed" }
                ])
                .BindValue(nameof(UITestParityController.Choice))
                .OnChange(nameof(UITestParityController.RecordChoice))
            )
            .AddChild(new ButtonComponent("show-filters").InteractOn(EventNames.Click, new OpenDialogEffect("filters")));

    protected override IReadOnlyList<UIDialog> CreateDialogs()
        => [new UIDialog { Key = "filters", Content = new ContainerComponent() }];
}

internal sealed partial class UITestParityController : UIControllerBase
{
    [RecursiveMember]
    public partial string Text { get; set; } = "first file";

    [RecursiveMember]
    public partial decimal? Amount { get; set; } = 10;

    [RecursiveMember]
    public partial DateOnly? PeriodStart { get; set; } = new DateOnly(2026, 3, 1);

    [RecursiveMember]
    public partial DateOnly? PeriodEnd { get; set; } = new DateOnly(2026, 12, 31);

    [RecursiveMember(false)]
    public RecursiveCollection<UITestItem> Items { get; } = [new("a", "A"), new("b", "B")];

    public string? Saved { get; private set; }

    [UICommand]
    internal void Save()
        => Saved = Text;

    [UICommand]
    internal UICommandResult Open()
    {
        Text = "second file";

        return UICommandResult.Ok([new DiscardFormEffect("doc")]);
    }

    [UICommand]
    internal void Touch()
        => Text = "pushed";

    /// <summary>Fails, so the runtime asks the page to start again from a fresh snapshot.</summary>
    [UICommand]
    internal void Break()
        => throw new InvalidOperationException("Broken on purpose.");

    public override Task<RuntimeExceptionResult> HandleRuntimeExceptionAsync(RuntimeExceptionContext context, CancellationToken cancellationToken = default)
        => Task.FromResult(RuntimeExceptionResult.FullResync());

    [UICommand]
    internal void Reset()
        => Amount = 0;

    [UICommand]
    internal void Pay()
        => Amount ??= 0;

    [RecursiveMember]
    public partial string? Email { get; set; } = "ann@example.com";

    [RecursiveMember]
    public partial string Choice { get; set; } = "open";

    public int ChoiceChanges { get; private set; }

    [UICommand]
    internal void RecordChoice()
        => ChoiceChanges++;

    public string? Sent { get; private set; }

    [UICommand]
    internal void Send()
        => Sent = Email;

    /// <summary>The same items again, as a reload of an unchanged list sends them: a reset and its inserts.</summary>
    [UICommand]
    internal void Reload()
    {
        UITestItem[] items = [.. Items];

        Items.Clear();

        foreach (UITestItem item in items)
            Items.Add(item);
    }

    /// <summary>A reload where one item changed and the other comes back as a new object with the same values.</summary>
    [UICommand]
    internal void Rename()
    {
        Items.Clear();
        Items.Add(new UITestItem("a", "Renamed"));
        Items.Add(new UITestItem("b", "B"));
    }
}
