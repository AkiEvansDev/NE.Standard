using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Components.Foundation.Inputs;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Items;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Primitives.Interaction;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Shell.Controllers;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Updates.Client;
using NE.Standard.UI.Shell.Updates.Server;
using Xunit;

namespace NE.Test.Standard.UI.Hosting;

/// <summary>
/// A multi-select's value travels as the list of keys the client holds and lands on the bound list, in the order the keys were
/// chosen — the same path an items view's chosen keys take.
/// </summary>
public sealed class UIHostMultiSelectValueTests
{
    private const string Route = "/multi-select";
    private const string FieldId = "days";
    private const string TagsId = "tags";
    private const string ChecksId = "checks";
    private const string FixedChecksId = "checks-fixed";

    [Fact]
    public async Task AListWrittenBackFromTheClientLandsOnTheBoundProperty()
    {
        using UITestHost testHost = CreateHost();
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, Route, "tab-1");
        UIMultiSelectController controller = Assert.IsType<UIMultiSelectController>(resolution.Runtime!.Controller);

        // What the hub's reader makes of the JSON list the value input holds: an array of its texts.
        ServerChangeSet changes = await ProcessAsync(testHost, resolution, ["wed", "mon"]);

        Assert.Equal(["wed", "mon"], controller.Days);
        Assert.Empty(changes.Updates.OfType<ServerValidationUIUpdate>());
        Assert.False(controller.RuntimeExceptionHandled);
    }

    [Fact]
    public async Task AFieldEmptiedByTheClientLeavesAnEmptyList()
    {
        using UITestHost testHost = CreateHost();
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, Route, "tab-1");
        UIMultiSelectController controller = Assert.IsType<UIMultiSelectController>(resolution.Runtime!.Controller);

        _ = await ProcessAsync(testHost, resolution, []);

        Assert.NotNull(controller.Days);
        Assert.Empty(controller.Days);
        Assert.False(controller.RuntimeExceptionHandled);
    }

    [Fact]
    public async Task TheValueIsBoundBothWaysByDefault()
    {
        using UITestHost testHost = CreateHost();
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, Route, "tab-1");

        UIComponentId componentId = resolution.CompiledView.Graph.GetRequiredComponentId(FieldId);

        Assert.Contains(resolution.CompiledView.Bindings.All, binding =>
            binding.Address.Component.Id == componentId && binding.Address.Property == IInputComponent.ValueProperty && binding.Mode == UIBindingMode.TwoWay);
    }

    [Fact]
    public async Task ATagTheReaderTypedLandsOnTheBoundListThoughNoOptionHasIt()
    {
        using UITestHost testHost = CreateHost();
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, Route, "tab-1");
        UIMultiSelectController controller = Assert.IsType<UIMultiSelectController>(resolution.Runtime!.Controller);

        ServerChangeSet changes = await ProcessAsync(testHost, resolution, ["billing", "roadmap-q4"], TagsId);

        Assert.Equal(["billing", "roadmap-q4"], controller.Tags);
        Assert.Empty(changes.Updates.OfType<ServerValidationUIUpdate>());
        Assert.False(controller.RuntimeExceptionHandled);
    }

    [Fact]
    public async Task ARuleEveryTagMustMatchCompilesOntoTheFieldsValue()
    {
        using UITestHost testHost = CreateHost();
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, Route, "tab-1");

        UIComponentId componentId = resolution.CompiledView.Graph.GetRequiredComponentId(TagsId);
        CompiledUIValidationRule rule = Assert.Single(resolution.CompiledView.Validations.GetByComponent(componentId));

        Assert.Equal(UIComparisonOperator.RegexEach, rule.Operator);
        Assert.Equal(IInputComponent.ValueProperty, rule.Target.Property);
        List<string> typed = ["billing", "roadmap-q4"];
        List<string> spaced = ["billing", "q 4"];

        Assert.True(UIComparisonEvaluator.Evaluate(typed, rule.Operator, rule.Value));
        Assert.False(UIComparisonEvaluator.Evaluate(spaced, rule.Operator, rule.Value));
    }

    /// <summary>Checkboxes are a look: their value travels the chips' path, and lands the same.</summary>
    [Fact]
    public async Task AListFromCheckboxesLandsOnTheBoundPropertyAsTheChipsDo()
    {
        using UITestHost testHost = CreateHost();
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, Route, "tab-1");
        UIMultiSelectController controller = Assert.IsType<UIMultiSelectController>(resolution.Runtime!.Controller);

        ServerChangeSet changes = await ProcessAsync(testHost, resolution, ["tue", "mon"], ChecksId);

        Assert.Equal(["tue", "mon"], controller.Checks);
        Assert.Empty(changes.Updates.OfType<ServerValidationUIUpdate>());
        Assert.False(controller.RuntimeExceptionHandled);
    }

    /// <summary>The server's gate holds for checkboxes as for any field: a read-only one's value is answered with the server's own.</summary>
    [Fact]
    public async Task AListForReadOnlyCheckboxesIsAnsweredWithTheServersValue()
    {
        using UITestHost testHost = CreateHost();
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, Route, "tab-1");
        UIMultiSelectController controller = Assert.IsType<UIMultiSelectController>(resolution.Runtime!.Controller);

        ServerChangeSet answer = await ProcessAsync(testHost, resolution, ["mon", "tue"], FixedChecksId);

        Assert.Equal(["wed"], controller.FixedChecks);
        Assert.Equal(["wed"], Assert.IsAssignableFrom<IReadOnlyList<string>>(Assert.Single(answer.Updates.OfType<ServerValueUIUpdate>()).Value));
    }

    private static UITestHost CreateHost()
        => UITestHostFactory.Create(configureApplication: application => _ = application.Route<UIMultiSelectView, UIMultiSelectController>(Route));

    private static Task<ServerChangeSet> ProcessAsync(UITestHost testHost, RuntimeResolution resolution, object?[] keys, string fieldId = FieldId)
        => testHost.Host.ProcessChangeSetAsync(
            resolution.Handle,
            new ClientChangeSet
            {
                Updates =
                [
                    new ClientValueUIUpdate
                    {
                        Address = new UIPropertyAddress(resolution.CompiledView.Graph.GetRequiredComponentId(fieldId), IInputComponent.ValueProperty),
                        Value = keys
                    }
                ]
            },
            TestContext.Current.CancellationToken
        );
}

