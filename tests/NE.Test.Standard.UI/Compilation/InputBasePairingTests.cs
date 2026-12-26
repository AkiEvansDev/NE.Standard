using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using NE.Standard.UI.Abstractions.Binding.Properties;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Infrastructure;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Styling;
using Xunit;

namespace NE.Test.Standard.UI.Compilation;

/// <summary>
/// Holds <c>InputComponentBase</c> and <c>InputTemplatedComponentBase</c> to the same property declarations,
/// which single inheritance forces them to repeat, the select and the multi-select to the one field they share, and every input to
/// the property blocks it shares with the text input.
/// </summary>
public sealed class InputBasePairingTests
{
    private static readonly string[] SharedProperties = ["Value", "IconColor", "TitleType", "BadgePlacement", "IsReadOnly", "FormId"];

    // The blocks the text input carries, each declaring its own properties as static keys.
    private static readonly Type[] BlockInterfaces = [typeof(ISizedInputComponent), typeof(IFieldInputComponent), typeof(IAffixedInputComponent), typeof(IPlaceholderInputComponent)];

    [Fact]
    public void TheTwoInputBasesShouldDeclareTheSameSharedProperties()
    {
        Dictionary<string, UIPropertyDefinition> plain = Read<TextInputComponent>(TextInputComponent.ComponentTypeKey);
        Dictionary<string, UIPropertyDefinition> templated = Read<SelectComponent>(SelectComponent.ComponentTypeKey);

        List<string> differences = [];

        foreach (var name in SharedProperties)
        {
            if (!plain.TryGetValue(name, out UIPropertyDefinition? left) || !templated.TryGetValue(name, out UIPropertyDefinition? right))
            {
                differences.Add($"{name}: declared on one branch only.");
                continue;
            }

            if (left.IsBindable != right.IsBindable || left.BindingCapabilities != right.BindingCapabilities || !Equals(left.DefaultValue, right.DefaultValue) || left.IsTranslatable != right.IsTranslatable)
                differences.Add($"{name}: {Describe(left)} on InputComponentBase, {Describe(right)} on InputTemplatedComponentBase.");
        }

        Assert.True(differences.Count == 0, "The two input bases have drifted apart:" + Environment.NewLine + string.Join(Environment.NewLine, differences));
    }

