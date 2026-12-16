using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Constants;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Updates.Client;
using NE.Standard.UI.Shell.Updates.Server;
using Xunit;

namespace NE.Test.Standard.UI.Hosting;

internal enum UITestOptionTone
{
    Warm,
    Cool
}

internal sealed partial class UITestOptionGateController : UIControllerBase
{
    [RecursiveMember]
    public partial string? Color { get; set; } = "red";

    [RecursiveMember]
    public partial UITestOptionTone Tone { get; set; } = UITestOptionTone.Cool;

    [RecursiveMember]
    public partial IReadOnlyList<string>? Colors { get; set; }

    [RecursiveMember]
    public partial IReadOnlyList<string>? Tags { get; set; }

    [RecursiveMember]
    public partial string? Query { get; set; }

    [RecursiveMember]
    public partial string? Size { get; set; } = "small";

    [RecursiveMember]
    public partial decimal? Whole { get; set; } = 1;

    [RecursiveMember]
    public partial decimal? Positive { get; set; } = 1;

    [RecursiveMember]
    public partial decimal? Balance { get; set; } = 1;

    [RecursiveMember]
    public partial bool AllowsDebt { get; set; }

    [RecursiveMember]
    public partial string? ClearableColor { get; set; } = "red";

    [RecursiveMember]
    public partial string? BoundClearColor { get; set; } = "red";

    [RecursiveMember]
    public partial bool CanClear { get; set; }

    [RecursiveMember]
    public partial string? InteractionColor { get; set; } = "red";

    [RecursiveMember(false)]
    public RecursiveCollection<OptionItem> Options { get; } =
    [
        new OptionItem { Id = "red", Title = "Red" },
        new OptionItem { Id = "blue", Title = "Blue", Enabled = false },
        new OptionItem { Id = "green", Title = "Green" },
        new OptionItem { Id = "gold", Title = "Gold" }
    ];
}

/// <summary>A select, a multi-select capped at two, a free-text multi-select, a free-text search and a radio group of declared options; and numbers held to their sign and fraction.</summary>
internal sealed class UITestOptionGateView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.option-gates";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new SelectComponent("option-color").BindOptions(nameof(UITestOptionGateController.Options)).BindValue(nameof(UITestOptionGateController.Color)))
            .AddChild(new SelectComponent("option-clearable").SetShowClearButton().BindOptions(nameof(UITestOptionGateController.Options)).BindValue(nameof(UITestOptionGateController.ClearableColor)))
            .AddChild(new SelectComponent("option-bound-clear").Bind(IClearableInputComponent.ShowClearButtonProperty, nameof(UITestOptionGateController.CanClear)).BindOptions(nameof(UITestOptionGateController.Options)).BindValue(nameof(UITestOptionGateController.BoundClearColor)))
            .AddChild(new ButtonComponent("clear-option-trigger"))
            .AddChild(new SelectComponent("option-interaction-clear")
                .BindOptions(nameof(UITestOptionGateController.Options))
                .BindValue(nameof(UITestOptionGateController.InteractionColor))
                .InteractOn("clear-option-trigger", EventNames.Click, IInputComponent.ValueProperty, null)
            )
            .AddChild(new MultiSelectComponent("option-colors").SetMaxSelected(2).BindOptions(nameof(UITestOptionGateController.Options)).BindValue(nameof(UITestOptionGateController.Colors)))
            .AddChild(new MultiSelectComponent("option-tags").SetAllowFreeText().BindOptions(nameof(UITestOptionGateController.Options)).BindValue(nameof(UITestOptionGateController.Tags)))
            .AddChild(new SearchComponent("option-query").SetAllowFreeText().BindOptions(nameof(UITestOptionGateController.Options)).BindValue(nameof(UITestOptionGateController.Query)))
            .AddChild(new RadioGroupComponent("option-size")
                .SetOptions([new OptionItem { Id = "small", Title = "Small" }, new OptionItem { Id = "large", Title = "Large", Enabled = false }, new OptionItem { Id = "medium", Title = "Medium" }])
                .BindValue(nameof(UITestOptionGateController.Size))
            )
            .AddChild(new SelectComponent("option-tone")
                .SetOptions([new OptionItem { Id = nameof(UITestOptionTone.Warm), Title = "Warm" }, new OptionItem { Id = nameof(UITestOptionTone.Cool), Title = "Cool", Enabled = false }])
                .BindValue(nameof(UITestOptionGateController.Tone))
            )
            .AddChild(new NumberInputComponent("number-whole").SetAllowDecimals(false).BindValue(nameof(UITestOptionGateController.Whole)))
            .AddChild(new NumberInputComponent("number-positive").SetAllowNegative(false).BindValue(nameof(UITestOptionGateController.Positive)))
            .AddChild(new NumberInputComponent("number-balance")
                .Bind(NumberInputComponent.AllowNegativeProperty, nameof(UITestOptionGateController.AllowsDebt))
                .BindValue(nameof(UITestOptionGateController.Balance))
            );
}

