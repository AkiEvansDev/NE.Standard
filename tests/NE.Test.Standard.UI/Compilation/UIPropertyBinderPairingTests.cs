using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using NE.Standard.UI.Abstractions.Binding.Properties;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Infrastructure;
using NE.Standard.UI.Components.BuiltIns.Inputs;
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

                if (definition.IsBindable && !HasBinder(type, definition.Property.Name))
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
}
