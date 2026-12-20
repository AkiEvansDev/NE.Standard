using System;
using System.Collections.Concurrent;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using NE.Colors;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Binding.Properties;
using NE.Standard.UI.Abstractions.Data;
using NE.Standard.UI.Abstractions.Effects;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Abstractions.Items;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Abstractions.Styling.Theme;
using NE.Standard.UI.Authoring.BuiltIns.Models;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Compiled.Indexes;
using NE.Standard.UI.Compiled.Items;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Compiled.Views;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Primitives.Interaction;
using NE.Standard.UI.Primitives.Localization;
using NE.Standard.UI.Primitives.Styling;

namespace NE.Standard.UI.Serialization;

/// <summary>
/// Serializes and deserializes the client-facing sections of a <see cref="CompiledView"/> to and from UTF-8 JSON.
/// </summary>
public static partial class CompiledViewWireSerializer
{
    private const string TypeTagProperty = "$t";
    private const string ValueProperty = "v";
    private const string ResponsivePrefix = "resp:";
    private const string ArrayPrefix = "arr:";
    private const string RecursiveCollectionPrefix = "rcol:";
    private const string NullablePrefix = "nullable:";
    private const string ReadOnlyListPrefix = "ro_list:";
    private const string ReadOnlyDictionaryPrefix = "ro_dict:";
    private const string EnumPrefix = "enum:";
    private const string StructPrefix = "struct:";

    private static readonly Lock RegistrySync = new();
    private static readonly Dictionary<string, Type> TagToType = [with(StringComparer.Ordinal)];
    private static readonly Dictionary<Type, string> TypeToTag = [];
    private static readonly HashSet<Assembly> ScannedAssemblies = [];
    private static readonly HashSet<string> InspectedWireReferenceRoots = [with(StringComparer.Ordinal)];
    private static readonly FrozenDictionary<Type, Type> ModelInterfaceCanonicalTypes = new Dictionary<Type, Type>
    {
        [typeof(IBadgeModel)] = typeof(BadgeItem),
        [typeof(IBreadcrumbItemModel)] = typeof(BreadcrumbItem),
        [typeof(IButtonModel)] = typeof(ButtonItem),
        [typeof(IFileModel)] = typeof(FileItem),
        [typeof(IItemAbilitiesModel)] = typeof(TabItem),
        [typeof(IKeyValueActionModel)] = typeof(KeyValueActionItem),
        [typeof(IMenuItemModel)] = typeof(MenuItem),
        [typeof(IOptionModel)] = typeof(OptionItem),
        [typeof(ITabItemModel)] = typeof(TabItem),
        [typeof(ITextBaseModel)] = typeof(TextBaseItem),
        [typeof(ITextModel)] = typeof(TextItem),
        [typeof(ITooltipModel)] = typeof(TextBaseItem),
        [typeof(ITreeNodeModel)] = typeof(TreeNode)
    }.ToFrozenDictionary();
    private static readonly ConcurrentDictionary<Type, FrozenSet<string>> ModelPropertyNamesCache = [];
    private static readonly JsonSerializerOptions ValueJsonOptions = CreateValueJsonOptions();

