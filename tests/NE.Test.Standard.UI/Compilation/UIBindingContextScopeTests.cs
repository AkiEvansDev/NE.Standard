using System;
using System.Collections.Generic;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Compilation;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Compiled.Views;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Primitives.Binding;
using Xunit;

namespace NE.Test.Standard.UI.Compilation;

/// <summary>What <c>BindContext</c> plus a <c>Relative</c> binding compiles into, at any depth.</summary>
public sealed class UIBindingContextScopeTests
{
    [Fact]
    public void RelativeBindingShouldResolveAgainstAnAncestorsContext()
    {
        Dictionary<string, string> paths = CompilePropertyPaths(new NestedContextView());

        // A component defining no context of its own inherits its parent's verbatim, at any depth.
        Assert.Equal("Model.Title", paths["a"]);
    }

    [Fact]
    public void RelativeContextsShouldComposeToAnyDepth()
    {
        Dictionary<string, string> paths = CompilePropertyPaths(new NestedContextView());

        Assert.Equal("Model.Sub.Title", paths["b"]);
        Assert.Equal("Model.Sub.Leaf.Title", paths["c"]);
    }

    [Fact]
    public void ARootScopedBindingShouldIgnoreTheEnclosingContext()
    {
        Dictionary<string, string> paths = CompilePropertyPaths(new NestedContextView());

        // Root means the controller: the enclosing context is not consulted however deep the component sits.
        Assert.Equal("Title", paths["root"]);
    }

    /// <summary>
    /// A parent-scoped context on an item's own root reads the item the row sits in, as a parent-scoped binding on it does — not
    /// the level above that.
    /// </summary>
    [Fact]
    public void AParentContextOnAnItemRootShouldReadTheEnclosingItem()
    {
        Dictionary<string, string> paths = CompilePropertyPaths(new NestedItemsContextView());

        Assert.Equal("Outer[].Shared.Title", paths["row"]);
        Assert.Equal("Outer[].Shared.Title", paths["sibling"]);
    }

    private static Dictionary<string, string> CompilePropertyPaths(IUIView view)
    {
        CompiledView compiled = UIViewCompiler.Compile(view);
        Dictionary<string, string> paths = [with(StringComparer.Ordinal)];

        foreach (CompiledUIBinding binding in compiled.Bindings.All)
        {
            if (binding.Kind != CompiledUIBindingKind.ComponentProperty)
                continue;

            CompiledUIBindingTemplate template = compiled.Templates.GetRequired(binding.TemplateId);
            paths[compiled.Graph.GetRequired(binding.Address.Component.Id).AuthoringId] = template.Template;
        }

        return paths;
    }
}

internal sealed class NestedContextView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.nested-context";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new CardComponent()
                .BindContext("Model")
                .SetContent(new ContainerComponent()
                    .AddChild(new TextComponent("a").BindTitle("Title", UIBindingScope.Relative))
                    .AddChild(new TextComponent("root").BindTitle("Title"))
                    .AddChild(new CardComponent()
                        .BindContext("Sub", UIBindingScope.Relative)
                        .SetContent(new ContainerComponent()
                            .AddChild(new TextComponent("b").BindTitle("Title", UIBindingScope.Relative))
                            .AddChild(new CardComponent()
                                .BindContext("Leaf", UIBindingScope.Relative)
                                .SetContent(new TextComponent("c").BindTitle("Title", UIBindingScope.Relative))
                            )
                        )
                    )
                )
            );
}

/// <summary>An inner list's row whose context names the outer row's <c>Shared</c>, and a row that binds the same through its title.</summary>
internal sealed class NestedItemsContextView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.nested-items-context";

    protected override IVisualComponent CreateContent()
        => new ItemsViewComponent()
            .BindItems("Outer")
            .SetTemplate(new ContainerComponent()
                .AddChild(new ItemsViewComponent()
                    .BindItems("Inner", UIBindingScope.Relative)
                    .SetTemplate(new TextComponent("row").BindContext("Shared", UIBindingScope.Parent).BindTitle("Title", UIBindingScope.Relative))
                )
                .AddChild(new ItemsViewComponent()
                    .BindItems("Inner", UIBindingScope.Relative)
                    .SetTemplate(new TextComponent("sibling").BindTitle("Shared.Title", UIBindingScope.Parent))
                )
            );
}
