using System;
using NE.Standard.UI.Abstractions.Items;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using NE.Standard.UI.Components.BuiltIns.Templates;
using NE.Standard.UI.Primitives.Localization;
using NE.Standard.UI.Primitives.Styling;
using Xunit;

namespace NE.Test.Standard.UI.Items;

/// <summary>
/// Every list host words its built-in empty and group templates in place and refuses once another was set (#249); a menu and a
/// key-value list have no empty state until asked, and the same call puts the built-in one in. A preset's words come as phrases.
/// </summary>
public sealed class ListHostTemplateTests
{
    [Fact]
    public void EveryHostWithABuiltInEmptyTemplateConfiguresItInPlace()
    {
        AssertConfiguredInPlace(new TabsViewComponent(), static (host, configure) => host.ConfigureDefaultEmptyTemplate(configure), static host => host.EmptyTemplate);
        AssertConfiguredInPlace(new SelectComponent(), static (host, configure) => host.ConfigureDefaultEmptyTemplate(configure), static host => host.EmptyTemplate);
        AssertConfiguredInPlace(new MultiSelectComponent(), static (host, configure) => host.ConfigureDefaultEmptyTemplate(configure), static host => host.EmptyTemplate);
        AssertConfiguredInPlace(new RadioGroupComponent(), static (host, configure) => host.ConfigureDefaultEmptyTemplate(configure), static host => host.EmptyTemplate);
        AssertConfiguredInPlace(new ItemsViewComponent(), static (host, configure) => host.ConfigureDefaultEmptyTemplate(configure), static host => host.EmptyTemplate);
        AssertConfiguredInPlace(new TableComponent(), static (host, configure) => host.ConfigureDefaultEmptyTemplate(configure), static host => host.EmptyTemplate);
        AssertConfiguredInPlace(new TreeComponent(), static (host, configure) => host.ConfigureDefaultEmptyTemplate(configure), static host => host.EmptyTemplate);
    }

    /// <summary>One extension words every items host alike: one with no empty template of its own gets the built-in one.</summary>
    [Fact]
    public void AnItemsHostWithNoEmptyTemplateGetsTheBuiltInOneWhenWorded()
    {
        ButtonGroupComponent group = new ButtonGroupComponent().ConfigureDefaultEmptyTemplate(empty => empty.SetTitle("No filters"));

        Assert.Equal(UIPhrase.Text("No filters"), Assert.IsType<DefaultEmptyTemplate>(group.EmptyTemplate).Title);
    }

    [Fact]
    public void AHostWhoseEmptyTemplateWasReplacedRefusesToConfigureIt()
    {
        _ = Assert.Throws<InvalidOperationException>(() => new TabsViewComponent().SetEmptyTemplate(new TextComponent()).ConfigureDefaultEmptyTemplate(_ => { }));
        _ = Assert.Throws<InvalidOperationException>(() => new SelectComponent().SetEmptyTemplate(new TextComponent()).ConfigureDefaultEmptyTemplate(_ => { }));
        _ = Assert.Throws<InvalidOperationException>(() => new RadioGroupComponent().SetEmptyTemplate(new TextComponent()).ConfigureDefaultEmptyTemplate(_ => { }));
        _ = Assert.Throws<InvalidOperationException>(() => new MenuComponent().SetEmptyTemplate(new TextComponent()).ConfigureDefaultEmptyTemplate(_ => { }));
    }

    [Fact]
    public void TheOptionHostsConfigureTheirGroupTemplateInPlace()
    {
        DefaultGroupTemplate? select = null;
        DefaultGroupTemplate? radios = null;

        SelectComponent selectHost = new SelectComponent().ConfigureDefaultGroupTemplate(group => select = group);
        RadioGroupComponent radioHost = new RadioGroupComponent().ConfigureDefaultGroupTemplate(group => radios = group);

        Assert.Same(select, selectHost.GroupTemplate);
        Assert.Same(radios, radioHost.GroupTemplate);
        _ = Assert.Throws<InvalidOperationException>(() => new SelectComponent().SetGroupTemplate(new TextComponent()).ConfigureDefaultGroupTemplate(_ => { }));
    }

