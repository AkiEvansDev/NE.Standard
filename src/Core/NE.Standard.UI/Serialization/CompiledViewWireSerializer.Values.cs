using System;
using System.Collections;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using NE.Standard.UI.Abstractions.Data;
using NE.Standard.UI.Abstractions.Items;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Compiled.Items;
using NE.Standard.UI.Shell.Updates.Server;

namespace NE.Standard.UI.Serialization;

public static partial class CompiledViewWireSerializer
{
    private static void WriteTypedValue(Utf8JsonWriter writer, object? value, UIItemProjection? itemProjection = null)
    {
        switch (value)
        {
            case null:
                writer.WriteNullValue();
                return;
            case bool flag:
                writer.WriteBooleanValue(flag);
                return;
            case int intValue:
                writer.WriteNumberValue(intValue);
                return;
            case string text:
                writer.WriteStringValue(text);
                return;
            case Type typeValue:
                writer.WriteStartObject();
                writer.WriteString(TypeTagProperty, "type");
                writer.WriteString(ValueProperty, GetTypeTag(typeValue));
                writer.WriteEndObject();
                return;
            default:
                break;
        }

        Type runtimeType = value.GetType();
        if (TryWriteTypedSequence(writer, value, runtimeType, itemProjection))
            return;

        var tag = GetTypeTag(runtimeType);
        writer.WriteStartObject();
        writer.WriteString(TypeTagProperty, tag);
        writer.WritePropertyName(ValueProperty);

        if (string.Equals(tag, "item", StringComparison.Ordinal))
            ServerItemJsonConverter.WriteItem(writer, value, itemProjection, ValueJsonOptions);
        else
            JsonSerializer.Serialize(writer, value, runtimeType, ValueJsonOptions);

        writer.WriteEndObject();
    }

    private static bool TryWriteTypedSequence(Utf8JsonWriter writer, object value, Type runtimeType, UIItemProjection? itemProjection)
    {
        if (runtimeType.IsArray)
        {
            Type elementType = runtimeType.GetElementType()!;
            var elementTag = ResolveSequenceElementTag(elementType, (IEnumerable)value, itemProjection, out Type? canonicalModelType);
            WriteSequenceEnvelope(writer, $"{ArrayPrefix}{elementTag}", (IEnumerable)value, itemProjection, canonicalModelType);
            return true;
        }

        if (runtimeType.IsGenericType && runtimeType.GetGenericTypeDefinition() == typeof(RecursiveCollection<>))
        {
            Type elementType = runtimeType.GetGenericArguments()[0];
            var elementTag = ResolveSequenceElementTag(elementType, (IEnumerable)value, itemProjection, out Type? canonicalModelType);
            WriteSequenceEnvelope(writer, $"{RecursiveCollectionPrefix}{elementTag}", (IEnumerable)value, itemProjection, canonicalModelType);
            return true;
        }

        if (value is IEnumerable sequence && value is not IDictionary && !IsCustomStructuredValue(runtimeType))
        {
            Type? elementType = TryGetGenericCollectionElement(runtimeType);
            if (elementType is not null)
            {
                var elementTag = ResolveSequenceElementTag(elementType, sequence, itemProjection, out Type? canonicalModelType);
                WriteSequenceEnvelope(writer, $"{ArrayPrefix}{elementTag}", sequence, itemProjection, canonicalModelType);
                return true;
            }
        }

        return false;
    }

    private static string ResolveSequenceElementTag(Type elementType, IEnumerable sequence, UIItemProjection? itemProjection, out Type? canonicalModelType)
    {
        canonicalModelType = null;
        var tag = GetTypeTag(elementType);

        if (!elementType.IsInterface && !elementType.IsAbstract)
            return tag;

        var hasExternalItem = false;
        foreach (var item in sequence)
        {
            if (item is not null && string.Equals(GetTypeTag(item.GetType()), "item", StringComparison.Ordinal))
            {
                hasExternalItem = true;
                break;
            }
        }

        if (!hasExternalItem)
            return tag;

        if (ModelInterfaceCanonicalTypes.TryGetValue(elementType, out Type? modelType) && CanCanonicalizeToModel(modelType, sequence, itemProjection))
        {
            canonicalModelType = modelType;
            return tag;
        }

        return "item";
    }

