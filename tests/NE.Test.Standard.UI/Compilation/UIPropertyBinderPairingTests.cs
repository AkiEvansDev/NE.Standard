using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using NE.Standard.UI.Abstractions.Binding.Properties;
using NE.Standard.UI.Abstractions.Items;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Infrastructure;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Components.Foundation;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Primitives.Styling;
using Xunit;

namespace NE.Test.Standard.UI.Compilation;

/// <summary>
/// A property with no <c>Bind*</c> method must also be <c>IsBindable = false</c>: <c>GenerateBinder = false</c>
/// alone leaves <c>Bind(UIProperty, …)</c> open.
/// </summary>
public sealed class UIPropertyBinderPairingTests
{
    [Fact]
    public void ABindablePropertyShouldHaveABinder()
    {
        List<string> offenders = [];
        var seen = 0;

        foreach (Type type in typeof(TextInputComponent).Assembly.GetTypes())
        {
            if (type.IsAbstract || type.IsGenericTypeDefinition || !typeof(IUIComponentDefinition).IsAssignableFrom(type))
                continue;

            // The register fills from static initialisers, one per hierarchy level, so every level is run.
            for (Type? current = type; current is not null && current != typeof(object); current = current.BaseType)
                RuntimeHelpers.RunClassConstructor(current.TypeHandle);

            var typeKey = (string)type.GetProperty(nameof(IUIComponentDefinition.ComponentTypeKey), BindingFlags.Public | BindingFlags.Static)!.GetValue(null)!;

            foreach (UIPropertyDefinition definition in UIPropertyRegister.GetProperties(typeKey))
            {
                seen++;

                if (definition.IsBindable && (definition.BindingCapabilities == UIBindingCapabilities.None || !HasBinder(type, definition.Property.Name)))
                    offenders.Add($"{type.Name}.{definition.Property.Name}");
            }
        }

        // A register nothing filled would pass for the wrong reason.
        Assert.True(seen > 100, $"Only {seen} property definitions were registered; the sweep did not reach the components.");

        Assert.True(offenders.Count == 0,
            "These properties are registered as bindable but generate no binder, so a hand binding through " +
            $"Bind(UIProperty, …) is accepted where the declaration meant to refuse it: [{string.Join(", ", offenders)}]. " +
            "Pair GenerateBinder = false with IsBindable = false.");
    }

    // A bindable property carries both the string binder and the typed expression binder.
    private static bool HasBinder(Type type, string property)
    {
        var name = "Bind" + property;
        var hasString = false;
        var hasExpression = false;

        foreach (MethodInfo method in type.GetMethods(BindingFlags.Public | BindingFlags.Instance))
        {
            if (method.Name != name)
                continue;

            ParameterInfo[] parameters = method.GetParameters();

            if (parameters.Length == 0)
                continue;

            if (!method.IsGenericMethodDefinition && parameters[0].ParameterType == typeof(string))
                hasString = true;
            else if (method.IsGenericMethodDefinition && method.GetGenericArguments().Length == 1)
                hasExpression = true;
        }

        return hasString && hasExpression;
    }

    [Fact]
    public void EveryFluentSetterClearsPriorNonOptionalBinding()
    {
        Assembly[] extensionAssemblies =
        [
            typeof(IVisualComponent).Assembly,
            typeof(VisualComponentBase<>).Assembly,
            typeof(TextInputComponent).Assembly
        ];

        MethodInfo[] extensionMethods =
        [
            .. extensionAssemblies
                .SelectMany(static assembly => assembly.GetExportedTypes())
                .Where(static type => type.IsAbstract && type.IsSealed)
                .SelectMany(static type => type.GetMethods(BindingFlags.Public | BindingFlags.Static))
                .Where(static method => method.IsDefined(typeof(ExtensionAttribute), inherit: false))
        ];

        List<string> offenders = [];
        var checkedSetters = 0;

        foreach (Type type in typeof(TextInputComponent).Assembly.GetExportedTypes())
        {
            if (type.IsAbstract || type.IsGenericTypeDefinition || !typeof(IUIComponentDefinition).IsAssignableFrom(type))
                continue;

            ConstructorInfo? ctor = FindConstructibleCtor(type);
            if (ctor is null)
                continue;

            for (Type? current = type; current is not null && current != typeof(object); current = current.BaseType)
                RuntimeHelpers.RunClassConstructor(current.TypeHandle);

            var typeKey = (string)type.GetProperty(nameof(IUIComponentDefinition.ComponentTypeKey), BindingFlags.Public | BindingFlags.Static)!.GetValue(null)!;

            foreach (UIPropertyDefinition definition in UIPropertyRegister.GetProperties(typeKey))
            {
                if (!definition.IsBindable)
                    continue;

                foreach ((MethodInfo setter, var isExtension) in FindCandidateSetters(type, definition.Property.Name, extensionMethods))
                {
                    IVisualComponent instance = InstantiateComponent(ctor);
                    if (instance is not IPropertyBindingComponent bindable)
                        continue;

                    _ = bindable.BindProperty(definition.Property, "BoundSourcePath", mode: definition.DefaultBindingMode);
                    if (!TryInvokeSetter(instance, type, setter, isExtension))
                        continue;

                    checkedSetters++;

                    if (instance.Bindings.Any(binding => !binding.Optional && binding.Target == definition.Property))
                        offenders.Add($"{type.Name}.{setter.Name} ({definition.Property.Name})");
                }
            }
        }

        Assert.True(checkedSetters > 80, $"Only {checkedSetters} fluent setters were exercised.");
        Assert.True(offenders.Count == 0, $"These fluent setters left a prior non-optional binding intact: [{string.Join(", ", offenders.Distinct(StringComparer.Ordinal))}].");
    }