    /// <summary>A context menu or a split button's list that holds nothing says nothing: the empty state is the author's to ask for.</summary>
    [Fact]
    public void AMenuAndAKeyValueListHaveNoEmptyStateUntilAskedForOne()
    {
        Assert.False(new MenuComponent().HasEmptyTemplate);
        Assert.False(new KeyValueActionComponent().HasEmptyTemplate);

        AssertConfiguredInPlace(new MenuComponent(), static (host, configure) => host.ConfigureDefaultEmptyTemplate(configure), static host => host.EmptyTemplate);
        AssertConfiguredInPlace(new KeyValueActionComponent(), static (host, configure) => host.ConfigureDefaultEmptyTemplate(configure), static host => host.EmptyTemplate);
    }

    /// <summary>A search's own empty state and the author's words are one template: worded after the search, it is the one the search put in.</summary>
    [Fact]
    public void AMenusSearchAndItsWordedEmptyStateAreOneTemplate()
    {
        MenuComponent menu = new MenuComponent().SetSearch();
        IVisualComponent? searched = menu.EmptyTemplate;

        _ = menu.ConfigureDefaultEmptyTemplate(empty => empty.SetTitle("No chats yet"));

        Assert.Same(searched, menu.EmptyTemplate);
        Assert.Equal(UIPhrase.Text("No chats yet"), ((DefaultEmptyTemplate)menu.EmptyTemplate!).Title);
    }

    [Fact]
    public void APresetsWordsTakeAPhraseWithArguments()
    {
        UIPhrase title = UIPhrase.Of("settings.account", ("name", "Ann"));
        UIPhrase search = UIPhrase.Of("chats.search", ("count", 3));

        Assert.Equal(title, new ActionComponent().SetAction(title, "Plain words").Title);
        Assert.Equal(search, new TextInputComponent().SetSearch(search).Placeholder);
        Assert.Equal(search, ((TextInputComponent)new MenuComponent().SetSearch(search).ToggleContent!).Placeholder);
        Assert.Equal(title, ((TabCaptionComponent)new TabsComponent().AddTab("account", title, new TextComponent()).Regions[TabRegionNames.Caption("account")]).Title);
    }

    /// <summary>A status, a column and a choice take their words as phrases; a status with no title is refused, as an empty one was.</summary>
    [Fact]
    public void AStatusAColumnAndAChoiceTakeAPhrase()
    {
        UIPhrase title = UIPhrase.Of("orders.missing", ("number", 42));
        StatusComponent status = new("search", UIColorStyle.Primary, title, UIPhrase.Of("orders.missing.line", ("days", 3)));

        Assert.Equal(title, status.Words.Title);
        _ = Assert.Throws<ArgumentException>(() => new StatusComponent("search", UIColorStyle.Primary, " "));
        Assert.Equal(title, new TableComponent().AddTextColumn(title, "Number").Columns[0].Caption);
        Assert.Equal(title, UIChoices.Boolean(title, "No")[0].Caption);
        Assert.Equal(UIPhrase.Text("No"), UIChoices.Boolean(title, "No")[1].Caption);
    }

    [Fact]
    public void AStringStillConvertsToTheAuthorsText()
    {
        Assert.Equal(UIPhrase.Text("Account"), new ActionComponent().SetAction("Account").Title);
        Assert.Equal(UIPhrase.Text("Find a chat"), new TextInputComponent().SetSearch("Find a chat").Placeholder);
    }

    private static void AssertConfiguredInPlace<THost>(THost host, Func<THost, Action<DefaultEmptyTemplate>, THost> configure, Func<THost, object?> emptyTemplate)
    {
        DefaultEmptyTemplate? configured = null;

        THost result = configure(host, empty => configured = empty.SetTitle("Nothing here yet."));

        Assert.NotNull(configured);
        Assert.Same(configured, emptyTemplate(result));
    }
}
