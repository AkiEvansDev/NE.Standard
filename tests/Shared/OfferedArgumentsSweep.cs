using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using NE.Standard.UI.Abstractions.Interaction;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.Foundation.Items;

namespace NE.Test.Standard.UI.Shared;

/// <summary>
/// Calls every event shorthand of an assembly's components with a command alone — <c>On…(command)</c>, its other parameters at their
/// defaults — and names each argument it adds that is not offered (<see cref="UIAction.Offered"/>): an extra beside what the command
/// is for is the framework's to offer, so a command with no parameter for it is not warned of (#254). The key or item the author names
/// through <c>argumentName</c>/<c>keyArgumentName</c> is what the command is for, and keeps its warning. A new shorthand is swept as it
/// lands.
/// </summary>
internal static class OfferedArgumentsSweep
{
    private const string Command = "SweptCommand";

    // The parameters through which an author names the key or item a shorthand passes: that argument is the command's own.
    private static readonly string[] NamingParameters = ["argumentName", "keyArgumentName"];

    /// <summary>The arguments the assembly's shorthands add unoffered, as <c>Type.Method: event/argument</c>, and the shorthands called.</summary>
    public static (List<string> Unoffered, HashSet<string> Called) Run(Assembly assembly)
    {
        List<string> unoffered = [];
        HashSet<string> called = [with(StringComparer.Ordinal)];
        Type[] components = [.. assembly.GetExportedTypes().Where(static type => !type.IsAbstract && !type.ContainsGenericParameters && typeof(IVisualComponent).IsAssignableFrom(type) && Create(type) is not null)];

        foreach (Type component in components)
        {
            foreach (MethodInfo method in component.GetMethods(BindingFlags.Public | BindingFlags.Instance).Where(IsShorthand))
                Sweep(method, component, extension: false, unoffered, called);
        }

        // The item hosts' shorthands live beside their interfaces in the foundation, so every assembly's hosts are swept with them too.
        Assembly[] shorthandSources = [.. new[] { assembly, typeof(IItemClickComponent).Assembly, typeof(ITextEntryInputComponent).Assembly }.Distinct()];

        foreach (MethodInfo method in shorthandSources.SelectMany(static source => source.GetExportedTypes()).Where(static type => type.IsAbstract && type.IsSealed).SelectMany(static type => type.GetMethods(BindingFlags.Public | BindingFlags.Static)).Where(static method => method.IsDefined(typeof(ExtensionAttribute), false) && IsShorthand(method)))
        {
            foreach (Type component in components)
            {
                if (Close(method, component) is MethodInfo closed)
                    Sweep(closed, component, extension: true, unoffered, called);
            }
        }

        return (unoffered, called);
    }

    private static bool IsShorthand(MethodInfo method)
        => method.Name.StartsWith("On", StringComparison.Ordinal) && method.GetParameters().Any(static parameter => parameter.Name == "command" && parameter.ParameterType == typeof(string));

    private static MethodInfo? Close(MethodInfo method, Type component)
    {
        Type target = method.GetParameters()[0].ParameterType;

        if (!method.IsGenericMethodDefinition)
            return target.IsAssignableFrom(component) ? method : null;

        if (method.GetGenericArguments().Length != 1)
            return null;

        try
        {
            MethodInfo closed = method.MakeGenericMethod(component);

            return closed.GetParameters()[0].ParameterType.IsAssignableFrom(component) ? closed : null;
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    private static void Sweep(MethodInfo method, Type componentType, bool extension, List<string> unoffered, HashSet<string> called)
    {
        IVisualComponent component = Create(componentType)!;
        ParameterInfo[] parameters = method.GetParameters();
        var values = new object?[parameters.Length];

        for (var i = 0; i < parameters.Length; i++)
        {
            if (!TryFill(parameters[i], extension && i == 0, component, out values[i]))
                return;
        }

        GiveTemplate(component);

        try
        {
            _ = method.Invoke(extension ? null : component, values);
        }
        catch (TargetInvocationException)
        {
            return;
        }

        var name = $"{componentType.Name}.{method.Name}";
        HashSet<string> named = [with(StringComparer.Ordinal)];

        for (var i = 0; i < parameters.Length; i++)
        {
            if (NamingParameters.Contains(parameters[i].Name) && values[i] is string argumentName)
                _ = named.Add(argumentName);
        }

        _ = called.Add(name);
        Collect(component, name, named, unoffered);
    }

    private static bool TryFill(ParameterInfo parameter, bool self, IVisualComponent component, out object? value)
    {
        value = null;

        if (self)
            value = component;
        else if (parameter.Name == "command" && parameter.ParameterType == typeof(string))
            value = Command;
        else if (parameter.IsDefined(typeof(ParamArrayAttribute)))
            value = Array.CreateInstance(parameter.ParameterType.GetElementType()!, 0);
        else if (parameter.IsOptional)
            value = parameter.DefaultValue is DBNull or Missing ? (parameter.ParameterType.IsValueType ? Activator.CreateInstance(parameter.ParameterType) : null) : parameter.DefaultValue;
        else if (parameter.ParameterType == typeof(string))
            value = "swept";
        else
            return false;

        return true;
    }

    // A host whose events are written on its template takes them only once it has one.
    private static void GiveTemplate(IVisualComponent component)
    {
        MethodInfo? setTemplate = component.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance)
            .FirstOrDefault(static method => method.Name == "SetTemplate" && method.GetParameters() is [{ } only] && only.ParameterType.IsAssignableFrom(typeof(ContainerComponent)));

        try
        {
            _ = setTemplate?.Invoke(component, [new ContainerComponent()]);
        }
        catch (TargetInvocationException)
        {
            // A host taking a template of its own kind keeps its default.
        }
    }

    private static void Collect(IVisualComponent root, string shorthand, HashSet<string> named, List<string> unoffered)
    {
        foreach (UIEvent registered in root.Events)
        {
            if (!string.Equals(registered.Action.Command, Command, StringComparison.Ordinal))
                continue;

            foreach (KeyValuePair<string, UIActionArgument> argument in registered.Action.Arguments)
            {
                if (!argument.Value.Offered && !named.Contains(argument.Key))
                    unoffered.Add($"{shorthand}: {registered.Name}/{argument.Key}");
            }
        }

        foreach (UIComponentTreeSlot slot in UIComponentTree.EnumerateSlots(root))
            Collect(slot.Root, shorthand, named, unoffered);
    }

    private static IVisualComponent? Create(Type type)
    {
        try
        {
            if (type.GetConstructor([typeof(string)]) is ConstructorInfo withId)
                return (IVisualComponent)withId.Invoke([null]);

            return type.GetConstructor(Type.EmptyTypes) is ConstructorInfo bare ? (IVisualComponent)bare.Invoke([]) : null;
        }
        catch (TargetInvocationException)
        {
            return null;
        }
    }
}