    [Fact]
    public void SwitcherAsFieldPreservesExplicitHorizontalAlignmentAndDefaultsToImpliedStretch()
    {
        LanguageSwitcherComponent alignedLanguage = new LanguageSwitcherComponent().SetHorizontalAlignment(UIAlignment.Start).AsField();
        ThemeSwitcherComponent alignedTheme = new ThemeSwitcherComponent().SetHorizontalAlignment(UIAlignment.End).AsField();
        LanguageSwitcherComponent defaultLanguage = new LanguageSwitcherComponent().AsField();

        Assert.Equal(UIAlignment.Start, alignedLanguage.HorizontalAlignment?.Base);
        Assert.Equal(UIAlignment.End, alignedTheme.HorizontalAlignment?.Base);
        Assert.Null(defaultLanguage.HorizontalAlignment);
        Assert.Equal(UISwitcherVariant.Field, alignedLanguage.Variant);
        Assert.Equal(UISwitcherVariant.Field, alignedTheme.Variant);
    }

    private static ConstructorInfo? FindConstructibleCtor(Type type)
    {
        foreach (ConstructorInfo ctor in type.GetConstructors(BindingFlags.Public | BindingFlags.Instance))
        {
            if (ctor.GetParameters().All(static parameter => parameter.HasDefaultValue))
                return ctor;
        }

        return null;
    }

    private static IVisualComponent InstantiateComponent(ConstructorInfo ctor)
    {
        ParameterInfo[] parameters = ctor.GetParameters();
        var args = new object?[parameters.Length];

        for (var i = 0; i < parameters.Length; i++)
            args[i] = parameters[i].DefaultValue;

        return (IVisualComponent)ctor.Invoke(args);
    }

    private static IEnumerable<(MethodInfo Method, bool IsExtension)> FindCandidateSetters(Type componentType, string propertyName, MethodInfo[] extensionMethods)
    {
        HashSet<string> names = [with(StringComparer.Ordinal), "Set" + propertyName];

        if (propertyName == "Items")
        {
            _ = names.Add("SetOptions");
            _ = names.Add("AddItem");
        }
        else if (propertyName == "MaxRows")
        {
            _ = names.Add("SetAutoGrow");
        }
        else if (propertyName == "IsOpen")
        {
            _ = names.Add("Open");
            _ = names.Add("Close");
        }
        else if (propertyName == "Expanded")
        {
            _ = names.Add("SetExpanded");
            _ = names.Add("SetCollapsed");
        }
        else if (propertyName == "ScrollAnchor")
        {
            _ = names.Add("AnchorToEnd");
        }
        else if (propertyName == "ScrollAnchorSmooth")
        {
            _ = names.Add("AnchorToEnd");
        }
        else if (propertyName is "HorizontalScroll" or "VerticalScroll")
        {
            _ = names.Add("SetScroll");
        }

        foreach (MethodInfo method in componentType.GetMethods(BindingFlags.Public | BindingFlags.Instance))
        {
            if (names.Contains(method.Name) && !method.IsGenericMethodDefinition)
                yield return (method, false);
        }

        foreach (MethodInfo ext in extensionMethods)
        {
            if (!names.Contains(ext.Name))
                continue;

            if (propertyName == "ScrollAnchorSmooth" && ext.Name == "AnchorToEnd" && ext.GetParameters().Length < 2)
                continue;

            MethodInfo? closed = TryCloseExtension(ext, componentType);
            if (closed is not null)
                yield return (closed, true);
        }
    }