    static CompiledViewWireSerializer()
    {
        lock (RegistrySync)
        {
            RegisterScalarTag("bool", typeof(bool));
            RegisterScalarTag("u8", typeof(byte));
            RegisterScalarTag("i8", typeof(sbyte));
            RegisterScalarTag("i16", typeof(short));
            RegisterScalarTag("u16", typeof(ushort));
            RegisterScalarTag("i32", typeof(int));
            RegisterScalarTag("u32", typeof(uint));
            RegisterScalarTag("i64", typeof(long));
            RegisterScalarTag("u64", typeof(ulong));
            RegisterScalarTag("nint", typeof(nint));
            RegisterScalarTag("nuint", typeof(nuint));
            RegisterScalarTag("f64", typeof(double));
            RegisterScalarTag("f32", typeof(float));
            RegisterScalarTag("dec", typeof(decimal));
            RegisterScalarTag("chr", typeof(char));
            RegisterScalarTag("str", typeof(string));
            RegisterScalarTag("obj", typeof(object));
            RegisterScalarTag("guid", typeof(Guid));
            RegisterScalarTag("uri", typeof(Uri));
            RegisterScalarTag("dt", typeof(DateTime));
            RegisterScalarTag("dto", typeof(DateTimeOffset));
            RegisterScalarTag("do", typeof(DateOnly));
            RegisterScalarTag("to", typeof(TimeOnly));
            RegisterScalarTag("ts", typeof(TimeSpan));
            RegisterScalarTag("item", typeof(IReadOnlyDictionary<string, object?>));
            TypeToTag[typeof(Dictionary<string, object?>)] = "item";
            RegisterScalarTag(nameof(CompiledUIItemsView), typeof(CompiledUIItemsView));

            ScanAssemblyNoLock(typeof(UIPhrase).Assembly);
            ScanAssemblyNoLock(typeof(UIVisibility).Assembly);
            ScanAssemblyNoLock(typeof(IVisualComponent).Assembly);
            ScanAssemblyNoLock(typeof(CompiledView).Assembly);
            ScanAssemblyNoLock(typeof(MenuItem).Assembly);
            ScanAssemblyNoLock(typeof(CompiledViewWireSerializer).Assembly);
            ScanAssemblyNoLock(typeof(ColorVariant).Assembly);
            EnsureLoadedAssembliesScannedNoLock();
        }
    }

    private static void RegisterScalarTag(string tag, Type type)
    {
        TagToType[tag] = type;
        TypeToTag[type] = tag;
    }

    private static void ScanAssemblyNoLock(Assembly assembly)
    {
        if (assembly.IsDynamic || !ScannedAssemblies.Add(assembly))
            return;

        var assemblyName = assembly.GetName().Name;
        if (assemblyName is null || !IsWireValueAssembly(assemblyName))
            return;

        Type[] exported;
        try
        {
            exported = assembly.GetExportedTypes();
        }
        catch (ReflectionTypeLoadException ex)
        {
            exported = [.. ex.Types.Where(static t => t is not null && t.IsPublic).Select(static t => t!)];
        }

        Array.Sort(exported, static (left, right) => StringComparer.Ordinal.Compare(left.FullName, right.FullName));

        foreach (Type type in exported)
        {
            if (type.IsGenericTypeDefinition
                || (type.IsAbstract && type.IsSealed)
                || type.FullName is null
                || type.Name.StartsWith('<', StringComparison.Ordinal)
                || typeof(Delegate).IsAssignableFrom(type)
                || typeof(Exception).IsAssignableFrom(type)
                || typeof(Task).IsAssignableFrom(type))
            {
                continue;
            }

            if (!TypeToTag.ContainsKey(type))
            {
                var tag = TagToType.ContainsKey(type.Name) ? type.FullName : type.Name;
                _ = TagToType.TryAdd(tag, type);
                TypeToTag[type] = tag;
            }
        }
    }

    private static void EnsureLoadedAssembliesScannedNoLock()
    {
        Assembly[] loaded = AppDomain.CurrentDomain.GetAssemblies();
        Array.Sort(loaded, static (left, right) => StringComparer.Ordinal.Compare(left.GetName().Name, right.GetName().Name));

        for (var i = 0; i < loaded.Length; i++)
            ScanAssemblyNoLock(loaded[i]);
    }

