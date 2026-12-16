using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Compilation;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Compiled.Views;
using NE.Standard.UI.Primitives.Styling;

namespace NE.Test.Standard.UI.Extensions;

/// <summary>What the compiler stands level with captioned fields' boxes in a preset's tree: it decides, the preset only arranges.</summary>
internal sealed class CompiledFieldBoxes(IVisualComponent root)
{
    private readonly CompiledView _view = UIViewCompiler.Compile(new ContentView(root), null);

    /// <summary>The alignment <paramref name="component"/> compiled to, or null where it stands where it is laid out.</summary>
    public UIResponsive<UIFieldBoxAlignment>? Of(IVisualComponent component)
        => _view.State.TryGetValue(_view.Graph.GetRequiredComponentId(component.Id), IVisualComponent.AlignWithFieldBoxesProperty, out CompiledUIPropertyValue? value) && value.Value is UIResponsive<UIFieldBoxAlignment> boxes ? boxes : null;

    private sealed class ContentView(IVisualComponent root) : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.compiled-field-boxes";

        protected override IVisualComponent CreateContent()
            => root;
    }
}