internal sealed partial class UIMultiSelectController : UIControllerBase
{
    [RecursiveMember]
    public partial IReadOnlyList<string>? Days { get; set; } = ["mon"];

    [RecursiveMember]
    public partial IReadOnlyList<string>? Tags { get; set; } = ["billing"];

    [RecursiveMember]
    public partial IReadOnlyList<string>? Checks { get; set; } = ["wed"];

    [RecursiveMember]
    public partial IReadOnlyList<string>? FixedChecks { get; set; } = ["wed"];

    public bool RuntimeExceptionHandled { get; private set; }

    public override Task<RuntimeExceptionResult> HandleRuntimeExceptionAsync(RuntimeExceptionContext context, CancellationToken cancellationToken = default)
    {
        RuntimeExceptionHandled = true;
        return Task.FromResult(RuntimeExceptionResult.Empty);
    }
}

internal sealed class UIMultiSelectView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.multi-select";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new MultiSelectComponent("days")
                .SetOptions([
                    new OptionItem { Id = "mon", Title = "Monday" },
                    new OptionItem { Id = "tue", Title = "Tuesday" },
                    new OptionItem { Id = "wed", Title = "Wednesday" }
                ])
                .BindValue(nameof(UIMultiSelectController.Days))
            )
            .AddChild(new MultiSelectComponent("tags")
                .SetAllowFreeText()
                .SetOptions([new OptionItem { Id = "billing", Title = "Billing" }])
                .RegexEach(@"^\S{2,}$", "Two characters at least, no spaces.")
                .BindValue(nameof(UIMultiSelectController.Tags))
            )
            .AddChild(new MultiSelectComponent("checks")
                .SetVariant(UIMultiSelectVariant.Checkboxes)
                .SetOptions(Days)
                .BindValue(nameof(UIMultiSelectController.Checks))
            )
            .AddChild(new MultiSelectComponent("checks-fixed")
                .SetVariant(UIMultiSelectVariant.Checkboxes)
                .SetIsReadOnly(true)
                .SetOptions(Days)
                .BindValue(nameof(UIMultiSelectController.FixedChecks))
            );

    private static OptionItem[] Days
        => [
            new OptionItem { Id = "mon", Title = "Monday" },
            new OptionItem { Id = "tue", Title = "Tuesday" },
            new OptionItem { Id = "wed", Title = "Wednesday" }
        ];
}
