using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Binding;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Data;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Data;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Web.Abstractions.Rendering;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// A windowed host's first paint heads its rows between neighbours, as the page does after it: a header over a row whose group differs
/// from the row before it, the first row against the group before the window, and each header naming the row it is drawn from. The
/// cases are <c>Client/tests/group-runs-corpus.json</c>, which <c>Client/tests/group-runs.test.ts</c> holds the page's regroup to.
/// </summary>
public sealed partial class WindowGroupsRenderTests
{
    public static TheoryData<int> CaseIndexes()
    {
        TheoryData<int> indexes = [];

        for (var i = 0; i < ReadCorpus().Count; i++)
            indexes.Add(i);

        return indexes;
    }

    [Theory]
    [MemberData(nameof(CaseIndexes))]
    public async Task AWindowIsHeadedAsTheCorpusSays(int index)
    {
        GroupRunsCase corpusCase = ReadCorpus()[index];
        List<object?> rows = [];

        foreach (var row in corpusCase.Rows)
            rows.Add(new FeedRow(row[0]!, row[1]));

        var html = await RenderedView.RenderAsync<FeedView, FeedController>(new WindowValues(corpusCase.GroupBefore, rows));
        List<string> order = Order(html);

        Assert.Equal(corpusCase.Headers, order.Where(static entry => entry.StartsWith('#', StringComparison.Ordinal)).Select(static entry => entry[1..]));

        // Each header stands right above the row it names.
        foreach (var header in corpusCase.Headers)
            Assert.Equal(order.IndexOf($"#{header}") + 1, order.IndexOf(header));
    }

    [Fact]
    public async Task TheHostCarriesTheGroupBeforeItsWindow()
    {
        var html = await RenderedView.RenderAsync<FeedView, FeedController>(new WindowValues("day-1", [new FeedRow("m1", "day-1")]));

        Assert.Contains("data-ui-window-group-before=\"day-1\"", html, StringComparison.Ordinal);
    }

    private static List<GroupRunsCase> ReadCorpus()
    {
        var json = File.ReadAllText(RepositoryPaths.SharedFile("group-runs-corpus.json"));
        GroupRunsCorpus? corpus = JsonSerializer.Deserialize<GroupRunsCorpus>(json, JsonOptions);

        Assert.NotNull(corpus);
        Assert.NotEmpty(corpus.Cases);

        return corpus.Cases;
    }

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private sealed class GroupRunsCorpus
    {
        public List<GroupRunsCase> Cases { get; set; } = [];
    }

    private sealed class GroupRunsCase
    {
        public string? GroupBefore { get; set; }

        public List<string?[]> Rows { get; set; } = [];

        public List<string> Headers { get; set; } = [];
    }

    /// <summary>The rows and headers in the order the render wrote them: a header as <c>#</c> and the row it names, a row by its key.</summary>
    private static List<string> Order(string html)
    {
        List<string> order = [];

        foreach (Match match in RowOrHeaderRegex().Matches(html))
            order.Add(match.Groups["anchor"].Success ? $"#{match.Groups["anchor"].Value}" : match.Groups["key"].Value);

        return order;
    }

    [GeneratedRegex("data-ui-group-anchor=\"(?<anchor>[^\"]+)\"|data-ui-key=\"(?<key>[^\"]+)\"")]
    private static partial Regex RowOrHeaderRegex();

    internal sealed partial class FeedRow(string id, string? group) : RecursiveObservable, IBindableGroup
    {
        [RecursiveMember(false)]
        public string Id { get; } = id;

        [RecursiveMember]
        public partial string? Group { get; set; } = group;
    }

    internal sealed class FeedSource : UIItemSourceBase<FeedRow>
    {
        protected override Task<UIItemWindow<FeedRow>> GetWindowAsync(UIItemWindowRequest request, CancellationToken cancellationToken)
            => Task.FromResult(new UIItemWindow<FeedRow>([]));
    }

    internal sealed partial class FeedController : UIControllerBase
    {
        [RecursiveMember(false)]
        public FeedSource Feed { get; } = new();
    }

    private sealed class FeedView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.window-groups";

        protected override IVisualComponent CreateContent()
            => new ItemsViewComponent()
                .BindSource(nameof(FeedController.Feed))
                .SetTemplate(new TextComponent().BindTitle(nameof(FeedRow.Id), UIBindingScope.Relative))
                .SetGroupTemplate(new TextComponent().BindTitle(nameof(FeedRow.Group), UIBindingScope.Relative));
    }

    /// <summary>The window's rows for the host, and the group the source says lies before them.</summary>
    private sealed class WindowValues(string? groupBefore, IReadOnlyList<object?> rows) : IWebRenderValues
    {
        public bool TryGetValue(UIPropertyAddress address, out object? value)
        {
            value = groupBefore;

            return address.Property.Equals(IItemsHostComponent.WindowGroupBeforeProperty);
        }

        public bool TryGetItems(UIComponentAddress component, out IReadOnlyList<object?> items)
        {
            items = rows;

            return true;
        }
    }
}