    private static bool IsWireValueAssembly(string assemblyName)
        => string.Equals(assemblyName, "NE.Colors", StringComparison.Ordinal)
            || (assemblyName.StartsWith("NE.Standard.UI.", StringComparison.Ordinal)
                && !string.Equals(assemblyName, "NE.Standard.UI.Shell", StringComparison.Ordinal)
                && !string.Equals(assemblyName, "NE.Standard.UI.Client", StringComparison.Ordinal)
                && !string.Equals(assemblyName, "NE.Standard.UI.Server", StringComparison.Ordinal)
                && !string.Equals(assemblyName, "NE.Standard.UI.Testing", StringComparison.Ordinal)
                && !string.Equals(assemblyName, "NE.Standard.UI.Generators", StringComparison.Ordinal)
                && !assemblyName.StartsWith("NE.Standard.UI.Web", StringComparison.Ordinal));

    private static JsonSerializerOptions CreateValueJsonOptions()
    {
        JsonSerializerOptions options = new(JsonSerializerDefaults.Web)
        {
            NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
            PreferredObjectCreationHandling = JsonObjectCreationHandling.Populate,
        };

        options.Converters.Add(new JsonStringEnumConverter());
        options.Converters.Add(new UriWireJsonConverter());
        options.Converters.Add(new NIntWireJsonConverter());
        options.Converters.Add(new NUIntWireJsonConverter());
        options.Converters.Add(new UIPhraseJsonConverter());
        options.Converters.Add(new UIMomentJsonConverter());
        options.Converters.Add(new UIFileSizeJsonConverter());
        options.Converters.Add(new UIThemeColorsJsonConverter());
        options.Converters.Add(new ClientEffectJsonConverter());
        options.Converters.Add(new UIComponentIdJsonConverter());
        options.Converters.Add(new UIBindingIdJsonConverter());
        options.Converters.Add(new UIBindingSourceIdJsonConverter());
        options.Converters.Add(new UIBindingTemplateIdJsonConverter());
        options.Converters.Add(new UIEventIdJsonConverter());
        options.Converters.Add(new UIContextIdJsonConverter());
        options.Converters.Add(new UIPropertyJsonConverter());
        options.Converters.Add(new UIComponentAddressJsonConverter());
        options.Converters.Add(new ColorVariantWireJsonConverter());
        options.Converters.Add(new UIThemeColorWireJsonConverter());
        options.Converters.Add(new UIItemsQueryTermsWireJsonConverter());
        options.Converters.Add(new UIItemReadsWireJsonConverter());
        options.Converters.Add(new CompiledUIItemsViewWireJsonConverter());
        options.Converters.Add(new ModelInterfaceWireJsonConverter<IBadgeModel, BadgeItem>());
        options.Converters.Add(new ModelInterfaceWireJsonConverter<IBreadcrumbItemModel, BreadcrumbItem>());
        options.Converters.Add(new ModelInterfaceWireJsonConverter<IButtonModel, ButtonItem>());
        options.Converters.Add(new ModelInterfaceWireJsonConverter<IFileModel, FileItem>());
        options.Converters.Add(new ModelInterfaceWireJsonConverter<IItemAbilitiesModel, TabItem>());
        options.Converters.Add(new ModelInterfaceWireJsonConverter<IKeyValueActionModel, KeyValueActionItem>());
        options.Converters.Add(new ModelInterfaceWireJsonConverter<IMenuItemModel, MenuItem>());
        options.Converters.Add(new ModelInterfaceWireJsonConverter<IOptionModel, OptionItem>());
        options.Converters.Add(new ModelInterfaceWireJsonConverter<ITabItemModel, TabItem>());
        options.Converters.Add(new ModelInterfaceWireJsonConverter<ITextBaseModel, TextBaseItem>());
        options.Converters.Add(new ModelInterfaceWireJsonConverter<ITextModel, TextItem>());
        options.Converters.Add(new ModelInterfaceWireJsonConverter<ITooltipModel, TextBaseItem>());
        options.Converters.Add(new ModelInterfaceWireJsonConverter<ITreeNodeModel, TreeNode>());
        options.Converters.Add(new ObjectToInferredTypesConverter());
        return options;
    }

