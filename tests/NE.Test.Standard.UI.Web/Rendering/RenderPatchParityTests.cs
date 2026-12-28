using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Binding.Properties;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Authoring.BuiltIns;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Compiled.Indexes;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Compiled.Views;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Indicators;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using NE.Standard.UI.Primitives.Json;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Web.Abstractions.Rendering;
using NE.Standard.UI.Web.Hosting;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// The server half of the first-paint-against-patch check: each case's value rendered statically gives the element state the corpus
/// records, and the property registers the operations it records. The client half, <c>Client/tests/render-patch.test.ts</c>, applies
/// those operations to each recorded state and expects the next; both read <c>Client/tests/render-patch-corpus.json</c>.
/// </summary>
public sealed partial class RenderPatchParityTests
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly JsonSerializerOptions WireJsonOptions = UIWireJson.CreateOptions();
    private static readonly Lazy<CachedCorpus> Corpus = new(ReadCorpus);
    private static readonly Lazy<Task<CachedResolution>> Resolution = new(CreateResolutionAsync);

    public static TheoryData<string> CaseNames()
    {
        TheoryData<string> names = [];

        foreach (RenderPatchCase corpusCase in Corpus.Value.Cases)
            names.Add(corpusCase.Name);

        return names;
    }

    [Fact]
    public void EveryRenderPropertySiteShouldBeInTheCorpus()
    {
        var root = RepositoryPaths.Root();
        string[] directories =
        [
            Path.Combine(root, "src", "Platforms", "Web", "NE.Standard.UI.Web.Renderers.Foundation"),
            Path.Combine(root, "src", "Platforms", "Web", "NE.Standard.UI.Web.Renderers")
        ];

        HashSet<string> sites = [with(StringComparer.Ordinal)];

        foreach (var directory in directories)
        {
            foreach (var file in Directory.EnumerateFiles(directory, "*.cs", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
            {
                var fileName = Path.GetFileName(file);
                var index = 0;

                foreach (var line in File.ReadLines(file))
                {
                    var trimmed = line.TrimStart();

                    if (trimmed.StartsWith("//", StringComparison.Ordinal))
                        continue;

                    if (fileName == "WebComponentRendererBase.cs" && trimmed.Contains("WebRenderValueKind RenderProperty", StringComparison.Ordinal))
                        break;

                    if (RenderPropertyCall().IsMatch(line))
                    {
                        index++;
                        _ = sites.Add($"{fileName}#{index}");
                    }
                }
            }
        }

        HashSet<string> covered = [.. Corpus.Value.Cases.Select(static entry => entry.Site)];
        List<string> missing = [.. sites.Except(covered, StringComparer.Ordinal).Order(StringComparer.Ordinal)];
        List<string> extra = [.. covered.Except(sites, StringComparer.Ordinal).Order(StringComparer.Ordinal)];

        Assert.True(missing.Count == 0 && extra.Count == 0, $"Missing sites: [{string.Join(", ", missing)}]; Extra sites: [{string.Join(", ", extra)}]");
    }

    [Theory]
    [MemberData(nameof(CaseNames))]
    public async Task AFirstPaintShouldLeaveWhatItsPatchWrites(string name)
    {
        RenderPatchCase corpusCase = Corpus.Value.ByName[name];
        List<string> failures = [];
        JsonNode? operations = null;

        foreach (RenderPatchState state in corpusCase.States)
        {
            (var html, JsonNode? registered, CompiledUIBinding binding) = await RenderAsync(corpusCase, state.Value, operations is null);

            operations ??= registered;

            // A null the server never sends is no case: a bound null goes out as the authored value or the property's default.
            if (state.Value.ValueKind == JsonValueKind.Null && binding.TargetFallbackValue is not null)
                failures.Add($"a null is sent as '{binding.TargetFallbackValue}', so the null state cannot reach the page.");

            RenderPatchState actual = ReadState(corpusCase, state.Value, FindElement(html, corpusCase));

            if (!SameState(state, actual))
                failures.Add($"value {state.Value.GetRawText()}: the corpus records {Write(state)}, the first paint writes {Write(actual)}.");
        }

        if (!JsonNode.DeepEquals(operations, JsonNode.Parse(corpusCase.Operations.GetRawText())))
            failures.Add($"the corpus records operations {corpusCase.Operations.GetRawText()}, the property registers {operations?.ToJsonString()}.");

        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures));
    }

    private static async Task<(string Html, JsonNode? Operations, CompiledUIBinding Binding)> RenderAsync(RenderPatchCase corpusCase, JsonElement value, bool includeOperations)
    {
        CachedResolution cached = await Resolution.Value.ConfigureAwait(true);
        UIComponentId componentId = cached.Resolution.View.Graph.GetRequiredComponentId(corpusCase.Component);
        CompiledUIBinding binding = cached.Bindings[(componentId, corpusCase.Property)];

        // As the wire carries it: the property's own type, read from the JSON a push sends.
        var typed = JsonSerializer.Deserialize(value.GetRawText(), binding.TargetValueType ?? typeof(object), WireJsonOptions);
        WebRenderResult render = cached.Renderer.Render(cached.Resolution, new CaseRenderValues(componentId, corpusCase.Property, typed));

        JsonNode? operations = includeOperations ? FindOperations(WebShellRenderer.SerializeMetadata(render.Metadata), componentId, corpusCase.Property) : null;

        return (RenderedView.Write(render), operations, binding);
    }

    private static async Task<CachedResolution> CreateResolutionAsync()
    {
#pragma warning disable CA2000 // Cached for the test process lifetime.
        ServiceProvider provider = RenderedView.CreateProvider<RenderedViewWebStartup<RenderPatchView, RenderedViewController>, RenderedViewUIStartup<RenderPatchView, RenderedViewController>>();
#pragma warning restore CA2000
        IWebViewRenderer renderer = provider.GetRequiredService<IWebViewRenderer>();
        UIViewResolution resolution = await RenderedView.ResolveAsync(provider).ConfigureAwait(true);

        UIViewResolution bound = BindRenderOnlyProperties(resolution);
        Dictionary<(UIComponentId Component, string Property), CompiledUIBinding> bindings = [];

        foreach (CompiledUIBinding candidate in bound.View.Bindings.All)
            _ = bindings.TryAdd((candidate.Address.Component.Id, candidate.Address.Property.Name), candidate);

        return new CachedResolution(renderer, bound, bindings.ToFrozenDictionary());
    }

    private static UIViewResolution BindRenderOnlyProperties(UIViewResolution resolution)
    {
        (string Component, UIProperty Property, Type ValueType)[] renderOnly =
        [
            ("patch-switcher-title", ISwitcherComponent.TitleProperty, typeof(string)),
            ("patch-image-fallback-src", ImageComponent.FallbackSourceProperty, typeof(string)),
            ("patch-container-columns", ContainerComponent.ColumnsProperty, typeof(IReadOnlyList<UIResponsive<UIGridUnit>>))
        ];
        CompiledUIBinding prototype = resolution.View.Bindings.All[0];
        List<CompiledUIBinding> bindings = [.. resolution.View.Bindings.All];
        Dictionary<UIComponentId, UIComponentState> states = resolution.View.State.All.ToDictionary(state => state.ComponentId);
        var nextBindingId = bindings.Max(binding => binding.Id.Value) + 1;

        foreach ((var componentName, UIProperty property, Type valueType) in renderOnly)
        {
            UIComponentId componentId = resolution.View.Graph.GetRequiredComponentId(componentName);
            UIBindingId bindingId = new(nextBindingId++);

            bindings.Add(new CompiledUIBinding
            {
                Id = bindingId,
                Kind = CompiledUIBindingKind.ComponentProperty,
                Address = new UIPropertyAddress(componentId, property),
                SourceId = prototype.SourceId,
                TemplateId = prototype.TemplateId,
                Mode = prototype.Mode,
                TargetValueType = valueType
            });

            List<CompiledUIPropertyValue> values = states.TryGetValue(componentId, out UIComponentState? existing)
                ? [.. existing.All.Where(entry => entry.Property != property)]
                : [];

            values.Add(new CompiledUIPropertyValue
            {
                Property = property,
                IsContent = true,
                IsBind = true,
                BindingId = bindingId
            });
            states[componentId] = new UIComponentState(componentId, [.. values]);
        }

        CompiledView view = new()
        {
            Title = resolution.View.Title,
            TitleArguments = resolution.View.TitleArguments,
            Options = resolution.View.Options,
            Regions = resolution.View.Regions,
            Dialogs = resolution.View.Dialogs,
            Graph = resolution.View.Graph,
            State = new UIComponentStateIndex([.. states.Values]),
            Sources = resolution.View.Sources,
            Templates = resolution.View.Templates,
            Contexts = resolution.View.Contexts,
            Bindings = new UICompiledBindingIndex([.. bindings], resolution.View.Sources, resolution.View.Templates),
            Interactions = resolution.View.Interactions,
            Events = resolution.View.Events,
            Validations = resolution.View.Validations,
            ItemProjections = resolution.View.ItemProjections,
            Warnings = resolution.View.Warnings,
            Fingerprint = resolution.View.Fingerprint
        };

        return new UIViewResolution
        {
            Route = resolution.Route,
            Navigation = resolution.Navigation,
            View = view,
            Session = resolution.Session,
            Connection = resolution.Connection,
            IssuedSecret = resolution.IssuedSecret
        };
    }

    /// <summary>The operations the page is sent for the component's binding of the property, decoded from compact v2 metadata.</summary>
    private static JsonArray? FindOperations(string metadataJson, UIComponentId componentId, string property)
    {
        JsonNode metadata = JsonNode.Parse(metadataJson)!;
        var strings = metadata["s"]?.AsArray().Select(static node => node!.GetValue<string>()).ToArray() ?? [];
        JsonArray? bindings = metadata["b"]?.AsArray();
        JsonArray? definitions = metadata["pd"]?.AsArray();

        if (bindings is null || definitions is null)
            return null;

        foreach (JsonNode? bindingNode in bindings)
        {
            JsonArray binding = bindingNode!.AsArray();
            if (binding[1]!.GetValue<int>() != componentId.Value)
                continue;

            var propertyIdIndex = binding[2]!.GetValue<int>();

            foreach (JsonNode? defNode in definitions)
            {
                JsonArray def = defNode!.AsArray();
                if (def[0]!.GetValue<int>() != propertyIdIndex || strings[def[2]!.GetValue<int>()] != property)
                    continue;

                JsonArray result = [];
                foreach (JsonNode? opNode in def[3]!.AsArray())
                {
                    JsonArray tuple = opNode!.AsArray();
                    JsonObject decoded = new() { ["kind"] = strings[tuple[0]!.GetValue<int>()] };

                    if (tuple.Count > 1 && tuple[1]!.GetValue<int>() is >= 0 and var targetIdx)
                        decoded["target"] = strings[targetIdx];
                    if (tuple.Count > 2 && tuple[2]!.GetValue<int>() is >= 0 and var nameIdx)
                        decoded["name"] = strings[nameIdx];
                    if (tuple.Count > 3 && tuple[3]!.GetValue<int>() is >= 0 and var converterIdx)
                        decoded["converter"] = strings[converterIdx];
                    if (tuple.Count > 4 && tuple[4]!.GetValue<int>() is >= 0 and var conditionIdx)
                        decoded["condition"] = strings[conditionIdx];
                    if (tuple.Count > 5 && tuple[5]!.GetValue<int>() is >= 0 and var valueIdx)
                        decoded["value"] = strings[valueIdx];

                    var flags = tuple.Count > 6 ? tuple[6]!.GetValue<int>() : 0;
                    if ((flags & 1) != 0)
                        decoded["optional"] = true;
                    if ((flags & 2) != 0)
                        decoded["convertsNull"] = true;

                    result.Add(decoded);
                }

                return result;
            }
        }

        return null;
    }

    /// <summary>The opening tag of the case's element: the component's root, or the first element inside it wearing the class named.</summary>
    private static FoundElement FindElement(string html, RenderPatchCase corpusCase)
    {
        var marker = html.IndexOf($"data-ui-name=\"{corpusCase.Component}\"", StringComparison.Ordinal);

        Assert.True(marker >= 0, $"No component '{corpusCase.Component}' in the render.");

        foreach (Match tag in OpeningTag().Matches(html, html.LastIndexOf('<', marker, StringComparison.Ordinal)))
        {
            var tagName = tag.Groups[1].Value;
            Dictionary<string, string> attributes = ReadAttributes(tag.Value);

            if (corpusCase.Element == "root" || (attributes.TryGetValue("class", out var classes) && classes.Split(' ').Contains(corpusCase.Element)))
            {
                var afterOpen = tag.Index + tag.Length;
                var nextTag = html.IndexOf('<', afterOpen, StringComparison.Ordinal);
                var innerText = nextTag > afterOpen ? WebUtility.HtmlDecode(html[afterOpen..nextTag]) : "";

                return new FoundElement(tagName, attributes, innerText);
            }
        }

        throw new InvalidOperationException($"No element '{corpusCase.Element}' in component '{corpusCase.Component}'.");
    }

    private static Dictionary<string, string> ReadAttributes(string tag)
    {
        Dictionary<string, string> attributes = [with(StringComparer.Ordinal)];

        foreach (Match attribute in TagAttribute().Matches(tag))
            attributes[attribute.Groups[1].Value] = WebUtility.HtmlDecode(attribute.Groups[2].Success ? attribute.Groups[2].Value : "");

        return attributes;
    }

    /// <summary>What the element holds of the attributes, classes and style properties the case watches.</summary>
    private static RenderPatchState ReadState(RenderPatchCase corpusCase, JsonElement value, FoundElement element)
    {
        Dictionary<string, string> styles = ParseStyles(element.Attributes);
        HashSet<string> classes = element.Attributes.TryGetValue("class", out var classList) ? [.. classList.Split(' ', StringSplitOptions.RemoveEmptyEntries)] : [];
        Dictionary<string, JsonElement>? properties = null;

        if (corpusCase.Properties is { Count: > 0 })
        {
            properties = [with(StringComparer.Ordinal)];

            foreach (var property in corpusCase.Properties)
            {
                if (property == "checked")
                {
                    properties[property] = JsonSerializer.SerializeToElement(element.Attributes.ContainsKey("checked"), JsonOptions);
                }
                else if (property == "value")
                {
                    var textValue = element.TagName == "textarea"
                        ? (element.InnerText.StartsWith('\n', StringComparison.Ordinal) ? element.InnerText[1..] : element.InnerText)
                        : element.Attributes.GetValueOrDefault("value", "");
                    properties[property] = JsonSerializer.SerializeToElement(textValue, JsonOptions);
                }
            }
        }

        return new RenderPatchState
        {
            Value = value,
            Attributes = corpusCase.Attributes.Where(element.Attributes.ContainsKey).ToDictionary(attribute => attribute, attribute => element.Attributes[attribute], StringComparer.Ordinal),
            Classes = [.. corpusCase.Classes.Where(classes.Contains)],
            Styles = corpusCase.Styles.Where(styles.ContainsKey).ToDictionary(property => property, property => styles[property], StringComparer.Ordinal),
            Text = corpusCase.Text == true ? element.InnerText : null,
            Properties = properties
        };
    }

    private static Dictionary<string, string> ParseStyles(Dictionary<string, string> attributes)
    {
        Dictionary<string, string> styles = [with(StringComparer.Ordinal)];

        if (attributes.TryGetValue("style", out var style))
        {
            foreach (var declaration in style.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                var separator = declaration.IndexOf(':', StringComparison.Ordinal);

                if (separator > 0)
                    styles[declaration[..separator].Trim()] = declaration[(separator + 1)..].Trim();
            }
        }

        return styles;
    }

    private static bool SameState(RenderPatchState expected, RenderPatchState actual)
        => SameMap(expected.Attributes, actual.Attributes)
            && expected.Classes.Order(StringComparer.Ordinal).SequenceEqual(actual.Classes.Order(StringComparer.Ordinal))
            && SameMap(expected.Styles, actual.Styles)
            && expected.Text == actual.Text
            && SameJsonMap(expected.Properties, actual.Properties);

    private static bool SameMap(Dictionary<string, string> left, Dictionary<string, string> right)
        => left.Count == right.Count && left.All(entry => right.TryGetValue(entry.Key, out var value) && value == entry.Value);

    private static bool SameJsonMap(Dictionary<string, JsonElement>? left, Dictionary<string, JsonElement>? right)
    {
        if (left is null || left.Count == 0)
            return right is null || right.Count == 0;

        return right is not null
            && left.Count == right.Count
            && left.All(entry => right.TryGetValue(entry.Key, out JsonElement value) && entry.Value.GetRawText() == value.GetRawText());
    }

    private static string Write(RenderPatchState state)
        => JsonSerializer.Serialize(new { attributes = state.Attributes, classes = state.Classes, styles = state.Styles, text = state.Text, properties = state.Properties }, JsonOptions);

    private static CachedCorpus ReadCorpus()
    {
        var json = File.ReadAllText(RepositoryPaths.SharedFile("render-patch-corpus.json"));
        RenderPatchCorpus? corpus = JsonSerializer.Deserialize<RenderPatchCorpus>(json, JsonOptions);

        Assert.NotNull(corpus);
        Assert.NotEmpty(corpus.Cases);

        return new CachedCorpus(corpus.Cases, corpus.Cases.ToFrozenDictionary(static entry => entry.Name, StringComparer.Ordinal));
    }

    [GeneratedRegex("<([a-zA-Z0-9-]+)[^>]*>")]
    private static partial Regex OpeningTag();

    [GeneratedRegex("""\s([^\s=>/]+)(?:="([^"]*)")?""")]
    private static partial Regex TagAttribute();

    [GeneratedRegex(@"\bRenderProperty\b")]
    private static partial Regex RenderPropertyCall();

    private sealed record CachedCorpus(IReadOnlyList<RenderPatchCase> Cases, FrozenDictionary<string, RenderPatchCase> ByName);

    private sealed record CachedResolution(IWebViewRenderer Renderer, UIViewResolution Resolution, FrozenDictionary<(UIComponentId Component, string Property), CompiledUIBinding> Bindings);

    private sealed record FoundElement(string TagName, Dictionary<string, string> Attributes, string InnerText);

    private sealed class RenderPatchCorpus
    {
        public required List<RenderPatchCase> Cases { get; init; }
    }

    private sealed class RenderPatchCase
    {
        public required string Name { get; init; }

        public string Site { get; init; } = "";

        public required string Component { get; init; }

        public required string Property { get; init; }

        public required string Element { get; init; }

        public List<string> Attributes { get; init; } = [];

        public List<string> Classes { get; init; } = [];

        public List<string> Styles { get; init; } = [];

        public bool? Text { get; init; }

        public List<string>? Properties { get; init; }

        public JsonElement Operations { get; init; }

        public List<RenderPatchState> States { get; init; } = [];
    }

    private sealed class RenderPatchState
    {
        public JsonElement Value { get; init; }

        public Dictionary<string, string> Attributes { get; init; } = [];

        public List<string> Classes { get; init; } = [];

        public Dictionary<string, string> Styles { get; init; } = [];

        public string? Text { get; init; }

        public Dictionary<string, JsonElement>? Properties { get; init; }
    }

    /// <summary>The one value the case renders, on its own component; every other bound property has none.</summary>
    private sealed class CaseRenderValues(UIComponentId componentId, string property, object? value) : IWebRenderValues
    {
        public bool TryGetValue(UIPropertyAddress address, out object? result)
        {
            var matches = address.Component.Id == componentId && address.Property.Name == property;

            result = matches ? value : null;
            return matches;
        }

        public bool TryGetItems(UIComponentAddress component, out IReadOnlyList<object?> items)
        {
            items = [];
            return false;
        }
    }

    /// <summary>One component per case, each property bound so the render reads the case's value.</summary>
    private sealed class RenderPatchView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.render-patch";

        private const string Path = nameof(RenderedViewController.Text);

        protected override IVisualComponent CreateContent()
            => new ContainerComponent()
                .AddChild(new ButtonComponent("patch-button").SetTitle("Bold").Bind(ButtonComponent.PressedProperty, Path))
                .AddChild(new ButtonComponent("patch-button-shape").SetIcon("ne-send").SetTooltip("Send").Bind(ButtonComponent.ShapeProperty, Path))
                .AddChild(new TextInputComponent("patch-input").SetTitle("Name").Bind(IPlaceholderInputComponent.PlaceholderProperty, Path).Bind(TextInputComponent.DebounceMillisecondsProperty, Path).Bind(ITextEntryInputComponent.TriggerItemsProperty, Path))
                .AddChild(new TextAreaComponent("patch-area").SetTitle("Notes").Bind(TextAreaComponent.DebounceMillisecondsProperty, Path))
                .AddChild(new SearchComponent("patch-search").SetTitle("Find").Bind(SearchComponent.DebounceMillisecondsProperty, Path).Bind(SearchComponent.MinSearchLengthProperty, Path))
                .AddChild(new MultiSelectComponent("patch-multi").SetTitle("Tags").Bind(MultiSelectComponent.MaxSelectedProperty, Path))
                .AddChild(new GridSplitterComponent("patch-splitter").Bind(GridSplitterComponent.StepProperty, Path))
                .AddChild(new GridSplitterComponent("patch-splitter-position").Bind(GridSplitterComponent.PositionProperty, Path))
                .AddChild(new PaneContainerComponent("patch-pane-layout").Bind(PaneContainerComponent.LayoutProperty, Path))
                .AddChild(new TreeComponent("patch-tree").SetItems([]).Bind(TreeComponent.IndentProperty, Path))
                .AddChild(new TextComponent("patch-layer").SetTitle("Layer").Bind(IVisualComponent.ZIndexProperty, Path))
                .AddChild(new TextComponent("patch-badge").SetTitle("Inbox").SetBadgeTitle("3").Bind(ITextBaseComponent.BadgeColorProperty, Path))
                .AddChild(new ContainerComponent("patch-surface").Bind(ISurfaceComponent.BackgroundImageFitProperty, Path))
                .AddChild(new CollapsiblePanelComponent("patch-panel").SetShowCollapseToggle(true).Bind(ICollapsibleComponent.ExpandedProperty, Path))
                .AddChild(new ProgressComponent("patch-progress").Bind(ProgressComponent.ValueProperty, Path))
                .AddChild(new TextComponent("patch-badge-title").SetTitle("Inbox").Bind(ITextBaseComponent.BadgeTitleProperty, Path))
                .AddChild(new TextComponent("patch-badge-icon").SetTitle("Inbox").Bind(ITextBaseComponent.BadgeIconProperty, Path))
                .AddChild(new TextComponent("patch-badge-placement").SetTitle("Inbox").SetBadgeTitle("3").Bind(ITextBaseComponent.BadgePlacementProperty, Path))
                .AddChild(new TextComponent("patch-description").SetTitle("Note").Bind(ITextComponent.DescriptionProperty, Path))
                .AddChild(new TextComponent("patch-description-type").SetTitle("Note").SetDescription("More").Bind(ITextComponent.DescriptionTypeProperty, Path))
                .AddChild(new ButtonComponent("patch-align").SetTitle("Save").Bind(ITextComponent.TextAlignmentProperty, Path))
                .AddChild(new TextComponent("patch-enabled").SetTitle("Off").Bind(IVisualComponent.EnabledProperty, Path))
                .AddChild(new TextComponent("patch-loading").SetTitle("Busy").Bind(IVisualComponent.LoadingProperty, Path))
                .AddChild(new TextComponent("patch-loading-style").SetTitle("Busy").Bind(IVisualComponent.LoadingStyleProperty, Path))
                .AddChild(new SurfaceComponent("patch-link").Bind(ILinkableComponent.UrlProperty, Path))
                .AddChild(new MenuItemComponent("patch-menu-check").SetKind(UIMenuItemKind.Check).SetTitle("Wrap lines").Bind(MenuItemComponent.CheckedProperty, Path))
                .AddChild(new TextComponent("patch-badge-variant").SetTitle("Inbox").SetBadgeTitle("3").Bind(ITextBaseComponent.BadgeVariantProperty, Path))
                .AddChild(new TextComponent("patch-badge-fill").SetTitle("Inbox").SetBadgeTitle("3").Bind(ITextBaseComponent.BadgeFillProperty, Path))
                .AddChild(new ContainerComponent("patch-border-color").Bind(IBorderedComponent.BorderColorProperty, Path))
                .AddChild(new ContainerComponent("patch-border-thickness").Bind(IBorderedComponent.BorderThicknessProperty, Path))
                .AddChild(new BadgeComponent("patch-badge-icon-size").SetIcon("ne-star").Bind(BadgeComponent.IconSizeProperty, Path))
                .AddChild(new IconComponent("patch-icon-size").SetIcon("ne-star").Bind(IconComponent.SizeProperty, Path))
                .AddChild(new TextComponent("patch-glyph-size").SetTitle("Star").SetIcon("ne-star").Bind(ITextBaseComponent.IconSizeProperty, Path))
                .AddChild(new IconComponent("patch-icon-shape").Bind(IconComponent.ShapeProperty, Path))
                .AddChild(new IconComponent("patch-icon-fallback").SetIcon("ne-star").Bind(IconComponent.IconFallbackProperty, Path))
                .AddChild(new TextInputComponent("patch-form-joined").SetTitle("Name").Bind(IInputComponent.FormIdProperty, Path))
                .AddChild(new RadioGroupComponent("patch-form-unjoined").SetTitle("Role").Bind(IInputComponent.FormIdProperty, Path))
                .AddChild(new TextInputComponent("patch-escape").SetTitle("Filter").OnEscape(nameof(RenderedViewController.Act)).Bind(TextInputComponent.CancelOnEscapeProperty, Path))
                .AddChild(new NumberInputComponent("patch-number-placeholder").SetTitle("Amount").Bind(IPlaceholderInputComponent.PlaceholderProperty, Path))
                .AddChild(new TextAreaComponent("patch-area-placeholder").SetTitle("Bio").Bind(IPlaceholderInputComponent.PlaceholderProperty, Path))
                .AddChild(new TextInputComponent("patch-clearable").SetTitle("Name").Bind(IClearableInputComponent.ShowClearButtonProperty, Path))
                .AddChild(new TextInputComponent("patch-maxlength").SetTitle("Code").Bind(ITextLengthComponent.MaxLengthProperty, Path))
                .AddChild(new TextInputComponent("patch-readonly-input").SetTitle("Name").Bind(IInputComponent.IsReadOnlyProperty, Path))
                .AddChild(new CheckboxComponent("patch-readonly-aria").SetTitle("Agree").Bind(IInputComponent.IsReadOnlyProperty, Path))
                .AddChild(new CalendarComponent("patch-readonly-mark").Bind(IInputComponent.IsReadOnlyProperty, Path))
                .AddChild(new FileInputComponent("patch-readonly-pick").SetTitle("File").Bind(IInputComponent.IsReadOnlyProperty, Path))
                .AddChild(new FileInputComponent("patch-max-file-size").SetTitle("File").Bind(IMaxFileSizeComponent.MaxFileSizeProperty, Path))
                .AddChild(new FileInputComponent("patch-file-accept").SetTitle("File").Bind(IFileAcceptComponent.AcceptProperty, Path))
                .AddChild(new FileInputComponent("patch-file-selection").SetTitle("File").Bind(IFilePickerInputComponent.SelectionIdProperty, Path))
                .AddChild(new ContainerComponent("patch-overflow").Bind(IOverflowComponent.OverflowProperty, Path))
                .AddChild(new TextComponent("patch-width").SetTitle("Box").Bind(IVisualComponent.WidthProperty, Path))
                .AddChild(new TextComponent("patch-margin").SetTitle("Box").Bind(IVisualComponent.MarginProperty, Path))
                .AddChild(new ContainerComponent("patch-padding").Bind(ISurfaceComponent.PaddingProperty, Path))
                .AddChild(new ScrollContainerComponent("patch-scroll-x").Bind(IScrollableComponent.HorizontalScrollProperty, Path))
                .AddChild(new ScrollContainerComponent("patch-scroll-y").Bind(IScrollableComponent.VerticalScrollProperty, Path))
                .AddChild(new ScrollContainerComponent("patch-scroll-snap").Bind(IScrollableComponent.ScrollSnapProperty, Path))
                .AddChild(new ScrollContainerComponent("patch-scroll-anchor").Bind(IScrollableComponent.ScrollAnchorProperty, Path))
                .AddChild(new ScrollContainerComponent("patch-scroll-anchor-smooth").Bind(IScrollableComponent.ScrollAnchorSmoothProperty, Path))
                .AddChild(new ScrollContainerComponent("patch-scroll-fade").Bind(IScrollableComponent.ScrollFadeProperty, Path))
                .AddChild(new ItemsViewComponent("patch-selection-style").Bind(ISelectionStyleComponent.SelectionStyleProperty, Path))
                .AddChild(new ContainerComponent("patch-background").Bind(ISurfaceComponent.BackgroundProperty, Path))
                .AddChild(new ContainerComponent("patch-bg-image").Bind(ISurfaceComponent.BackgroundImageProperty, Path))
                .AddChild(new ContainerComponent("patch-bg-dim").Bind(ISurfaceComponent.BackgroundImageDimProperty, Path))
                .AddChild(new ContainerComponent("patch-bg-dim-mode").Bind(ISurfaceComponent.BackgroundImageDimModeProperty, Path))
                .AddChild(new ContainerComponent("patch-bg-blur").Bind(ISurfaceComponent.BackgroundImageBlurProperty, Path))
                .AddChild(new SurfaceComponent("patch-surface-style").Bind(ISurfaceStyleComponent.SurfaceProperty, Path))
                .AddChild(new DateInputComponent("patch-temporal-min").SetTitle("Date").Bind(IBoundedInputComponent.MinProperty, Path))
                .AddChild(new DateInputComponent("patch-marked-days").SetTitle("Date").Bind(IMarkedDaysComponent.MarkedDaysProperty, Path))
                .AddChild(new DateInputComponent("patch-marked-only").SetTitle("Date").Bind(IMarkedDaysComponent.MarkedDaysOnlyProperty, Path))
                .AddChild(new CalendarComponent("patch-period-distance").Bind(IPeriodInputComponent.MinDistanceProperty, Path))
                .AddChild(new DateInputComponent("patch-temporal-format").SetTitle("Date").Bind(IFormattedInputComponent.DisplayFormatProperty, Path))
                .AddChild(new DateInputComponent("patch-temporal-readonly").SetTitle("Date").Bind(IInputComponent.IsReadOnlyProperty, Path))
                .AddChild(new TimeInputComponent("patch-time-readonly").SetTitle("Time").Bind(IInputComponent.IsReadOnlyProperty, Path))
                .AddChild(new TextComponent("patch-title-type").SetTitle("Heading").Bind(ITextBaseComponent.TitleTypeProperty, Path))
                .AddChild(new TextInputComponent("patch-affix-text").SetTitle("Site").Bind(IAffixTextInputComponent.PrefixTextProperty, Path))
                .AddChild(new TextInputComponent("patch-input-appearance").SetTitle("Name").Bind(IFieldInputComponent.AppearanceProperty, Path))
                .AddChild(new TextInputComponent("patch-affix-icon").SetTitle("Search").Bind(IAffixedInputComponent.PrefixIconProperty, Path))
                .AddChild(new ParagraphComponent("patch-max-lines").SetTitle("Note").Bind(IParagraphComponent.MaxLinesProperty, Path))
                .AddChild(new ParagraphComponent("patch-quote-line").SetTitle("Quote").Bind(IParagraphComponent.ShowQuoteLineProperty, Path))
                .AddChild(new ParagraphComponent("patch-quote-color").SetTitle("Quote").Bind(IParagraphComponent.QuoteLineColorProperty, Path))
                .AddChild(new TextComponent("patch-wrap-mode").SetTitle("Note").Bind(ITextWrapComponent.WrapModeProperty, Path))
                .AddChild(new TextComponent("patch-title-wrap").SetTitle("Note").Bind(ITextWrapComponent.TitleWrapProperty, Path))
                .AddChild(new TextComponent("patch-text-icon").SetTitle("Star").Bind(ITextBaseComponent.IconProperty, Path))
                .AddChild(new TextComponent("patch-text-title").Bind(ITextBaseComponent.TitleProperty, Path))
                .AddChild(new IconComponent("patch-theme-color").SetIcon("ne-star").Bind(IconComponent.ColorProperty, Path))
                .AddChild(new ButtonComponent("patch-tier-size").SetTitle("Save").Bind(ButtonComponent.SizeProperty, Path))
                .AddChild(new TextComponent("patch-theme").SetTitle("Theme").Bind(IVisualComponent.ThemeProperty, Path))
                .AddChild(new TextComponent("patch-visibility").SetTitle("Vis").Bind(IVisualComponent.VisibilityProperty, Path))
                .AddChild(new TextComponent("patch-context-menu").SetTitle("Menu").Bind(IVisualComponent.ShowContextMenuProperty, Path))
                .AddChild(new TextComponent("patch-scroll-group").SetTitle("Scroll").Bind(IVisualComponent.ScrollGroupProperty, Path))
                .AddChild(new TextComponent("patch-text-select").SetTitle("Select").Bind(IVisualComponent.TextSelectableProperty, Path))
                .AddChild(new TextComponent("patch-align-x").SetTitle("X").Bind(IVisualComponent.HorizontalAlignmentProperty, Path))
                .AddChild(new TextComponent("patch-align-y").SetTitle("Y").Bind(IVisualComponent.VerticalAlignmentProperty, Path))
                .AddChild(new TextComponent("patch-placement").SetTitle("Cell").Bind(IVisualComponent.PlacementProperty, Path))
                .AddChild(new ProgressComponent("patch-accessible-name").Bind(IAccessibleNameComponent.AccessibleNameProperty, Path))
                .AddChild(new ItemsViewComponent("patch-selected-key").Bind(ISelectedKeyComponent.SelectedKeyProperty, Path))
                .AddChild(new TextComponent("patch-tooltip").SetTitle("Tip").Bind(ITooltipComponent.TooltipProperty, Path))
                .AddChild(new TextComponent("patch-tooltip-title").SetTitle("Tip").Bind(ITooltipComponent.TooltipTitleProperty, Path))
                .AddChild(new TextComponent("patch-tooltip-image").SetTitle("Tip").Bind(ITooltipComponent.TooltipImageProperty, Path))
                .AddChild(new TextComponent("patch-tooltip-image-placement").SetTitle("Tip").Bind(ITooltipComponent.TooltipImagePlacementProperty, Path))
                .AddChild(new TextComponent("patch-tooltip-placement").SetTitle("Tip").Bind(ITooltipComponent.TooltipPlacementProperty, Path))
                .AddChild(new TreeComponent("patch-flag-attr").SetItems([]).Bind(TreeComponent.RenamableProperty, Path))
                .AddChild(new SelectComponent("patch-flag-class").SetTitle("Pick").Bind(SelectComponent.ShowChevronProperty, Path))
                .AddChild(new ActionComponent("patch-action-text").SetTitle("Open").Bind(ActionComponent.TrailingTextProperty, Path))
                .AddChild(new ActionComponent("patch-action-icon").SetTitle("Open").Bind(ActionComponent.TrailingIconProperty, Path))
                .AddChild(new ButtonComponent("patch-button-variant").SetTitle("Save").Bind(ButtonComponent.VariantProperty, Path))
                .AddChild(new ButtonComponent("patch-button-shortcut").SetTitle("Save").Bind(ButtonComponent.ShortcutProperty, Path))
                .AddChild(new CommandBarComponent("patch-command-bar-sep").Bind(CommandBarComponent.GroupSeparatorProperty, Path))
                .AddChild(new SplitButtonComponent("patch-split-placement").SetTitle("Run").Bind(IPopupPlacementComponent.PopupPlacementProperty, Path))
                .AddChild(new ThemeSwitcherComponent("patch-switcher-title").SetVariant(UISwitcherVariant.Field))
                .AddChild(new ThemeSwitcherComponent("patch-switcher-icon").Bind(ThemeSwitcherComponent.LightIconProperty, Path))
                .AddChild(new FileTileComponent("patch-file-tile-name").Bind(FileTileComponent.FileNameProperty, Path))
                .AddChild(new FileTileComponent("patch-file-tile-type").Bind(FileTileComponent.ContentTypeProperty, Path))
                .AddChild(new FileTileComponent("patch-file-tile-size").Bind(FileTileComponent.FileSizeProperty, Path))
                .AddChild(new FileTileComponent("patch-file-tile-icon").Bind(FileTileComponent.IconProperty, Path))
                .AddChild(new IconComponent("patch-icon-value").Bind(IconComponent.IconProperty, Path))
                .AddChild(new ImageComponent("patch-image-fit").Bind(ImageComponent.FitProperty, Path))
                .AddChild(new ImageComponent("patch-aspect-ratio").Bind(ImageComponent.AspectRatioProperty, Path))
                .AddChild(new ImageComponent("patch-image-shape").Bind(ImageComponent.ShapeProperty, Path))
                .AddChild(new ImageComponent("patch-image-icon-fallback").Bind(ImageComponent.IconFallbackProperty, Path))
                .AddChild(new ImageComponent("patch-image-src").Bind(ImageComponent.SourceProperty, Path))
                .AddChild(new ImageComponent("patch-image-fallback-src"))
                .AddChild(new ImageComponent("patch-image-alt").Bind(ImageComponent.AltTextProperty, Path))
                .AddChild(new ImageComponent("patch-image-lazy").Bind(ImageComponent.LazyProperty, Path))
                .AddChild(new SeparatorComponent("patch-separator-title").Bind(SeparatorComponent.TitleProperty, Path))
                .AddChild(new TimestampComponent("patch-timestamp").Bind(TimestampComponent.ValueProperty, Path))
                .AddChild(new ProgressComponent("patch-progress-variant").Bind(ProgressComponent.VariantProperty, Path))
                .AddChild(new ProgressComponent("patch-progress-min").Bind(ProgressComponent.MinProperty, Path))
                .AddChild(new ProgressComponent("patch-progress-max").Bind(ProgressComponent.MaxProperty, Path))
                .AddChild(new ProgressComponent("patch-progress-title").Bind(ProgressComponent.TitleProperty, Path))
                .AddChild(new ProgressComponent("patch-progress-unit").Bind(ProgressComponent.UnitProperty, Path))
                .AddChild(new SpinnerComponent("patch-spinner-title").Bind(SpinnerComponent.TitleProperty, Path))
                .AddChild(new CheckboxComponent("patch-checkbox-value").SetTitle("Agree").Bind(IInputComponent.ValueProperty, Path))
                .AddChild(new ColorInputComponent("patch-color-variant").SetTitle("Color").Bind(ColorInputComponent.VariantProperty, Path))
                .AddChild(new ColorInputComponent("patch-color-format").SetTitle("Color").Bind(ColorInputComponent.TextFormatProperty, Path))
                .AddChild(new ColorInputComponent("patch-color-value").SetTitle("Color").Bind(IInputComponent.ValueProperty, Path))
                .AddChild(new FileInputComponent("patch-file-value").SetTitle("File").Bind(IInputComponent.ValueProperty, Path))
                .AddChild(new ImageInputComponent("patch-image-input-fit").SetTitle("Avatar").Bind(ImageInputComponent.FitProperty, Path))
                .AddChild(new ImageInputComponent("patch-image-input-caption").SetTitle("Avatar").Bind(ImageInputComponent.CaptionProperty, Path))
                .AddChild(new ImageInputComponent("patch-image-input-icon").SetTitle("Avatar").Bind(IFilePickerInputComponent.PlaceholderIconProperty, Path))
                .AddChild(new ImageInputComponent("patch-image-input-placeholder").SetTitle("Avatar").Bind(IPlaceholderInputComponent.PlaceholderProperty, Path))
                .AddChild(new ImageInputComponent("patch-image-input-value").SetTitle("Avatar").Bind(IInputComponent.ValueProperty, Path))
                .AddChild(new ImageInputComponent("patch-image-input-selections").SetTitle("Photos").SetVariant(UIImageInputVariant.Tiles).Bind(IFilePickerInputComponent.SelectionIdsProperty, Path))
                .AddChild(new MultiSelectComponent("patch-multi-checkboxes-readonly").SetTitle("Tags").SetVariant(UIMultiSelectVariant.Checkboxes).Bind(IInputComponent.IsReadOnlyProperty, Path))
                .AddChild(new MultiSelectComponent("patch-multi-value").SetTitle("Tags").Bind(IInputComponent.ValueProperty, Path))
                .AddChild(new NumberInputComponent("patch-number-format").SetTitle("Price").Bind(IFormattedInputComponent.DisplayFormatProperty, Path))
                .AddChild(new NumberInputComponent("patch-number-thousands").SetTitle("Price").Bind(NumberInputComponent.AllowThousandsSeparatorProperty, Path))
                .AddChild(new NumberInputComponent("patch-number-step").SetTitle("Price").Bind(NumberInputComponent.StepProperty, Path))
                .AddChild(new NumberInputComponent("patch-number-min").SetTitle("Price").Bind(NumberInputComponent.MinProperty, Path))
                .AddChild(new NumberInputComponent("patch-number-max").SetTitle("Price").Bind(NumberInputComponent.MaxProperty, Path))
                .AddChild(new NumberInputComponent("patch-number-value").SetTitle("Price").Bind(IInputComponent.ValueProperty, Path))
                .AddChild(new RadioGroupComponent("patch-radio-value").SetTitle("Role").Bind(IInputComponent.ValueProperty, Path))
                .AddChild(new RadioGroupComponent("patch-radio-readonly").SetTitle("Role").Bind(IInputComponent.IsReadOnlyProperty, Path))
                .AddChild(new SearchComponent("patch-search-appearance").SetTitle("Find").Bind(SearchComponent.SearchFieldAppearanceProperty, Path))
                .AddChild(new SearchComponent("patch-search-text").SetTitle("Find").Bind(SearchComponent.SearchTextProperty, Path))
                .AddChild(new SelectComponent("patch-select-variant").SetTitle("Item").Bind(SelectComponent.VariantProperty, Path))
                .AddChild(new SelectComponent("patch-select-placement").SetTitle("Item").Bind(IPopupPlacementComponent.PopupPlacementProperty, Path))
                .AddChild(new SelectComponent("patch-select-value").SetTitle("Item").Bind(IInputComponent.ValueProperty, Path))
                .AddChild(new SelectComponent("patch-select-placeholder").SetTitle("Item").Bind(IPlaceholderInputComponent.PlaceholderProperty, Path))
                .AddChild(new SliderComponent("patch-slider-distance").SetTitle("Range").Bind(SliderComponent.MinDistanceProperty, Path))
                .AddChild(new SliderComponent("patch-slider-value").SetTitle("Range").Bind(IInputComponent.ValueProperty, Path))
                .AddChild(new SliderComponent("patch-slider-end").SetTitle("Range").SetIsRange(true).Bind(SliderComponent.EndValueProperty, Path))
                .AddChild(new SliderComponent("patch-slider-min").SetTitle("Range").Bind(SliderComponent.MinProperty, Path))
                .AddChild(new SliderComponent("patch-slider-max").SetTitle("Range").Bind(SliderComponent.MaxProperty, Path))
                .AddChild(new SliderComponent("patch-slider-step").SetTitle("Range").Bind(SliderComponent.StepProperty, Path))
                .AddChild(new TextAreaComponent("patch-area-rows").SetTitle("Notes").Bind(TextAreaComponent.RowsProperty, Path))
                .AddChild(new TextAreaComponent("patch-area-max-rows").SetTitle("Notes").Bind(TextAreaComponent.MaxRowsProperty, Path))
                .AddChild(new TextAreaComponent("patch-area-resize").SetTitle("Notes").Bind(TextAreaComponent.ResizeProperty, Path))
                .AddChild(new TextAreaComponent("patch-area-value").SetTitle("Notes").Bind(IInputComponent.ValueProperty, Path))
                .AddChild(new TextInputComponent("patch-input-type").SetTitle("Email").Bind(TextInputComponent.TypeProperty, Path))
                .AddChild(new TextInputComponent("patch-input-autocomplete").SetTitle("Email").Bind(TextInputComponent.AutocompleteProperty, Path))
                .AddChild(new TextInputComponent("patch-input-mode").SetTitle("Code").Bind(TextInputComponent.InputModeProperty, Path))
                .AddChild(new TextInputComponent("patch-input-value").SetTitle("Name").Bind(IInputComponent.ValueProperty, Path))
                .AddChild(new TreeComponent("patch-items-selection-mode").SetItems([]).Bind(ISelectableItemsComponent.SelectionModeProperty, Path))
                .AddChild(new ItemsViewComponent("patch-items-query").Bind(IItemsComponent.QueryProperty, Path))
                .AddChild(new ItemsViewComponent("patch-items-selected-keys").Bind(ISelectableItemsComponent.SelectedKeysProperty, Path))
                .AddChild(new ItemsViewComponent("patch-items-paging").BindSource("Source").SetWindowSize(10).Bind(IItemsHostComponent.PagingProperty, Path))
                .AddChild(new ItemsViewComponent("patch-items-aggregates").BindSource("Source").SetWindowSize(10))
                .AddChild(new ItemsViewComponent("patch-items-total").BindSource("Source").SetWindowSize(10))
                .AddChild(new ItemsViewComponent("patch-items-drag-handle").Bind(IDraggableRowsComponent.DragHandlePlacementProperty, Path))
                .AddChild(new PagerComponent("patch-pager-mode").SetTarget("patch-items-paging").Bind(PagerComponent.ModeProperty, Path))
                .AddChild(new TreeNodeComponent(id: "patch-tree-node-parent").SetTitle("Node").Bind(TreeNodeComponent.ParentIdProperty, Path))
                .AddChild(new TreeNodeComponent(id: "patch-tree-node-folder").SetTitle("Node").Bind(TreeNodeComponent.IsFolderProperty, Path))
                .AddChild(new TreeNodeComponent(id: "patch-tree-node-renamed").SetTitle("Node").Bind(TreeNodeComponent.RenamedTitleProperty, Path))
                .AddChild(new TreeNodeComponent(id: "patch-tree-node-drop").SetTitle("Node").Bind(TreeNodeComponent.DropTargetProperty, Path))
                .AddChild(new ContainerComponent("patch-container-columns"))
                .AddChild(new ExpanderComponent("patch-expander-variant").Bind(ExpanderComponent.VariantProperty, Path))
                .AddChild(new FlyoutComponent("patch-flyout-placement").Bind(IPopupPlacementComponent.PopupPlacementProperty, Path))
                .AddChild(new SurfaceComponent("patch-surface-clickable").SetUrl("https://example.com").Bind(IClickableComponent.ClickableProperty, Path))
                .AddChild(new SurfaceComponent("patch-surface-shape").Bind(SurfaceComponent.ShapeProperty, Path))
                .AddChild(new MenuItemComponent("patch-menu-selected").SetTitle("Home").Bind(MenuItemComponent.SelectedProperty, Path))
                .AddChild(new MenuItemComponent("patch-menu-value").SetKind(UIMenuItemKind.Select).SetTitle("Encoding").Bind(MenuItemComponent.ValueProperty, Path))
                .AddChild(new TabsViewComponent("patch-tabs-menu").SetItems([]).Bind(TabsViewComponent.TabMenuEntriesProperty, Path).SetTemplate(new TabItemComponent("patch-tab-item").Bind(IItemAbilitiesComponent.CanSelectProperty, Path).Bind(TabItemComponent.RenamedTitleProperty, Path).Bind(TabItemComponent.PinnedProperty, Path)))
                .AddChild(new TextComponent("patch-text-renamable").SetTitle("Note").Bind(TextComponent.RenamableProperty, Path).Bind(IRenamableComponent.RenamedTitleProperty, Path))
                .AddChild(new TextComponent("patch-text-renamed").SetTitle("Note").Bind(IRenamableComponent.RenamedTitleProperty, Path));
    }
}