/// <summary>
/// An input choosing among its options writes its value as a choice of them, held as a list's chosen key is: a disabled option, or a
/// key no option holds, is refused — but a free-text multi-select's or search's typed value — and a multi-select takes no more keys than its
/// <c>MaxSelected</c>. A number input's <c>AllowNegative</c> and <c>AllowDecimals</c> hold its written value as its setter does.
/// </summary>
public sealed class UIOptionGateTests
{
    [Fact]
    public async Task ASelectsValueNamingADisabledOrUnknownOptionIsAnsweredWithTheServersValue()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestOptionGateController controller) = await AttachAsync(testHost);

        ServerChangeSet refused = await WriteAsync(testHost, resolution, "option-color", "blue");

        Assert.Equal("red", controller.Color);
        Assert.Equal("red", Assert.Single(refused.Updates.OfType<ServerValueUIUpdate>()).Value);

        _ = await WriteAsync(testHost, resolution, "option-color", "violet");

        Assert.Equal("red", controller.Color);

        _ = await WriteAsync(testHost, resolution, "option-color", "green");

        Assert.Equal("green", controller.Color);
    }

    [Fact]
    public async Task AMultiSelectsNewlyChosenKeysAreHeldToItsOptions()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestOptionGateController controller) = await AttachAsync(testHost);

        IReadOnlyList<string> withDisabled = ["red", "blue"];
        IReadOnlyList<string> withUnknown = ["red", "violet"];
        IReadOnlyList<string> open = ["red", "green"];

        _ = await WriteAsync(testHost, resolution, "option-colors", withDisabled);
        _ = await WriteAsync(testHost, resolution, "option-colors", withUnknown);

        Assert.Null(controller.Colors);

        _ = await WriteAsync(testHost, resolution, "option-colors", open);

        Assert.Equal(open, controller.Colors);
    }

    /// <summary>Counted by distinct keys, as the page holds each option once.</summary>
    [Fact]
    public async Task AMultiSelectPastItsMaxSelectedIsRefused()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestOptionGateController controller) = await AttachAsync(testHost);

        IReadOnlyList<string> three = ["red", "green", "gold"];
        IReadOnlyList<string> twoRepeated = ["red", "red", "green"];

        ServerChangeSet refused = await WriteAsync(testHost, resolution, "option-colors", three);

        Assert.Null(controller.Colors);
        _ = Assert.Single(refused.Updates.OfType<ServerValueUIUpdate>());

        _ = await WriteAsync(testHost, resolution, "option-colors", twoRepeated);

        Assert.Equal(twoRepeated, controller.Colors);
    }

    [Fact]
    public async Task AFreeTextMultiSelectTakesATypedTagButNotADisabledOption()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestOptionGateController controller) = await AttachAsync(testHost);

        IReadOnlyList<string> disabled = ["blue"];
        IReadOnlyList<string> typed = ["red", "typed tag"];

        _ = await WriteAsync(testHost, resolution, "option-tags", disabled);

        Assert.Null(controller.Tags);

        _ = await WriteAsync(testHost, resolution, "option-tags", typed);

        Assert.Equal(typed, controller.Tags);
    }

    [Fact]
    public async Task AFreeTextSearchTakesATypedValueButNotADisabledOption()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestOptionGateController controller) = await AttachAsync(testHost);

        _ = await WriteAsync(testHost, resolution, "option-query", "blue");

        Assert.Null(controller.Query);

        _ = await WriteAsync(testHost, resolution, "option-query", "typed query");

        Assert.Equal("typed query", controller.Query);

        _ = await WriteAsync(testHost, resolution, "option-query", "green");

        Assert.Equal("green", controller.Query);
    }

    [Fact]
    public async Task ARadioGroupsDeclaredDisabledOrUnknownOptionIsRefused()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestOptionGateController controller) = await AttachAsync(testHost);

        _ = await WriteAsync(testHost, resolution, "option-size", "large");
        _ = await WriteAsync(testHost, resolution, "option-size", "huge");

        Assert.Equal("small", controller.Size);

        _ = await WriteAsync(testHost, resolution, "option-size", "medium");

        Assert.Equal("medium", controller.Size);
    }

    [Fact]
    public async Task ANonStringOptionPayloadIsRefusedAndAnAlreadyChosenEnumOptionIsAccepted()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestOptionGateController controller) = await AttachAsync(testHost);

        _ = await WriteAsync(testHost, resolution, "option-color", 1L);

        Assert.Equal("red", controller.Color);

        // Cool is disabled in the options, yet already chosen on the enum property: re-sending it is accepted, and Warm is chosen by key.
        ServerChangeSet kept = await WriteAsync(testHost, resolution, "option-tone", nameof(UITestOptionTone.Cool));

        Assert.Empty(kept.Updates);
        Assert.Equal(UITestOptionTone.Cool, controller.Tone);

        _ = await WriteAsync(testHost, resolution, "option-tone", nameof(UITestOptionTone.Warm));

        Assert.Equal(UITestOptionTone.Warm, controller.Tone);
    }

    [Fact]
    public async Task ANumberItsInputTakesNoFractionOrSignOfIsAnsweredWithTheServersValue()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestOptionGateController controller) = await AttachAsync(testHost);

        ServerChangeSet fraction = await WriteAsync(testHost, resolution, "number-whole", "1.5");
        _ = await WriteAsync(testHost, resolution, "number-positive", "-2");

        Assert.Equal(1m, controller.Whole);
        Assert.Equal(1m, controller.Positive);
        Assert.Equal(1m, Assert.Single(fraction.Updates.OfType<ServerValueUIUpdate>()).Value);

        _ = await WriteAsync(testHost, resolution, "number-whole", "-3");
        _ = await WriteAsync(testHost, resolution, "number-positive", "2.5");

        Assert.Equal(-3m, controller.Whole);
        Assert.Equal(2.5m, controller.Positive);
    }

    [Fact]
    public async Task ANumbersSignFollowsTheControllersAllowNegative()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestOptionGateController controller) = await AttachAsync(testHost);

        _ = await WriteAsync(testHost, resolution, "number-balance", "-5");

        Assert.Equal(1m, controller.Balance);

        controller.AllowsDebt = true;
        _ = await WriteAsync(testHost, resolution, "number-balance", "-5");

        Assert.Equal(-5m, controller.Balance);
    }

    [Fact]
    public async Task ASingleOptionInputWithoutClearButtonRefusesClientClearingUnlessEmptyOrInteractionTargeted()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestOptionGateController controller) = await AttachAsync(testHost);

        ServerChangeSet refusedSelectNull = await WriteAsync(testHost, resolution, "option-color", null);
        ServerChangeSet refusedSelectEmpty = await WriteAsync(testHost, resolution, "option-color", "");

        Assert.Equal("red", controller.Color);
        Assert.Equal("red", Assert.Single(refusedSelectNull.Updates.OfType<ServerValueUIUpdate>()).Value);
        Assert.Equal("red", Assert.Single(refusedSelectEmpty.Updates.OfType<ServerValueUIUpdate>()).Value);

        ServerChangeSet refusedTone = await WriteAsync(testHost, resolution, "option-tone", null);
        ServerChangeSet refusedRadio = await WriteAsync(testHost, resolution, "option-size", "");

        Assert.Equal(UITestOptionTone.Cool, controller.Tone);
        Assert.Equal(nameof(UITestOptionTone.Cool), Assert.Single(refusedTone.Updates.OfType<ServerValueUIUpdate>()).Value);
        Assert.Equal("small", controller.Size);
        Assert.Equal("small", Assert.Single(refusedRadio.Updates.OfType<ServerValueUIUpdate>()).Value);

        // SearchComponent starts empty (null), so empty writes are accepted until a value is held.
        ServerChangeSet keptInitialEmpty = await WriteAsync(testHost, resolution, "option-query", "");

        Assert.Empty(keptInitialEmpty.Updates);
        Assert.Equal("", controller.Query);

        _ = await WriteAsync(testHost, resolution, "option-query", "typed query");
        ServerChangeSet refusedSearchClear = await WriteAsync(testHost, resolution, "option-query", null);

        Assert.Equal("typed query", controller.Query);
        Assert.Equal("typed query", Assert.Single(refusedSearchClear.Updates.OfType<ServerValueUIUpdate>()).Value);

        // If the controller itself clears the held value, re-sending empty is accepted.
        controller.Color = "";
        _ = await WriteAsync(testHost, resolution, "option-color", null);

        Assert.Null(controller.Color);

        // Static and bound ShowClearButton lift the refusal when true.
        _ = await WriteAsync(testHost, resolution, "option-clearable", null);

        Assert.Null(controller.ClearableColor);

        _ = await WriteAsync(testHost, resolution, "option-bound-clear", "");

        Assert.Equal("red", controller.BoundClearColor);

        controller.CanClear = true;
        _ = await WriteAsync(testHost, resolution, "option-bound-clear", null);

        Assert.Null(controller.BoundClearColor);

        // An interaction targeting ValueProperty lifts the refusal without ShowClearButton.
        _ = await WriteAsync(testHost, resolution, "option-interaction-clear", null);

        Assert.Null(controller.InteractionColor);

        // MultiSelectComponent always allows clearing its list.
        IReadOnlyList<string> chosen = ["red", "green"];
        IReadOnlyList<string> cleared = [];

        _ = await WriteAsync(testHost, resolution, "option-colors", chosen);
        _ = await WriteAsync(testHost, resolution, "option-colors", cleared);

        Assert.Equal(cleared, controller.Colors);

        _ = await WriteAsync(testHost, resolution, "option-colors", null);

        Assert.Null(controller.Colors);
    }

    private static UITestHost CreateHost()
        => UITestHostFactory.Create(configureApplication: static application => _ = application.Route<UITestOptionGateView, UITestOptionGateController>("/option-gates"));

    private static async Task<(RuntimeResolution Resolution, UITestOptionGateController Controller)> AttachAsync(UITestHost testHost)
    {
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/option-gates", "tab-1").ConfigureAwait(false);

        return (resolution, Assert.IsType<UITestOptionGateController>(resolution.Runtime!.Controller));
    }

    private static Task<ServerChangeSet> WriteAsync(UITestHost testHost, RuntimeResolution resolution, string componentId, object? value)
        => testHost.Host.ProcessChangeSetAsync(
            resolution.Handle,
            new ClientChangeSet { Updates = [new ClientValueUIUpdate { Address = new UIPropertyAddress(resolution.CompiledView.Graph.GetRequiredComponentId(componentId), IInputComponent.ValueProperty), Value = value }] },
            TestContext.Current.CancellationToken
        );
}