    private static MethodInfo? TryCloseExtension(MethodInfo method, Type componentType)
    {
        ParameterInfo[] parameters = method.GetParameters();
        if (parameters.Length == 0)
            return null;

        if (!method.IsGenericMethodDefinition)
            return parameters[0].ParameterType.IsAssignableFrom(componentType) ? method : null;

        Type[] genericParameters = method.GetGenericArguments();
        if (genericParameters.Length != 1)
            return null;

        try
        {
            MethodInfo closed = method.MakeGenericMethod(componentType);
            return closed.GetParameters()[0].ParameterType.IsAssignableFrom(componentType) ? closed : null;
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    private static bool TryInvokeSetter(IVisualComponent instance, Type componentType, MethodInfo setter, bool isExtension)
    {
        ParameterInfo[] parameters = setter.GetParameters();
        var start = isExtension ? 1 : 0;
        var args = new object?[parameters.Length];

        if (isExtension)
            args[0] = instance;

        for (var i = start; i < parameters.Length; i++)
        {
            if (!TryCreateSampleArgument(parameters[i].ParameterType, componentType, out var sample))
                return false;

            args[i] = sample;
        }

        try
        {
            _ = setter.Invoke(isExtension ? null : instance, args);
            return true;
        }
        catch (TargetInvocationException)
        {
            return false;
        }
    }

    private static bool TryCreateSampleArgument(Type parameterType, Type componentType, out object? value)
    {
        Type target = Nullable.GetUnderlyingType(parameterType) ?? parameterType;

        if (target == typeof(string))
        {
            value = componentType == typeof(PaneContainerComponent) ? "" : "sample";
            return true;
        }

        if (target == typeof(bool))
        {
            value = true;
            return true;
        }

        if (target == typeof(int))
        {
            value = 4;
            return true;
        }

        if (target == typeof(long))
        {
            value = 1024L;
            return true;
        }

        if (target == typeof(double))
        {
            value = 0.5d;
            return true;
        }

        if (target == typeof(decimal))
        {
            value = 10m;
            return true;
        }

        if (target == typeof(DateOnly))
        {
            value = new DateOnly(2026, 6, 10);
            return true;
        }

        if (target == typeof(TimeOnly))
        {
            value = new TimeOnly(12, 0);
            return true;
        }

        if (target == typeof(DateTime))
        {
            value = new DateTime(2026, 6, 10, 12, 0, 0, DateTimeKind.Utc);
            return true;
        }

        if (target == typeof(TimeSpan))
        {
            value = TimeSpan.FromDays(1);
            return true;
        }

        if (target == typeof(UIThemeColor))
        {
            value = UIThemeColor.Primary;
            return true;
        }

        if (target == typeof(UIThickness))
        {
            value = UIThickness.Uniform(4);
            return true;
        }

        if (target == typeof(UICornerRadius))
        {
            value = UICornerRadius.Uniform(4);
            return true;
        }

        if (target == typeof(UILayoutLength))
        {
            value = UILayoutLength.Absolute(120);
            return true;
        }

        if (target == typeof(UIGridPlacement))
        {
            value = UIGridPlacement.At(1, 1);
            return true;
        }

        if (target.IsEnum)
        {
            Array values = Enum.GetValues(target);
            value = values.GetValue(0);
            return true;
        }

        if (target == typeof(IEnumerable<DateOnly>))
        {
            value = new[] { new DateOnly(2026, 6, 10) };
            return true;
        }

        if (target == typeof(IReadOnlyList<string>) || target == typeof(IEnumerable<string>) || target == typeof(string[]))
        {
            value = new[] { "a" };
            return true;
        }

        if (target == typeof(IEnumerable<OptionItem>) || target == typeof(OptionItem[]))
        {
            value = new[] { new OptionItem { Id = "a", Title = "Alpha" } };
            return true;
        }

        if (target == typeof(OptionItem))
        {
            value = new OptionItem { Id = "a", Title = "Alpha" };
            return true;
        }

        if (target == typeof(MenuItem))
        {
            value = new MenuItem { Id = "a", Title = "Alpha" };
            return true;
        }

        if (target == typeof(IEnumerable<MenuItem>) || target == typeof(MenuItem[]))
        {
            value = new[] { new MenuItem { Id = "a", Title = "Alpha" } };
            return true;
        }

        if (target == typeof(UITextTriggerItem[]) || target == typeof(IEnumerable<UITextTriggerItem>))
        {
            value = new[] { new UITextTriggerItem("m1", "Mira") };
            return true;
        }

        value = null;
        return false;
    }
}
