using System;
using System.Text.Json;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Interaction;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Compilation;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Primitives.Constants;
using NE.Standard.UI.Primitives.Interaction;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Shell.Hosting;
using Xunit;

namespace NE.Test.Standard.UI.Hosting;

/// <summary>
/// Items a host offers as a kind, dropped on a component taking it: the drop rides as one text after the target's keys and reaches the
/// command as a <see cref="UIDrop"/>; a kind no component of the view offers, or one spelt otherwise, does not compile.
/// </summary>
public sealed class UIHostItemDropTests
{
    [Fact]
    public async Task ADropReachesItsCommandAsAUIDrop()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-item-move", "tab-1");
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        UICommandExecutionResult result = await Drop(testHost, resolution, /*lang=json,strict*/ """{"kind":"card","source":"move-table","keys":["a","b"],"index":2,"folder":null,"effect":"copy"}""");

        Assert.True(result.Command.Success, controller.LastRuntimeException?.ToString());
        Assert.Equal("card:move-table:a,b@2:-:Copy", controller.Title);
    }

    [Fact]
    public async Task AnEventTextThatIsNoDropFailsItsCommand()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-item-move", "tab-1");

        UICommandExecutionResult result = await Drop(testHost, resolution, /*lang=json,strict*/ """{"kind":"card","keys":[]}""");

        Assert.False(result.Command.Success);
    }

    [Fact]
    public async Task TheDropIsCompiledAsTheEventsFirstValue()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-item-move", "tab-1");
        CompiledUIEvent compiledEvent = UITestHostFactory.GetEvent(resolution.CompiledView, nameof(UIHostRuntimeScenarioController.TakeCards));
        CompiledUIActionArgument drop = Assert.Single(compiledEvent.Arguments);

        Assert.Equal(EventNames.DropPrefix + "card", compiledEvent.Address.EventName);
        Assert.Equal("drop", drop.Name);
        Assert.Equal(0, drop.Value);
    }

    [Fact]
    public void ADropOfAKindNoComponentOffersIsRefused()
    {
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => UIViewCompiler.Compile(new DropView(new TextComponent("target").OnDrop("note", "Take"), new ItemsViewComponent("cards").SetDragKind("card")), null));

        Assert.Contains("takes 'note' dropped on it", error.Message, StringComparison.Ordinal);
        Assert.Contains("SetDragKind(\"note\")", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AKindSpeltOtherwiseThanLowerCaseLettersDigitsAndHyphensIsRefused()
    {
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => UIViewCompiler.Compile(new DropView(new TextComponent("target"), new TreeComponent("cards").SetDragKind("Card Item")), null));

        Assert.Contains("drag kind 'Card Item'", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ASourceLettingNoEffectThroughOffersNothing()
    {
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => UIViewCompiler.Compile(new DropView(new TextComponent("target").OnDrop("card", "Take"), new ItemsViewComponent("cards").SetDragKind("card").SetDragEffects(UIDragEffects.None)), null));

        Assert.Contains("takes 'card' dropped on it", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ADropOfAKindAHostOffersCompiles()
        => _ = UIViewCompiler.Compile(new DropView(new TextComponent("target").OnDrop("card", "Take"), new TableComponent("cards").SetDragKind("card").SetDragEffects(UIDragEffects.Copy)), null);

    [Fact]
    public void ADropAsThePageWritesItIsRead()
    {
        UIDrop drop = UIDrop.Read(/*lang=json,strict*/ """{"kind":"note","source":null,"keys":["n-1"],"index":null,"folder":"","effect":"move"}""");

        Assert.Equal("note", drop.Kind);
        Assert.Null(drop.Source);
        Assert.Equal(["n-1"], drop.Keys);
        Assert.Null(drop.Index);
        Assert.Equal("", drop.Folder);
        Assert.Equal(UIDropEffect.Move, drop.Effect);
    }

    [Theory]
    [InlineData(/*lang=json,strict*/ """{"kind":"note","keys":["n-1"],"effect":"link"}""")]
    [InlineData(/*lang=json,strict*/ """{"kind":"note","keys":["n-1"],"effect":1}""")]
    [InlineData(/*lang=json,strict*/ """{"kind":"note","keys":["n-1"],"index":-1}""")]
    [InlineData(/*lang=json,strict*/ """{"kind":"note","keys":[]}""")]
    [InlineData(/*lang=json,strict*/ """{"kind":"note","keys":[null]}""")]
    [InlineData(/*lang=json,strict*/ """{"keys":["n-1"]}""")]
    [InlineData("null")]
    [InlineData("")]
    public void AnythingButADropIsRefused(string json)
    {
        Exception error = Assert.ThrowsAny<Exception>(() => UIDrop.Read(json));

        Assert.True(error is FormatException or JsonException, error.GetType().Name);
    }

    private static Task<UICommandExecutionResult> Drop(UITestHost testHost, RuntimeResolution resolution, string drop)
        => testHost.Host.ProcessEventAsync(
            resolution.Handle,
            new UICommandRequest
            {
                EventId = UITestHostFactory.GetEvent(resolution.CompiledView, nameof(UIHostRuntimeScenarioController.TakeCards)).Id,
                DynamicParameters = [drop]
            },
            TestContext.Current.CancellationToken
        );

    private sealed class DropView(IVisualComponent target, IVisualComponent source) : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.item-drop";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(source)
                .AddChild(target);
    }
}