    private static bool CanCanonicalizeToModel(Type modelType, IEnumerable sequence, UIItemProjection? itemProjection)
    {
        FrozenSet<string> modelProps = GetModelPropertyNames(modelType);
        foreach (var item in sequence)
        {
            if (item is null || !string.Equals(GetTypeTag(item.GetType()), "item", StringComparison.Ordinal))
                continue;

            FrozenSet<string> itemProps = GetModelPropertyNames(item.GetType());
            foreach (var prop in itemProps)
            {
                if (!modelProps.Contains(prop) && (itemProjection is null || itemProjection.IsWhole || ProjectionReadsMember(itemProjection, prop)))
                    return false;
            }
        }

        return true;
    }

    private static bool ProjectionReadsMember(UIItemProjection projection, string propertyName)
    {
        foreach (UIItemProjectionMember member in projection.Members)
        {
            if (string.Equals(member.Name, propertyName, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    private static FrozenSet<string> GetModelPropertyNames(Type type)
        => ModelPropertyNamesCache.GetOrAdd(
            type,
            static t => t
                .GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Where(static p => p.CanRead && p.GetIndexParameters().Length == 0)
                .Select(static p => p.Name)
                .ToFrozenSet(StringComparer.OrdinalIgnoreCase)
        );

    private static void WriteSequenceEnvelope(Utf8JsonWriter writer, string tag, IEnumerable sequence, UIItemProjection? itemProjection, Type? canonicalModelType)
    {
        writer.WriteStartObject();
        writer.WriteString(TypeTagProperty, tag);
        writer.WritePropertyName(ValueProperty);
        writer.WriteStartArray();

        foreach (var element in sequence)
        {
            if (canonicalModelType is not null && element is not null && string.Equals(GetTypeTag(element.GetType()), "item", StringComparison.Ordinal))
                WriteTypedValue(writer, ConvertToCanonicalModel(element, canonicalModelType, itemProjection), itemProjection: null);
            else
                WriteTypedValue(writer, element, itemProjection);
        }

        writer.WriteEndArray();
        writer.WriteEndObject();
    }

    private static object? ConvertToCanonicalModel(object element, Type canonicalModelType, UIItemProjection? itemProjection)
    {
        using MemoryStream buffer = new();
        using (Utf8JsonWriter itemWriter = new(buffer))
            ServerItemJsonConverter.WriteItem(itemWriter, element, itemProjection, ValueJsonOptions);

        return JsonSerializer.Deserialize(buffer.GetBuffer().AsSpan(0, (int)buffer.Length), canonicalModelType, ValueJsonOptions);
    }

    private static bool IsCustomStructuredValue(Type runtimeType)
        => runtimeType == typeof(UIItemsQueryTerms)
            || runtimeType == typeof(UIItemsQuery)
            || runtimeType == typeof(UIItemsView)
            || runtimeType == typeof(CompiledUIItemsView)
            || typeof(IDictionary).IsAssignableFrom(runtimeType)
            || TryGetDictionaryArguments(runtimeType, out _, out _);

    private static bool TryGetDictionaryArguments(Type type, [NotNullWhen(true)] out Type? keyType, [NotNullWhen(true)] out Type? valueType)
    {
        if (type.IsGenericType)
        {
            Type genericDef = type.GetGenericTypeDefinition();
            if (genericDef == typeof(IReadOnlyDictionary<,>) || genericDef == typeof(IDictionary<,>) || genericDef == typeof(Dictionary<,>))
            {
                Type[] args = type.GetGenericArguments();
                keyType = args[0];
                valueType = args[1];
                return true;
            }
        }

        foreach (Type contract in type.GetInterfaces())
        {
            if (contract.IsGenericType && (contract.GetGenericTypeDefinition() == typeof(IReadOnlyDictionary<,>) || contract.GetGenericTypeDefinition() == typeof(IDictionary<,>)))
            {
                Type[] args = contract.GetGenericArguments();
                keyType = args[0];
                valueType = args[1];
                return true;
            }
        }

        keyType = null;
        valueType = null;
        return false;
    }

    private static Type? TryGetGenericCollectionElement(Type type)
    {
        if (type == typeof(string))
            return null;

        if (type.IsGenericType)
        {
            Type genericDef = type.GetGenericTypeDefinition();
            if (genericDef == typeof(IReadOnlyList<>) || genericDef == typeof(IList<>) || genericDef == typeof(ICollection<>) || genericDef == typeof(IReadOnlyCollection<>) || genericDef == typeof(IEnumerable<>))
                return type.GetGenericArguments()[0];
        }

        foreach (Type contract in type.GetInterfaces())
        {
            if (contract.IsGenericType && (contract.GetGenericTypeDefinition() == typeof(IReadOnlyList<>) || contract.GetGenericTypeDefinition() == typeof(ICollection<>) || contract.GetGenericTypeDefinition() == typeof(IReadOnlyCollection<>)))
                return contract.GetGenericArguments()[0];
        }

        return null;
    }

    private static string GetTypeTag(Type type)
    {
        if (TryGetRegisteredTag(type, out var existing, scanOnMiss: false))
            return existing;

        if (Nullable.GetUnderlyingType(type) is Type nullableInner)
            return $"{NullablePrefix}{GetTypeTag(nullableInner)}";

        if (type.IsArray)
            return $"{ArrayPrefix}{GetTypeTag(type.GetElementType()!)}";

        if (type.IsGenericType)
        {
            Type genericDef = type.GetGenericTypeDefinition();
            Type[] args = type.GetGenericArguments();

            if (genericDef == typeof(UIResponsive<>))
                return $"{ResponsivePrefix}{GetTypeTag(args[0])}";

            if (genericDef == typeof(RecursiveCollection<>))
                return $"{RecursiveCollectionPrefix}{GetTypeTag(args[0])}";

            if (genericDef == typeof(IReadOnlyList<>) || genericDef == typeof(List<>))
                return $"{ReadOnlyListPrefix}{GetTypeTag(args[0])}";

            if (genericDef == typeof(IReadOnlyDictionary<,>) || genericDef == typeof(Dictionary<,>))
                return $"{ReadOnlyDictionaryPrefix}{GetTypeTag(args[0])},{GetTypeTag(args[1])}";
        }

        if (TryGetRegisteredTag(type, out existing, scanOnMiss: true))
            return existing;

        if (TryGetDictionaryArguments(type, out Type? dictKey, out Type? dictValue))
            return $"{ReadOnlyDictionaryPrefix}{GetTypeTag(dictKey)},{GetTypeTag(dictValue)}";

        if (TryGetGenericCollectionElement(type) is Type collectionElement)
            return $"{ReadOnlyListPrefix}{GetTypeTag(collectionElement)}";

        if (type.IsEnum)
            return $"{EnumPrefix}{GetExternalTypeSpec(type)}";

        if (type.IsValueType && !type.IsPrimitive)
            return $"{StructPrefix}{GetExternalTypeSpec(type)}";

        // Application-defined item models (outside NE.Standard.UI.*) travel as wire item dictionaries on the client.
        if (!type.IsPrimitive && type != typeof(string))
            return "item";

        throw new InvalidOperationException($"Type '{type.FullName}' is not registered for compiled view wire serialization.");
    }

    private static bool TryGetRegisteredTag(Type type, [NotNullWhen(true)] out string? tag, bool scanOnMiss)
    {
        lock (RegistrySync)
        {
            if (TypeToTag.TryGetValue(type, out tag))
                return true;

            if (!scanOnMiss)
                return false;

            EnsureLoadedAssembliesScannedNoLock();
            return TypeToTag.TryGetValue(type, out tag);
        }
    }

    private static string GetExternalTypeSpec(Type type)
    {
        var spec = type.FullName is string fullName && type.Assembly.GetName().Name is string assemblyName
            ? $"{fullName}, {assemblyName}"
            : type.Name;

        return spec.Replace(',', '|');
    }

    private static object? ReadTypedValue(JsonElement element)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Null:
            case JsonValueKind.Undefined:
                return null;
            case JsonValueKind.True:
                return true;
            case JsonValueKind.False:
                return false;
            case JsonValueKind.String:
                return element.GetString();
            case JsonValueKind.Number:
                if (element.TryGetInt32(out var intValue))
                    return intValue;
                if (element.TryGetInt64(out var longValue))
                    return longValue;
                return element.GetDouble();
            case JsonValueKind.Object:
                var tag = element.GetProperty(TypeTagProperty).GetString()
                    ?? throw new JsonException("Typed value envelope is missing its type tag.");
                JsonElement valueElement = element.GetProperty(ValueProperty);

                if (string.Equals(tag, "type", StringComparison.Ordinal))
                {
                    var typeTag = valueElement.GetString() ?? throw new JsonException("Type value is null.");
                    return TryResolveTypeTag(typeTag, out Type? resolvedType) ? resolvedType : null;
                }

                if (string.Equals(tag, "item", StringComparison.Ordinal))
                    return ObjectToInferredTypesConverter.ToInferredValue(valueElement);

                if (tag.StartsWith(ArrayPrefix, StringComparison.Ordinal))
                {
                    return TryResolveTypeTag(tag[ArrayPrefix.Length..], out Type? arrayElementType)
                        ? ReadTypedArray(arrayElementType, valueElement)
                        : ObjectToInferredTypesConverter.ToInferredValue(valueElement);
                }

                if (tag.StartsWith(RecursiveCollectionPrefix, StringComparison.Ordinal))
                {
                    return TryResolveTypeTag(tag[RecursiveCollectionPrefix.Length..], out Type? collectionElementType)
                        ? ReadRecursiveCollection(collectionElementType, valueElement)
                        : ObjectToInferredTypesConverter.ToInferredValue(valueElement);
                }

                if (!TryResolveTypeTag(tag, out Type? targetType) || targetType == typeof(IReadOnlyDictionary<string, object?>))
                    return ObjectToInferredTypesConverter.ToInferredValue(valueElement);

                if (valueElement.ValueKind == JsonValueKind.Null)
                    return targetType.IsValueType && Nullable.GetUnderlyingType(targetType) is null ? Activator.CreateInstance(targetType) : null;

                return valueElement.Deserialize(targetType, ValueJsonOptions);
            case JsonValueKind.Array:
            default:
                throw new JsonException($"Unsupported JSON token '{element.ValueKind}' in compiled view value.");
        }
    }

    private static Array ReadTypedArray(Type elementType, JsonElement arrayElement)
    {
        var length = arrayElement.GetArrayLength();
        Array array = Array.CreateInstance(elementType, length);
        var index = 0;

        foreach (JsonElement item in arrayElement.EnumerateArray())
        {
            var value = ReadTypedValue(item);
            if (value is not null && !elementType.IsInstanceOfType(value))
            {
                var coerced = CoerceWireValue(elementType, value);
                if (elementType.IsInstanceOfType(coerced))
                    value = coerced;
            }

            array.SetValue(value, index++);
        }

        return array;
    }

    private static object ReadRecursiveCollection(Type elementType, JsonElement arrayElement)
    {
        Type collectionType = typeof(RecursiveCollection<>).MakeGenericType(elementType);
        IList collection = (IList)Activator.CreateInstance(collectionType)!;

        foreach (JsonElement item in arrayElement.EnumerateArray())
        {
            var value = ReadTypedValue(item);
            if (value is not null && !elementType.IsInstanceOfType(value))
            {
                var coerced = CoerceWireValue(elementType, value);
                if (elementType.IsInstanceOfType(coerced))
                    value = coerced;
            }

            _ = collection.Add(value);
        }

        return collection;
    }

    private static bool TryResolveTypeTag(string tag, [NotNullWhen(true)] out Type? type)
    {
        if (TryGetRegisteredType(tag, out type, scanOnMiss: false))
            return true;

        if (tag.StartsWith(NullablePrefix, StringComparison.Ordinal))
        {
            if (!TryResolveTypeTag(tag[NullablePrefix.Length..], out Type? inner))
            {
                type = null;
                return false;
            }

            type = inner.IsValueType ? typeof(Nullable<>).MakeGenericType(inner) : inner;
            return true;
        }

        if (tag.StartsWith(ArrayPrefix, StringComparison.Ordinal))
        {
            if (!TryResolveTypeTag(tag[ArrayPrefix.Length..], out Type? element))
            {
                type = null;
                return false;
            }

            type = element.MakeArrayType();
            return true;
        }

        if (tag.StartsWith(ResponsivePrefix, StringComparison.Ordinal))
        {
            if (!TryResolveTypeTag(tag[ResponsivePrefix.Length..], out Type? responsiveInner) || !responsiveInner.IsValueType || Nullable.GetUnderlyingType(responsiveInner) is not null)
            {
                type = null;
                return false;
            }

            type = typeof(UIResponsive<>).MakeGenericType(responsiveInner);
            return true;
        }

        if (tag.StartsWith(RecursiveCollectionPrefix, StringComparison.Ordinal))
        {
            if (!TryResolveTypeTag(tag[RecursiveCollectionPrefix.Length..], out Type? collectionInner))
            {
                type = null;
                return false;
            }

            type = typeof(RecursiveCollection<>).MakeGenericType(collectionInner);
            return true;
        }

        if (tag.StartsWith(ReadOnlyListPrefix, StringComparison.Ordinal))
        {
            if (!TryResolveTypeTag(tag[ReadOnlyListPrefix.Length..], out Type? listInner))
            {
                type = null;
                return false;
            }

            type = typeof(IReadOnlyList<>).MakeGenericType(listInner);
            return true;
        }

        if (tag.StartsWith(ReadOnlyDictionaryPrefix, StringComparison.Ordinal))
        {
            SplitDictionaryTagArguments(tag.AsSpan(ReadOnlyDictionaryPrefix.Length), out ReadOnlySpan<char> keySpan, out ReadOnlySpan<char> valSpan);
            if (!TryResolveTypeTag(keySpan.ToString(), out Type? keyType))
            {
                type = null;
                return false;
            }

            Type valType = TryResolveTypeTag(valSpan.ToString(), out Type? resolvedValType) ? resolvedValType : typeof(object);
            type = typeof(IReadOnlyDictionary<,>).MakeGenericType(keyType, valType);
            return true;
        }

        if (tag.StartsWith(EnumPrefix, StringComparison.Ordinal))
        {
            type = TryResolveExternalType(tag[EnumPrefix.Length..]) is { IsEnum: true } enumType ? enumType : typeof(string);
            return true;
        }

        if (tag.StartsWith(StructPrefix, StringComparison.Ordinal))
        {
            type = TryResolveExternalType(tag[StructPrefix.Length..]) is { IsValueType: true } structType ? structType : typeof(IReadOnlyDictionary<string, object?>);
            return true;
        }

        return TryGetRegisteredType(tag, out type, scanOnMiss: true);
    }

    private static bool TryGetRegisteredType(string tag, [NotNullWhen(true)] out Type? type, bool scanOnMiss)
    {
        lock (RegistrySync)
        {
            if (TagToType.TryGetValue(tag, out type))
                return true;

            if (!scanOnMiss)
                return false;

            EnsureLoadedAssembliesScannedNoLock();
            if (TagToType.TryGetValue(tag, out type))
                return true;

            LoadReferencedWireAssembliesNoLock();
            return TagToType.TryGetValue(tag, out type);
        }
    }

    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "Optional referenced add-on assembly discovery must ignore unavailable assemblies.")]
    private static void LoadReferencedWireAssembliesNoLock()
    {
        Queue<Assembly> queue = new(AppDomain.CurrentDomain.GetAssemblies());
        if (Assembly.GetEntryAssembly() is Assembly entry)
            queue.Enqueue(entry);

        while (queue.Count > 0)
        {
            Assembly current = queue.Dequeue();
            if (current.IsDynamic)
                continue;

            var currentName = current.GetName().Name;
            if (currentName is not null && !InspectedWireReferenceRoots.Add(currentName))
                continue;

            foreach (AssemblyName reference in current.GetReferencedAssemblies())
            {
                if (reference.Name is not string refName || InspectedWireReferenceRoots.Contains(refName))
                    continue;

                if (!IsWireValueAssembly(refName) && !refName.StartsWith("NE.", StringComparison.Ordinal))
                    continue;

                try
                {
                    Assembly loaded = Assembly.Load(reference);
                    queue.Enqueue(loaded);
                }
                catch
                {
                }
            }
        }

        EnsureLoadedAssembliesScannedNoLock();
    }