    [Fact]
    public void TheMultiSelectShouldDeclareEverythingTheSelectDoesButItsValueAlike()
    {
        Dictionary<string, UIPropertyDefinition> select = Read<SelectComponent>(SelectComponent.ComponentTypeKey);
        Dictionary<string, UIPropertyDefinition> multiple = Read<MultiSelectComponent>(MultiSelectComponent.ComponentTypeKey);

        List<string> differences = [];

        foreach ((var name, UIPropertyDefinition left) in select)
        {
            if (!multiple.TryGetValue(name, out UIPropertyDefinition? right))
            {
                differences.Add($"{name}: declared on the select only.");
                continue;
            }

            // Value and Variant are the two things the two differ on: a key against a list of keys, and each picker's own shapes.
            if (name == "Value")
            {
                if (right.ValueType != typeof(IReadOnlyList<string>) || right.BindingCapabilities != left.BindingCapabilities || right.DefaultBindingMode != left.DefaultBindingMode)
                    differences.Add($"Value: {right.ValueType.Name}, {right.BindingCapabilities}, {right.DefaultBindingMode} on the multi-select.");

                continue;
            }

            if (name == "Variant")
            {
                if (left.ValueType != typeof(UISelectVariant?) || right.ValueType != typeof(UIMultiSelectVariant?))
                    differences.Add($"Variant: {left.ValueType} on the select, {right.ValueType} on the multi-select.");

                continue;
            }

            if (left.ValueType != right.ValueType || left.IsBindable != right.IsBindable || left.BindingCapabilities != right.BindingCapabilities || !Equals(left.DefaultValue, right.DefaultValue) || left.IsTranslatable != right.IsTranslatable)
                differences.Add($"{name}: {Describe(left)} on the select, {Describe(right)} on the multi-select.");
        }

        string[] expectedMultiOnly =
        [
            nameof(IFreeTextOptionsComponent.AllowFreeText),
            nameof(MultiSelectComponent.ButtonVariant),
            nameof(MultiSelectComponent.ChipOrder),
            nameof(IEvenColumnsComponent.ItemMinWidth),
            nameof(MultiSelectComponent.MaxSelected),
            nameof(IOrientationComponent.Orientation),
            nameof(ISpacingComponent.Spacing),
            nameof(MultiSelectComponent.TagEntry)
        ];

        Assert.Equal(expectedMultiOnly, multiple.Keys.Except(select.Keys, StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray());
        Assert.True(differences.Count == 0, "The select and the multi-select have drifted apart:" + Environment.NewLine + string.Join(Environment.NewLine, differences));
    }

    /// <summary>
    /// Every concrete input of the core, found by the block interfaces it implements, declares each property of each block as the text
    /// input does — saving a default the input names its own.
    /// </summary>
    [Fact]
    public void EveryInputShouldDeclareItsBlockPropertiesAsTheTextInputDoes()
    {
        Dictionary<string, UIPropertyDefinition> text = Read<TextInputComponent>(TextInputComponent.ComponentTypeKey);
        List<string> differences = [];
        List<Type> inputs = [.. FindInputs()];

        foreach (Type input in inputs)
        {
            Dictionary<string, UIPropertyDefinition> declared = Read(input, ReadTypeKey(input));
            HashSet<string> ownDefaults = [.. OwnDefaults(input)];

            foreach (Type block in BlockInterfaces)
            {
                if (!block.IsAssignableFrom(input))
                    continue;

                foreach (var name in BlockPropertyNames(block))
                {
                    if (!declared.TryGetValue(name, out UIPropertyDefinition? right))
                        differences.Add($"{name}: not declared on {input.Name}.");
                    else if (!text[name].Property.Equals(right.Property) || text[name].ValueType != right.ValueType || text[name].IsBindable != right.IsBindable || !(Equals(text[name].DefaultValue, right.DefaultValue) || ownDefaults.Contains(name)) || text[name].IsTranslatable != right.IsTranslatable)
                        differences.Add($"{name}: {Describe(text[name])} on the text input, {Describe(right)} on {input.Name}.");
                }
            }
        }

        Dictionary<string, UIPropertyDefinition> area = Read<TextAreaComponent>(TextAreaComponent.ComponentTypeKey);

        Assert.Contains(typeof(DateInputComponent), inputs);
        Assert.Contains(typeof(ColorInputComponent), inputs);
        Assert.Contains(typeof(MultiSelectComponent), inputs);
        Assert.True(area.ContainsKey("TrimInput") && area.ContainsKey("CancelOnEscape"), "The text area does not declare TrimInput and CancelOnEscape.");
        Assert.True(text["Placeholder"].IsTranslatable);
        Assert.False(text["TitlePlacement"].IsBindable);
        Assert.True(differences.Count == 0, "An input has drifted from the text input:" + Environment.NewLine + string.Join(Environment.NewLine, differences));
    }

    /// <summary>The concrete core components that implement a block of the text input's.</summary>
    private static IEnumerable<Type> FindInputs()
        => typeof(TextInputComponent).Assembly
            .GetExportedTypes()
            .Where(static type => type is { IsClass: true, IsAbstract: false, IsGenericTypeDefinition: false } && typeof(IUIComponentDefinition).IsAssignableFrom(type) && typeof(ISizedInputComponent).IsAssignableFrom(type) && type != typeof(TextInputComponent));

    /// <summary>The properties a component names a default of its own for, on itself or a base: the attribute is not inherited.</summary>
    private static IEnumerable<string> OwnDefaults(Type component)
    {
        for (Type? current = component; current is not null && current != typeof(object); current = current.BaseType)
        {
            foreach (UIComponentPropertyDefaultAttribute attribute in current.GetCustomAttributes<UIComponentPropertyDefaultAttribute>(inherit: false))
                yield return attribute.PropertyName;
        }
    }

    /// <summary>The names of the properties a block declares by its own static keys, its base blocks' left to them.</summary>
    private static IEnumerable<string> BlockPropertyNames(Type block)
        => block
            .GetProperties(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly)
            .Where(static property => property.PropertyType == typeof(UIProperty) && property.Name.EndsWith("Property", StringComparison.Ordinal))
            .Select(static property => property.Name[..^"Property".Length]);

    private static string ReadTypeKey(Type component)
        => (string)component.GetProperty(nameof(IUIComponentDefinition.ComponentTypeKey), BindingFlags.Public | BindingFlags.Static)!.GetValue(null)!;

    private static string Describe(UIPropertyDefinition definition)
        => $"bindable={definition.IsBindable}, capabilities={definition.BindingCapabilities}, default={definition.DefaultValue ?? "null"}, translatable={definition.IsTranslatable}";

    private static Dictionary<string, UIPropertyDefinition> Read<TComponent>(string typeKey)
        => Read(typeof(TComponent), typeKey);

    private static Dictionary<string, UIPropertyDefinition> Read(Type component, string typeKey)
    {
        // The register fills from static initialisers, one closed generic class per level of the hierarchy.
        for (Type? current = component; current is not null && current != typeof(object); current = current.BaseType)
            RuntimeHelpers.RunClassConstructor(current.TypeHandle);

        return UIPropertyRegister.GetProperties(typeKey).ToDictionary(definition => definition.Property.Name, StringComparer.Ordinal);
    }
}