    /// <summary>
    /// Serializes a <see cref="CompiledView"/> to a UTF-8 JSON byte array.
    /// </summary>
    public static byte[] SerializeToUtf8Bytes(CompiledView view, bool includeDiagnostics = true)
    {
        ArgumentNullException.ThrowIfNull(view);

        using MemoryStream buffer = new();
        using (Utf8JsonWriter writer = new(buffer))
        {
            Write(writer, view, includeDiagnostics);
        }

        return buffer.ToArray();
    }

    /// <summary>
    /// Writes a <see cref="CompiledView"/> as a JSON object to <paramref name="writer"/>.
    /// </summary>
    public static void Write(Utf8JsonWriter writer, CompiledView view, bool includeDiagnostics = true)
    {
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(view);

        writer.WriteStartObject();
        writer.WriteString("title", view.Title);
        writer.WriteString("fingerprint", view.Fingerprint);

        if (view.TitleArguments is { Count: > 0 })
        {
            writer.WritePropertyName("titleArguments");
            WriteTitleArguments(writer, view.TitleArguments);
        }

        writer.WritePropertyName("options");
        JsonSerializer.Serialize(writer, view.Options, ValueJsonOptions);

        writer.WritePropertyName("regions");
        WriteRegions(writer, view.Regions);

        writer.WritePropertyName("dialogs");
        WriteDialogs(writer, view.Dialogs);

        writer.WritePropertyName("graph");
        WriteGraph(writer, view.Graph);

        writer.WritePropertyName("state");
        WriteStates(writer, view.State, view.ItemProjections);

        writer.WritePropertyName("sources");
        WriteSources(writer, view.Sources);

        writer.WritePropertyName("templates");
        WriteTemplates(writer, view.Templates);

        if (view.Contexts.All.Count > 0)
        {
            writer.WritePropertyName("contexts");
            WriteContexts(writer, view.Contexts);
        }

        writer.WritePropertyName("bindings");
        WriteBindings(writer, view.Bindings);

        writer.WritePropertyName("interactions");
        WriteInteractions(writer, view.Interactions);

        writer.WritePropertyName("events");
        WriteEvents(writer, view.Events);

        writer.WritePropertyName("validations");
        WriteValidations(writer, view.Validations);

        if (view.Validations.MessageTargets.Count > 0)
        {
            writer.WritePropertyName("validationMessageTargets");
            WriteValidationMessageTargets(writer, view.Validations.MessageTargets);
        }

        if (includeDiagnostics)
        {
            writer.WritePropertyName("itemProjections");
            WriteItemProjections(writer, view.ItemProjections);

            if (view.Warnings.Count > 0)
            {
                writer.WritePropertyName("warnings");
                WriteWarnings(writer, view.Warnings);
            }
        }

        writer.WriteEndObject();
    }

    private static void WriteTitleArguments(Utf8JsonWriter writer, IReadOnlyDictionary<string, object?> arguments)
    {
        writer.WriteStartObject();

        foreach (KeyValuePair<string, object?> entry in arguments)
        {
            writer.WritePropertyName(entry.Key);
            WriteTypedValue(writer, entry.Value);
        }

        writer.WriteEndObject();
    }

    /// <summary>
    /// Deserializes a <see cref="CompiledView"/> from UTF-8 JSON bytes.
    /// </summary>
    public static CompiledView Deserialize(ReadOnlySpan<byte> utf8Json)
    {
        Utf8JsonReader reader = new(utf8Json);
        return Read(ref reader);
    }

    /// <summary>
    /// Reads a <see cref="CompiledView"/> from a <see cref="Utf8JsonReader"/>.
    /// </summary>
    public static CompiledView Read(ref Utf8JsonReader reader)
    {
        using JsonDocument document = JsonDocument.ParseValue(ref reader);
        return Read(document.RootElement);
    }

    /// <summary>
    /// Reads a <see cref="CompiledView"/> from a <see cref="JsonElement"/>.
    /// </summary>
    public static CompiledView Read(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object)
            throw new JsonException("CompiledView wire payload must be a JSON object.");