    private static void SplitDictionaryTagArguments(ReadOnlySpan<char> body, out ReadOnlySpan<char> keyTag, out ReadOnlySpan<char> valueTag)
    {
        var needed = 1;
        var cursor = 0;

        while (cursor < body.Length)
        {
            while (TryAdvanceTagPrefix(body, ref cursor, out var extraOperand))
            {
                if (extraOperand)
                    needed++;
            }

            var comma = body[cursor..].IndexOf(',');
            if (comma < 0)
                break;

            cursor += comma;
            needed--;

            if (needed == 0)
            {
                keyTag = body[..cursor];
                valueTag = body[(cursor + 1)..];
                return;
            }

            cursor++;
        }

        throw new JsonException($"Malformed dictionary type tag 'ro_dict:{body}'.");
    }

    private static bool TryAdvanceTagPrefix(ReadOnlySpan<char> body, ref int cursor, out bool extraOperand)
    {
        extraOperand = false;
        ReadOnlySpan<char> slice = body[cursor..];

        if (slice.StartsWith(ReadOnlyDictionaryPrefix, StringComparison.Ordinal))
        {
            cursor += ReadOnlyDictionaryPrefix.Length;
            extraOperand = true;
            return true;
        }

        if (slice.StartsWith(NullablePrefix, StringComparison.Ordinal))
        {
            cursor += NullablePrefix.Length;
            return true;
        }

        if (slice.StartsWith(ArrayPrefix, StringComparison.Ordinal))
        {
            cursor += ArrayPrefix.Length;
            return true;
        }

        if (slice.StartsWith(ResponsivePrefix, StringComparison.Ordinal))
        {
            cursor += ResponsivePrefix.Length;
            return true;
        }

        if (slice.StartsWith(RecursiveCollectionPrefix, StringComparison.Ordinal))
        {
            cursor += RecursiveCollectionPrefix.Length;
            return true;
        }

        if (slice.StartsWith(ReadOnlyListPrefix, StringComparison.Ordinal))
        {
            cursor += ReadOnlyListPrefix.Length;
            return true;
        }

        return false;
    }

    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "Optional external assembly resolution must degrade gracefully when the assembly is unavailable on the client.")]
    private static Type? TryResolveExternalType(string encodedSpec)
    {
        var spec = encodedSpec.Replace('|', ',');
        var comma = FindTopLevelComma(spec);
        var fullName = (comma >= 0 ? spec[..comma] : spec).Trim();
        var assemblyName = comma >= 0 ? spec[(comma + 1)..].Trim() : null;

        if (fullName.Length == 0)
            return null;

        Assembly[] loaded = AppDomain.CurrentDomain.GetAssemblies();
        if (!string.IsNullOrEmpty(assemblyName))
        {
            for (var i = 0; i < loaded.Length; i++)
            {
                Assembly assembly = loaded[i];
                if (!assembly.IsDynamic
                    && string.Equals(assembly.GetName().Name, assemblyName, StringComparison.Ordinal)
                    && assembly.GetType(fullName, throwOnError: false) is Type exact)
                {
                    return exact;
                }
            }

            if (assemblyName.IndexOfAny(['/', '\\', ':']) < 0)
            {
                try
                {
                    Assembly loadedOnDemand = Assembly.Load(new AssemblyName(assemblyName));
                    lock (RegistrySync)
                    {
                        ScanAssemblyNoLock(loadedOnDemand);
                    }

                    if (loadedOnDemand.GetType(fullName, throwOnError: false) is Type onDemandType)
                        return onDemandType;
                }
                catch
                {
                }
            }
        }

        for (var i = 0; i < loaded.Length; i++)
        {
            Assembly assembly = loaded[i];
            if (!assembly.IsDynamic && assembly.GetType(fullName, throwOnError: false) is Type fallback)
                return fallback;
        }

        return null;
    }

    private static int FindTopLevelComma(string spec)
    {
        var depth = 0;

        for (var i = 0; i < spec.Length; i++)
        {
            switch (spec[i])
            {
                case '[':
                    depth++;
                    break;
                case ']':
                    if (depth > 0)
                        depth--;
                    break;
                case ',' when depth == 0:
                    return i;
                default:
                    break;
            }
        }

        return -1;
    }
}
