using System;
using System.Linq;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Application;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Compilation;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Compiled.Views;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Components.BuiltIns.Templates;
using NE.Standard.UI.Localization;
using NE.Standard.UI.Primitives.Localization;
using NE.Standard.UI.Shell.Localization;
using Xunit;

namespace NE.Test.Standard.UI.Localization;

/// <summary>
/// Under key prefixes, a view's static text that starts with none and is not marked content is reported as unkeyed — what an author
/// meant as a word and forgot to key — while keys, phrases (a key by construction, an item's words among them), content, a subtree
/// marked content, bound values and wordless marks stay silent.
/// </summary>
public sealed class UIUnkeyedWordsTests
{
    [Fact]
    public void StaticTextWithoutAPrefixShouldBeReportedUnkeyed()
    {
        UIMissingWords missing = new(NullLogger.Instance);

        new UIUnkeyedWords(["app."], missing).Inspect(UIViewCompiler.Compile(new UITestUnkeyedWordsView()), typeof(UITestUnkeyedWordsView));

        Assert.Equal(["Add passive", "Apple"], Unkeyed(missing));
        Assert.All(missing.Snapshot(), static word => Assert.Equal(string.Empty, word.Language));
    }

    /// <summary>The subtree mark is the report's alone: the text under it compiles as translatable as it did.</summary>
    [Fact]
    public void AContentTreeShouldChangeNothingButTheReport()
    {
        CompiledView view = UIViewCompiler.Compile(new UITestUnkeyedWordsView());
        UIComponentId sample = view.Graph.GetRequiredComponentId("sample");

        Assert.True(view.State.TryGetValue(sample, ITextBaseComponent.TitleProperty, out CompiledUIPropertyValue? title));
        Assert.True(title.IsTranslatable);
        Assert.False(title.IsContent);
    }

    /// <summary>
    /// A table's caption is judged at its column, named by the table and the column's key; a column marked content, and every column
    /// of a table whose columns are marked <c>AsContent</c>, stay silent.
    /// </summary>
    [Fact]
    public void AColumnsCaptionShouldBeJudgedAtItsColumnUnlessItIsContent()
    {
        RecordingLogger log = new();
        UIMissingWords missing = new(log);

        new UIUnkeyedWords(["app."], missing).Inspect(UIViewCompiler.Compile(new UITestUnkeyedCaptionsView()), typeof(UITestUnkeyedCaptionsView));

        Assert.Equal(["Cost"], Unkeyed(missing));
        Assert.Contains(log.Lines, static line => line.Contains("standard.table 'roster', Columns 'cost'", StringComparison.Ordinal));
    }

    /// <summary>The columns marked content compile as content, so the page shows every caption as written.</summary>
    [Fact]
    public void ContentColumnsShouldCompileAsContent()
    {
        CompiledView view = UIViewCompiler.Compile(new UITestUnkeyedCaptionsView());

        Assert.True(view.State.TryGetValue(view.Graph.GetRequiredComponentId("stats"), TableComponent.ColumnsProperty, out CompiledUIPropertyValue? stats));
        Assert.True(stats.IsContent);
        Assert.False(stats.IsTranslatable);
        Assert.True(view.State.TryGetValue(view.Graph.GetRequiredComponentId("roster"), TableComponent.ColumnsProperty, out CompiledUIPropertyValue? roster));
        Assert.False(roster.IsContent);
    }

    [Fact]
    public void TheApplicationShouldReportUnkeyedTextOnlyUnderPrefixesWithTheReportOn()
    {
        IUIMissingWords reported = Build(prefixes: true, report: true).MissingWords!;

        Assert.Equal(["Add passive", "Apple"], Unkeyed(reported));
        Assert.Empty(Build(prefixes: false, report: true).MissingWords!.Snapshot());
        Assert.Null(Build(prefixes: true, report: false).MissingWords);
    }

    private static UIApplication Build(bool prefixes, bool report)
    {
        using ServiceProvider services = new ServiceCollection().BuildServiceProvider();

        return new UIApplicationBuilder()
            .ConfigureLocalization(options =>
            {
                options.ReportMissingWords = report;

                if (prefixes)
                    options.KeyPrefixes.Add("app.");
            })
            .Route<UITestUnkeyedWordsView>("/unkeyed")
            .Build(services);
    }

    private static string[] Unkeyed(IUIMissingWords missing)
        => [.. missing.Snapshot().Where(static word => word.Kind == UIMissingWordKind.Unkeyed).Select(static word => word.Key).Order(StringComparer.Ordinal)];
}

internal sealed class UITestUnkeyedCaptionsView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.unkeyed-captions";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new TableComponent("roster")
                .AddTextColumn("Cost", nameof(TextItem.Title), key: "cost")
                .AddTextColumn("AP", nameof(TextItem.Title), key: "ap", content: true)
                .AddTextColumn("app.name", nameof(TextItem.Title), key: "name")
                .AddTextColumn(string.Empty, nameof(TextItem.Title), key: "blank")
                .AddTextColumn(UIPhrase.Of("cost.in", ("unit", "EUR")), nameof(TextItem.Title), key: "keyed")
            )
            .AddChild(new TableComponent("stats")
                .AsContent(TableComponent.ColumnsProperty)
                .AddTextColumn("SPD", nameof(TextItem.Title))
            );
}

internal sealed class UITestUnkeyedWordsView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.unkeyed-words";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new TextComponent("unkeyed").SetTitle("Add passive"))
            .AddChild(new TextComponent("keyed").SetTitle("app.add-passive").SetDescription("ui.picker.today"))
            .AddChild(new TextComponent("content").SetTitle("HP").AsContent(ITextBaseComponent.TitleProperty))
            .AddChild(new TextComponent("mark").SetTitle("— 404"))
            .AddChild(new TextComponent("phrase").SetTitle(UIPhrase.Of("Add passive")))
            .AddChild(new TextComponent("address").SetTitle("/settings/profile").SetDescription("#Account"))
            .AddChild(new ItemsViewComponent()
                .SetItems([
                    new TextItem { Id = "apple", Title = "Apple" },
                    new TextItem { Id = "pear", Title = "Pear", IsContent = true },
                    new TextItem { Id = "plum", Title = "app.plum" },
                    new TextItem { Id = "fig", Title = UIPhrase.Of("Fig"), Description = UIPhrase.Of("Ripe", ("count", 2)) }
                ])
                .SetTemplate(new DefaultTextTemplate(binds: true))
            )
            .AddChild(new ContainerComponent()
                .AsContentTree()
                .AddChild(new TextComponent("sample").SetTitle("Save the draft"))
                .AddChild(new ItemsViewComponent()
                    .SetItems([new TextItem { Id = "cherry", Title = "Cherry" }])
                    .SetTemplate(new DefaultTextTemplate(binds: true))
                )
            );
}