        var title = root.GetProperty("title").GetString() ?? string.Empty;
        var fingerprint = root.GetProperty("fingerprint").GetString() ?? string.Empty;
        IReadOnlyDictionary<string, object?>? titleArguments = root.TryGetProperty("titleArguments", out JsonElement titleArgsElement)
            ? ReadTitleArguments(titleArgsElement)
            : null;
        UIViewOptions options = root.TryGetProperty("options", out JsonElement optionsElement)
            ? optionsElement.Deserialize<UIViewOptions>(ValueJsonOptions) ?? UIViewOptions.Default
            : UIViewOptions.Default;
        CompiledRegion[] regions = ReadRegions(root.GetProperty("regions"));
        CompiledDialog[] dialogs = ReadDialogs(root.GetProperty("dialogs"));
        UIComponentGraph graph = ReadGraph(root.GetProperty("graph"));
        UIComponentStateIndex state = ReadStates(root.GetProperty("state"));
        UICompiledBindingSourceIndex sources = ReadSources(root.GetProperty("sources"));
        UICompiledBindingTemplateIndex templates = ReadTemplates(root.GetProperty("templates"));
        UIComponentContextIndex contexts = root.TryGetProperty("contexts", out JsonElement contextsElement)
            ? ReadContexts(contextsElement)
            : new UIComponentContextIndex([]);
        UICompiledBindingIndex bindings = ReadBindings(root.GetProperty("bindings"), sources, templates);
        UIInteractionIndex interactions = ReadInteractions(root.GetProperty("interactions"));
        UIEventIndex events = ReadEvents(root.GetProperty("events"), sources, templates, graph);
        KeyValuePair<UIComponentId, UIPropertyAddress>[]? validationMessageTargets = root.TryGetProperty("validationMessageTargets", out JsonElement messageTargetsElement)
            ? ReadValidationMessageTargets(messageTargetsElement)
            : null;
        UIValidationIndex validations = ReadValidations(root.GetProperty("validations"), validationMessageTargets);
        UIItemProjectionIndex itemProjections = root.TryGetProperty("itemProjections", out JsonElement projectionsElement)
            ? ReadItemProjections(projectionsElement)
            : UIItemProjectionIndex.Empty;
        IReadOnlyList<UICompileWarning> warnings = root.TryGetProperty("warnings", out JsonElement warningsElement)
            ? ReadWarnings(warningsElement)
            : [];

