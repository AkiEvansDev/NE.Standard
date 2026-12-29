using System;
using System.Linq;
using NE.Standard.UI.Abstractions.Binding;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Templates;
using NE.Standard.UI.Components.Foundation.Items;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Primitives.Items;
using NE.Standard.UI.Primitives.Styling;
using Xunit;

namespace NE.Test.Standard.UI.Items;

/// <summary>
/// What <c>TableComponent</c> builds from its columns: a column definition per call, a template variant keyed by the column, and
/// the host-mode refusals it shares with the items view.
/// </summary>
public sealed class TableComponentTests
{
    [Fact]
    public void TheDefaultEmptyTemplateIsConfiguredInPlaceAndRefusedOnceReplaced()
    {
        DefaultEmptyTemplate? configured = null;
        TableComponent table = new TableComponent().ConfigureDefaultEmptyTemplate(empty => configured = empty.SetTitle("No rows yet."));

        Assert.NotNull(configured);
        Assert.Same(configured, table.EmptyTemplate);
        _ = Assert.Throws<InvalidOperationException>(() => new TableComponent().SetEmptyTemplate(new TextComponent()).ConfigureDefaultEmptyTemplate(_ => { }));
    }

    [Fact]
    public void AColumnIsADefinitionAndATemplateVariantKeyedByIt()
    {
        TableComponent table = new TableComponent()
            .AddTextColumn("Service", "Service")
            .AddColumn("Status", new TextComponent(), UIGridUnit.Absolute(120), UITextAlignment.End, "status");

        Assert.Equal(["1", "status"], table.Columns.Select(column => column.Key));
        Assert.Equal(UIGridUnit.Auto(), table.Columns[0].Width);
        Assert.Equal(UIGridUnit.Absolute(120), table.Columns[1].Width);
        Assert.Equal(UITextAlignment.End, table.Columns[1].Alignment);
        Assert.Equal("column:status", table.Columns[1].TemplateKey);
        Assert.True(((ITemplatedComponent)table).Templates.ContainsKey("column:status"));
    }

    [Fact]
    public void ATextColumnBindsItsTitleToTheRowRelatively()
    {
        TableComponent table = new TableComponent().AddTextColumn("Service", "Service", alignment: UITextAlignment.Center);

        DefaultTextTemplate cell = Assert.IsType<DefaultTextTemplate>(((ITemplatedComponent)table).Templates["column:1"]);
        UIBinding title = Assert.Single(cell.Bindings, binding => binding.Target == TextComponent.TitleProperty);

        Assert.Equal(UIBindingScope.Relative, title.Scope);
        Assert.Equal("Service", title.Source.ToString());
        Assert.Equal(UITextAlignment.Center, cell.TextAlignment);
    }

    [Fact]
    public void ADuplicateColumnKeyIsRefused()
    {
        TableComponent table = new TableComponent().AddTextColumn("Service", "Service", key: "service");

        _ = Assert.Throws<ArgumentException>(() => table.AddTextColumn("Again", "Service", key: "service"));
    }

    [Fact]
    public void AColumnHidesBelowATierByItsKeyAndKeepsItsPlace()
    {
        TableComponent table = new TableComponent()
            .AddTextColumn("Service", "Service", key: "service")
            .AddTextColumn("Owner", "Owner", key: "owner")
            .HideColumnBelow("service", UIResponsiveTier.Md);

        Assert.Equal(UIResponsiveTier.Md, table.Columns[0].HideBelow);
        Assert.Null(table.Columns[1].HideBelow);
        Assert.Equal(["service", "owner"], table.Columns.Select(column => column.Key));
        _ = Assert.Throws<ArgumentException>(() => table.HideColumnBelow("missing", UIResponsiveTier.Md));
    }

    [Fact]
    public void APinnedColumnAfterAnUnpinnedOneIsRefused()
    {
        TableComponent table = new TableComponent()
            .AddTextColumn("Service", "Service", pinned: true)
            .AddTextColumn("Owner", "Owner");

        Assert.True(table.Columns[0].Pinned);
        _ = Assert.Throws<ArgumentException>(() => table.AddTextColumn("Status", "Status", pinned: true));
    }

    [Fact]
    public void ARowClickGoesOnTheRowTemplate()
    {
        TableComponent table = new TableComponent().OnItemClickWithItemKey("Open");

        Assert.NotNull(table.RowTemplate);
        _ = Assert.Single(table.RowTemplate.Events);
    }

    [Fact]
    public void TheHostModesRefuseEachOther()
    {
        Assert.Equal(UIItemsHostMode.Virtualized, new TableComponent().Virtualized().HostMode);
        Assert.Equal(UIItemsHostMode.Windowed, new TableComponent().BindSource("Source").HostMode);
        _ = Assert.Throws<InvalidOperationException>(() => new TableComponent().Virtualized().BindSource("Source"));
        _ = Assert.Throws<InvalidOperationException>(() => new TableComponent().BindSource("Source").Virtualized());
    }

    [Fact]
    public void SetDefaultsUnkeyedColumnsDoNotCollideWithChildUnkeyedColumns()
    {
        TableComponent child = new TableComponent("orders").AddTextColumn("Total", "Total");
        NE.Standard.UI.Components.BuiltIns.Layouts.ContainerComponent host = new NE.Standard.UI.Components.BuiltIns.Layouts.ContainerComponent()
            .SetDefaults<TableComponent>(static table => table.AddTextColumn("Order", "OrderId"))
            .AddChild(child);

        _ = NE.Standard.UI.Compilation.UIViewCompiler.Compile(new TableDefaultsTestView(host), typeof(TableDefaultsTestController));

        Assert.Equal(2, child.Columns.Count);
        Assert.Equal(["Order", "Total"], child.Columns.Select(static column => column.Caption?.Key));
        Assert.NotEqual(child.Columns[0].Key, child.Columns[1].Key);
        Assert.True(((ITemplatedComponent)child).Templates.ContainsKey(child.Columns[0].TemplateKey));
        Assert.True(((ITemplatedComponent)child).Templates.ContainsKey(child.Columns[1].TemplateKey));
    }

    private sealed class TableDefaultsTestView(IVisualComponent content) : NE.Standard.UI.Authoring.Views.UIViewBase, NE.Standard.UI.Authoring.Views.IUIViewDefinition
    {
        public static string ViewKey => "test.table-defaults";

        protected override IVisualComponent CreateContent()
            => content;
    }

    private sealed class TableDefaultsTestController : NE.Standard.UI.Controllers.UIControllerBase;
}
