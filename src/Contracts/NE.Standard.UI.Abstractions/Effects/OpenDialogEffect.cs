using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;
using NE.Standard.UI.Abstractions.Binding;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Primitives.Styling;

namespace NE.Standard.UI.Abstractions.Effects;

/// <summary>
/// Requests the UI client to open a dialog, either by its static key or by reading a component's value through an optional map.
/// </summary>
public sealed class OpenDialogEffect : ClientEffect
{
    /// <summary>
    /// Creates an effect that opens the dialog identified by <paramref name="dialogKey"/>.
    /// </summary>
    public OpenDialogEffect(string dialogKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dialogKey);

        DialogKey = dialogKey;
    }

    /// <summary>
    /// Creates an effect that opens the dialog identified by <paramref name="dialogKey"/> using <paramref name="loadingMode"/> while its opening command runs.
    /// </summary>
    public OpenDialogEffect(string dialogKey, UISurfaceLoadingMode loadingMode)
        : this(dialogKey)
    {
        LoadingMode = loadingMode;
    }

    [JsonConstructor]
    internal OpenDialogEffect(string? dialogKey, UISurfaceLoadingMode? loadingMode = null, UIComponentAddress? resolvedSource = null, IReadOnlyDictionary<string, string>? dialogKeys = null)
    {
        DialogKey = dialogKey ?? string.Empty;
        LoadingMode = loadingMode;
        ResolvedSource = resolvedSource;
        DialogKeys = dialogKeys;
    }

    private OpenDialogEffect(UIComponentReference source, IReadOnlyDictionary<string, string>? dialogKeys, UISurfaceLoadingMode? loadingMode, UIComponentAddress? resolvedSource = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(source.Id);

        DialogKey = string.Empty;
        Source = source;
        ResolvedSource = resolvedSource;
        DialogKeys = dialogKeys;
        LoadingMode = loadingMode;
    }

    /// <summary>
    /// Creates an effect that opens the dialog selected by the current value of <paramref name="sourceComponentId"/>, mapped through
    /// <paramref name="dialogKeys"/> (or used directly as the dialog key when <paramref name="dialogKeys"/> is <see langword="null"/>).
    /// </summary>
    public static OpenDialogEffect FromValue(string sourceComponentId, IReadOnlyDictionary<string, string>? dialogKeys = null, UISurfaceLoadingMode? loadingMode = null, params object?[]? dynamicParameters)
        => FromValue(new UIComponentReference(sourceComponentId, dynamicParameters), dialogKeys, loadingMode);

    /// <summary>
    /// Creates an effect that opens the dialog selected by the current value of <paramref name="sourceComponent"/>, mapped through
    /// <paramref name="dialogKeys"/> (or used directly as the dialog key when <paramref name="dialogKeys"/> is <see langword="null"/>).
    /// </summary>
    public static OpenDialogEffect FromValue(IBindableComponent sourceComponent, IReadOnlyDictionary<string, string>? dialogKeys = null, UISurfaceLoadingMode? loadingMode = null, params object?[]? dynamicParameters)
        => FromValue(new UIComponentReference(sourceComponent, dynamicParameters), dialogKeys, loadingMode);

    /// <summary>
    /// Creates an effect that opens the dialog selected by the current value of <paramref name="source"/>.
    /// </summary>
    public static OpenDialogEffect FromValue(UIComponentReference source, IReadOnlyDictionary<string, string>? dialogKeys = null, UISurfaceLoadingMode? loadingMode = null)
        => new(source, dialogKeys, loadingMode);

    /// <inheritdoc />
    public override string Kind => ClientEffectKinds.OpenDialog;

    /// <summary>
    /// Gets the static dialog key, or empty when resolved dynamically from <see cref="Source"/>.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public string DialogKey { get; }

    /// <summary>
    /// Gets the loading presentation override used while an accompanying command populates the dialog.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public UISurfaceLoadingMode? LoadingMode { get; init; }

    /// <summary>
    /// Gets the authoring component reference whose value selects the dialog key.
    /// </summary>
    [JsonIgnore]
    public UIComponentReference Source { get; }

    /// <summary>
    /// Gets the compiled component address whose value selects the dialog key.
    /// </summary>
    [JsonInclude]
    [JsonPropertyName("source")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public UIComponentAddress? ResolvedSource { get; }

    /// <inheritdoc />
    [JsonIgnore]
    internal override UIComponentAddress? ResolvedComponentAddress => ResolvedSource;

    /// <summary>
    /// Gets the optional value-to-dialog-key lookup table used with <see cref="Source"/>.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyDictionary<string, string>? DialogKeys { get; init; }

    /// <summary>
    /// An opening is complete on the page — the server keeps no open state — so an interaction may raise it; a dialog the controller
    /// fills first opens from the command that fills it or on frame 0 via <c>InteractBefore</c>.
    /// </summary>
    [JsonIgnore]
    public override bool CanRunInInteraction => true;

    /// <inheritdoc />
    public override ClientEffect Resolve(IUIReferenceResolver resolver)
    {
        ArgumentNullException.ThrowIfNull(resolver);

        if (!string.IsNullOrEmpty(DialogKey))
        {
            resolver.EnsureDialogDeclared(DialogKey);
            return this;
        }

        if (DialogKeys is not null)
        {
            foreach (var mappedKey in DialogKeys.Values)
                resolver.EnsureDialogDeclared(mappedKey);
        }

        return ResolvedSource is not null || string.IsNullOrWhiteSpace(Source.Id)
            ? this
            : new OpenDialogEffect(Source, DialogKeys, LoadingMode, resolver.ResolveComponent(Source));
    }

    internal override ClientEffect WithResolvedComponentAddress(UIComponentAddress address)
        => !string.IsNullOrEmpty(DialogKey) ? this : new OpenDialogEffect(Source, DialogKeys, LoadingMode, address);
}