        return new CompiledView
        {
            Title = title,
            TitleArguments = titleArguments,
            Options = options,
            Regions = regions,
            Dialogs = dialogs,
            Graph = graph,
            State = state,
            Sources = sources,
            Templates = templates,
            Contexts = contexts,
            Bindings = bindings,
            Interactions = interactions,
            Events = events,
            Validations = validations,
            ItemProjections = itemProjections,
            Warnings = warnings,
            Fingerprint = fingerprint,
        };
    }

    private static Dictionary<string, object?> ReadTitleArguments(JsonElement element)
    {
        Dictionary<string, object?> result = [with(StringComparer.Ordinal)];

        foreach (JsonProperty property in element.EnumerateObject())
            result[property.Name] = ReadTypedValue(property.Value);

        return result;
    }

    /// <summary>
    /// Coerces an untyped wire value (deserialized from a <c>ServerValueUIUpdate</c> or a
    /// wire item dictionary) into the target property's <paramref name="targetValueType"/>.
    /// </summary>
    public static object? CoerceWireValue(Type? targetValueType, object? value)
    {
        if (value is null || targetValueType is null)
            return value;

        Type targetType = Nullable.GetUnderlyingType(targetValueType) ?? targetValueType;

        if (targetType == typeof(UIItemsView))
        {
            if (value is CompiledUIItemsView or UIItemsView)
                return value;

            if (value is IReadOnlyDictionary<string, object?>)
                return DeserializeWireObject(value, typeof(CompiledUIItemsView));
        }

        if (targetType == typeof(UIPhrase))
        {
            if (value is UIPhrase or string)
                return value;

            if (value is IReadOnlyDictionary<string, object?>)
                return DeserializeWireObject(value, typeof(UIPhrase));
        }

        if (targetType == typeof(Uri))
        {
            if (value is Uri)
                return value;

            if (value is string uriText && Uri.TryCreate(uriText, UriKind.RelativeOrAbsolute, out Uri? parsedUri))
                return parsedUri;
        }

        if (targetType.IsInstanceOfType(value))
            return value;

        if (targetType.IsGenericType && targetType.GetGenericTypeDefinition() == typeof(UIResponsive<>) && value is IReadOnlyDictionary<string, object?>)
            return DeserializeWireObject(value, targetType);

        if (RecursiveValueCoercion.TryCoerce(value, targetType, out var coerced) && coerced is not null)
            return coerced;

        if (value is IReadOnlyDictionary<string, object?> or IReadOnlyList<object?> or string)
            return DeserializeWireObject(value, targetType);

        return value;
    }

    private static object? DeserializeWireObject(object value, Type targetType)
    {
        try
        {
            var utf8 = JsonSerializer.SerializeToUtf8Bytes(value, ValueJsonOptions);
            return JsonSerializer.Deserialize(utf8, targetType, ValueJsonOptions);
        }
        catch (JsonException)
        {
            return value;
        }
        catch (NotSupportedException)
        {
            return value;
        }
    }

    /// <summary>
    /// Materializes a strongly-typed row item <typeparamref name="TItem"/> from a wire dictionary when needed.
    /// </summary>
    public static bool TryMaterializeItem<TItem>(object? item, out TItem? materialized)
    {
        if (item is TItem typed)
        {
            materialized = typed;
            return true;
        }

        if (item is IReadOnlyDictionary<string, object?>)
        {
            try
            {
                var utf8 = JsonSerializer.SerializeToUtf8Bytes(item, ValueJsonOptions);
                materialized = JsonSerializer.Deserialize<TItem>(utf8, ValueJsonOptions);
                return materialized is not null;
            }
            catch (JsonException)
            {
            }
            catch (NotSupportedException)
            {
            }
        }

        materialized = default;
        return false;
    }

    private sealed record LayoutWireEntry(UIComponentStateLayout Layout, CompiledUIPropertyValue[] Defaults);

    private sealed class UriWireJsonConverter : JsonConverter<Uri>
    {
        public override Uri? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            var text = reader.GetString();
            return text is null ? null : new Uri(text, UriKind.RelativeOrAbsolute);
        }

        public override void Write(Utf8JsonWriter writer, Uri value, JsonSerializerOptions options)
            => writer.WriteStringValue(value.OriginalString);
    }

    private sealed class NIntWireJsonConverter : JsonConverter<nint>
    {
        public override nint Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
            => checked((nint)reader.GetInt64());

        public override void Write(Utf8JsonWriter writer, nint value, JsonSerializerOptions options)
            => writer.WriteNumberValue(value);
    }

    private sealed class NUIntWireJsonConverter : JsonConverter<nuint>
    {
        public override nuint Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
            => checked((nuint)reader.GetUInt64());

        public override void Write(Utf8JsonWriter writer, nuint value, JsonSerializerOptions options)
            => writer.WriteNumberValue(value);
    }

    private sealed class ColorVariantWireJsonConverter : JsonConverter<ColorVariant>
    {
        public override ColorVariant Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            if (reader.TokenType == JsonTokenType.String)
            {
                var text = reader.GetString();
                return UIThemeColor.TryParse(text, out UIThemeColor parsed) && (parsed.Light ?? parsed.Dark) is ColorVariant color
                    ? color
                    : throw new JsonException($"'{text}' is not a valid ColorVariant.");
            }

            if (reader.TokenType == JsonTokenType.StartObject)
            {
                using JsonDocument document = JsonDocument.ParseValue(ref reader);
                return RecursiveValueCoercion.TryCoerce(document.RootElement, out ColorVariant color)
                    ? color
                    : throw new JsonException("JSON object is not a valid ColorVariant.");
            }

            throw new JsonException($"Unexpected JSON token '{reader.TokenType}' when reading ColorVariant.");
        }

        public override void Write(Utf8JsonWriter writer, ColorVariant value, JsonSerializerOptions options)
            => writer.WriteStringValue(UIThemeColor.FromColorVariant(value).ToCanonical());
    }

    private sealed class UIThemeColorWireJsonConverter : JsonConverter<UIThemeColor>
    {
        public override UIThemeColor Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            if (reader.TokenType == JsonTokenType.String)
            {
                var text = reader.GetString();
                return UIThemeColor.TryParse(text, out UIThemeColor parsed)
                    ? parsed
                    : throw new JsonException($"'{text}' is not a valid UIThemeColor.");
            }

            if (reader.TokenType == JsonTokenType.StartObject)
            {
                using JsonDocument document = JsonDocument.ParseValue(ref reader);
                return RecursiveValueCoercion.TryCoerce(document.RootElement, out UIThemeColor color)
                    ? color
                    : throw new JsonException("JSON object is not a valid UIThemeColor.");
            }

            throw new JsonException($"Unexpected JSON token '{reader.TokenType}' when reading UIThemeColor.");
        }

        public override void Write(Utf8JsonWriter writer, UIThemeColor value, JsonSerializerOptions options)
        {
            writer.WriteStartObject();
            writer.WritePropertyName("style");
            JsonSerializer.Serialize(writer, value.Style, options);
            writer.WritePropertyName("light");
            JsonSerializer.Serialize(writer, value.Light, options);
            writer.WritePropertyName("dark");
            JsonSerializer.Serialize(writer, value.Dark, options);
            writer.WriteEndObject();
        }
    }

    private sealed class UIItemsQueryTermsWireJsonConverter : JsonConverter<UIItemsQueryTerms>
    {
        public override UIItemsQueryTerms? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            if (reader.TokenType == JsonTokenType.Null)
                return null;

            using JsonDocument doc = JsonDocument.ParseValue(ref reader);
            JsonElement root = doc.RootElement;
            var sortProperties = root.TryGetProperty("sortProperties", out JsonElement sp) ? sp.Deserialize<string[]>(options) ?? [] : [];
            var allowSearch = root.TryGetProperty("allowSearch", out JsonElement asEl) && asEl.GetBoolean();

            if (root.TryGetProperty("operatorsByProperty", out JsonElement opsByPropEl) && opsByPropEl.ValueKind == JsonValueKind.Object)
            {
                List<KeyValuePair<string, IEnumerable<UIComparisonOperator>>> filters = [];
                foreach (JsonProperty prop in opsByPropEl.EnumerateObject())
                    filters.Add(new KeyValuePair<string, IEnumerable<UIComparisonOperator>>(prop.Name, prop.Value.Deserialize<UIComparisonOperator[]>(options) ?? []));

                return new UIItemsQueryTerms(filters, sortProperties, allowSearch);
            }

            var filterProperties = root.TryGetProperty("filterProperties", out JsonElement fp) ? fp.Deserialize<string[]>(options) ?? [] : [];
            UIComparisonOperator[] operators = root.TryGetProperty("operators", out JsonElement opsEl) ? opsEl.Deserialize<UIComparisonOperator[]>(options) ?? [] : [];
            return new UIItemsQueryTerms(filterProperties, operators, sortProperties, allowSearch);
        }

        public override void Write(Utf8JsonWriter writer, UIItemsQueryTerms value, JsonSerializerOptions options)
        {
            writer.WriteStartObject();
            writer.WritePropertyName("filterProperties");
            JsonSerializer.Serialize(writer, value.FilterProperties.OrderBy(static p => p, StringComparer.Ordinal), options);
            writer.WritePropertyName("operators");
            JsonSerializer.Serialize(writer, value.Operators.OrderBy(static op => op), options);
            writer.WritePropertyName("sortProperties");
            JsonSerializer.Serialize(writer, value.SortProperties.OrderBy(static p => p, StringComparer.Ordinal), options);
            if (value.AllowSearch)
                writer.WriteBoolean("allowSearch", true);

            if (value.OperatorsByProperty is { Count: > 0 })
            {
                writer.WritePropertyName("operatorsByProperty");
                writer.WriteStartObject();
                foreach (KeyValuePair<string, FrozenSet<UIComparisonOperator>> entry in value.OperatorsByProperty.OrderBy(static e => e.Key, StringComparer.Ordinal))
                {
                    writer.WritePropertyName(entry.Key);
                    JsonSerializer.Serialize(writer, entry.Value.OrderBy(static op => op), options);
                }

                writer.WriteEndObject();
            }

            writer.WriteEndObject();
        }
    }

    private sealed class CompiledUIItemsViewWireJsonConverter : JsonConverter<CompiledUIItemsView>
    {
        public override CompiledUIItemsView? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            if (reader.TokenType == JsonTokenType.Null)
                return null;

            using JsonDocument doc = JsonDocument.ParseValue(ref reader);
            JsonElement root = doc.RootElement;
            CompiledUIItemsFilter[]? filters = root.TryGetProperty("filters", out JsonElement f) ? f.Deserialize<CompiledUIItemsFilter[]>(options) : null;
            CompiledUIItemsSort[]? sorts = root.TryGetProperty("sorts", out JsonElement s) ? s.Deserialize<CompiledUIItemsSort[]>(options) : null;

            return new CompiledUIItemsView(filters, sorts);
        }

        public override void Write(Utf8JsonWriter writer, CompiledUIItemsView value, JsonSerializerOptions options)
        {
            writer.WriteStartObject();
            if (value.Filters.Length > 0)
            {
                writer.WritePropertyName("filters");
                JsonSerializer.Serialize(writer, value.Filters, options);
            }

            if (value.Sorts.Length > 0)
            {
                writer.WritePropertyName("sorts");
                JsonSerializer.Serialize(writer, value.Sorts, options);
            }

            writer.WriteEndObject();
        }
    }

    private sealed class ModelInterfaceWireJsonConverter<TInterface, TModel> : JsonConverter<TInterface>
        where TInterface : class
        where TModel : class, TInterface
    {
        public override TInterface? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
            => JsonSerializer.Deserialize<TModel>(ref reader, options);

        public override void Write(Utf8JsonWriter writer, TInterface value, JsonSerializerOptions options)
            => JsonSerializer.Serialize(writer, value, value.GetType(), options);
    }

    private sealed class UIItemReadsWireJsonConverter : JsonConverter<UIItemReads>
    {
        public override UIItemReads? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            if (reader.TokenType == JsonTokenType.Null)
                return null;

            using JsonDocument doc = JsonDocument.ParseValue(ref reader);
            JsonElement root = doc.RootElement;
            if (root.TryGetProperty("isWhole", out JsonElement whole) && whole.GetBoolean())
                return UIItemReads.Whole;

            var paths = root.TryGetProperty("paths", out JsonElement pathsEl) ? pathsEl.Deserialize<string[]>(options) ?? [] : [];
            return new UIItemReads(paths);
        }

        public override void Write(Utf8JsonWriter writer, UIItemReads value, JsonSerializerOptions options)
        {
            writer.WriteStartObject();
            if (value.IsWhole)
            {
                writer.WriteBoolean("isWhole", true);
            }
            else
            {
                writer.WritePropertyName("paths");
                JsonSerializer.Serialize(writer, value.Paths.OrderBy(static p => p, StringComparer.Ordinal), options);
            }

            writer.WriteEndObject();
        }
    }
}
