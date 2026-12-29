using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using NE.Colors;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Effects;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Abstractions.Navigation;
using NE.Standard.UI.Abstractions.Styling.Theme;
using NE.Standard.UI.Primitives.Localization;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Shell.Commands;
using Xunit;

namespace NE.Test.Standard.UI.Commands;

/// <summary>
/// Guards the wire shape of <see cref="ClientEffect"/>: without <see cref="ClientEffectJsonConverter"/> an
/// array serializes by its declared element type and every derived member is stripped.
/// </summary>
public sealed class ClientEffectSerializationTests
{
    private static readonly JsonSerializerOptions WebOptions = new(JsonSerializerDefaults.Web);

    private static readonly Dictionary<string, object?> AddressParameters = new() { ["role"] = "db", ["tag"] = new[] { "a", "b" }, ["max"] = 120, ["q"] = null };

    [Fact]
    public void EffectShouldSerializeDerivedMembersThroughBaseTypedArray()
    {
        UICommandResult result = UICommandResult.Ok(
        [
            new NavigateEffect(new UINavigationRequest { Route = "/target" }),
            new ShowNotificationEffect("saved", UIColorStyle.Success),
            new OpenDialogEffect("details")
        ]);

        var json = JsonSerializer.Serialize(result, WebOptions);

        Assert.Contains("\"/target\"", json, StringComparison.Ordinal);
        Assert.Contains("\"saved\"", json, StringComparison.Ordinal);
        Assert.Contains("\"details\"", json, StringComparison.Ordinal);
    }

    [Fact]
    public void EveryEffectShouldCarryItsOwnKindDiscriminator()
    {
        (ClientEffect Effect, string Expected)[] cases =
        [
            (new NavigateEffect(new UINavigationRequest { Route = "/target" }), ClientEffectKinds.Navigate),
            (new NavigateBackEffect("/notes"), ClientEffectKinds.NavigateBack),
            (new FocusEffect("field"), ClientEffectKinds.Focus),
            (new ScrollToEffect("field"), ClientEffectKinds.ScrollTo),
            (new ScrollToItemEffect("feed", "m5"), ClientEffectKinds.ScrollToItem),
            (new OpenDialogEffect("details"), ClientEffectKinds.OpenDialog),
            (new CloseDialogEffect("details"), ClientEffectKinds.CloseDialog),
            (new ShowNotificationEffect("saved"), ClientEffectKinds.ShowNotification),
            (new AnnounceEffect("saved"), ClientEffectKinds.Announce),
            (new SetThemeEffect(UIThemeMode.Dark), ClientEffectKinds.SetTheme),
            (new SetThemeColorsEffect(UIThemeColors.Create(new ColorVariant(ColorName.Flare))), ClientEffectKinds.SetThemeColors),
            (new SetLanguageEffect("ru"), ClientEffectKinds.SetLanguage),
            (new RenameItemEffect("files", "readme"), ClientEffectKinds.RenameItem),
            (CopyToClipboardEffect.Literal("copied"), ClientEffectKinds.CopyToClipboard),
            (CopyToClipboardEffect.ValueOf("field"), ClientEffectKinds.CopyToClipboard),
            (InsertTextEffect.Literal("composer", "hello"), ClientEffectKinds.InsertText),
            (new DiscardFormEffect("editor"), ClientEffectKinds.DiscardForm),
            (new OpenPickerEffect("attachments"), ClientEffectKinds.OpenPicker),
            (new ExpandFieldEffect("prompt"), ClientEffectKinds.ExpandField),
            (new ConfirmLeaveEffect("/target"), ClientEffectKinds.ConfirmLeave),
            (new ReplaceAddressEffect(null), ClientEffectKinds.ReplaceAddress),
            (new PushAddressEffect(null), ClientEffectKinds.PushAddress),
            (new ShowImageEffect("/images/a.jpg"), ClientEffectKinds.ShowImage),
            (ShowImageEffect.AmongRows("photo"), ClientEffectKinds.ShowImage),
            (new DevelopmentReportEffect("A command's effect named nothing."), ClientEffectKinds.DevelopmentReport)
        ];

        for (var i = 0; i < cases.Length; i++)
        {
            (ClientEffect effect, var expected) = cases[i];

            Assert.Equal(expected, effect.Kind);

            using JsonDocument document = JsonDocument.Parse(JsonSerializer.Serialize(effect, WebOptions));

            Assert.Equal(expected, document.RootElement.GetProperty("kind").GetString());
        }
    }

    /// <summary>
    /// Every built-in kind reads back into an effect of the same kind, from what it is sent as; a kind added without a type to
    /// read it into fails here rather than on the wire.
    /// </summary>
    [Fact]
    public void EveryBuiltInKindShouldHaveATypeToReadBack()
    {
        CompiledScrollToEffectProbe resolver = new();

        ClientEffect[] effects =
        [
            new NavigateEffect(new UINavigationRequest { Route = "/target" }),
            new FocusEffect("field"),
            new ScrollToEffect("field"),
            new ScrollToItemEffect("feed", "m5"),
            new OpenDialogEffect("details"),
            new CloseDialogEffect("details"),
            new ShowNotificationEffect("saved"),
            new AnnounceEffect("saved"),
            new DownloadFileEffect("/_ne/files/token", "report.txt"),
            new ScrollEffect("panel", ScrollPosition.End),
            new SetThemeEffect(UIThemeMode.Dark),
            new SetThemeColorsEffect(UIThemeColors.Create(new ColorVariant(ColorName.Flare))),
            new SetLanguageEffect("ru"),
            new RenameItemEffect("files", "readme"),
            CopyToClipboardEffect.Literal("copied"),
            InsertTextEffect.Literal("composer", "hello"),
            new DiscardFormEffect("editor"),
            new OpenPickerEffect("attachments"),
            new ExpandFieldEffect("prompt"),
            new ConfirmLeaveEffect("/target"),
            new NavigateEffect("/notes?id=4#outline"),
            new NavigateBackEffect("/notes?folder=work"),
            new ReplaceAddressEffect(new Dictionary<string, object?> { ["sort"] = "price" }),
            new PushAddressEffect(new Dictionary<string, object?> { ["message"] = "m1" }),
            new RequestNotificationPermissionEffect(),
            new ShowSystemNotificationEffect("New message", "From Ann") { Tag = "chat:42", When = UINotificationWhen.Always, Fallback = UINotificationFallback.None },
            new ShowImageEffect([new UILightboxImage("/images/a.jpg", "Harbour") { AltText = "The harbour at dusk" }, new UILightboxImage("/images/b.jpg")], 1),
            new DevelopmentReportEffect("A command's effect named nothing.")
        ];

        HashSet<string> kinds = [with(StringComparer.Ordinal)];

        foreach (ClientEffect effect in effects)
        {
            ClientEffect sent = effect.Resolve(resolver);
            ClientEffect? read = JsonSerializer.Deserialize<ClientEffect>(JsonSerializer.Serialize(sent, WebOptions), WebOptions);

            Assert.NotNull(read);
            Assert.Equal(sent.Kind, read.Kind);
            Assert.IsType(sent.GetType(), read);

            _ = kinds.Add(sent.Kind);
        }

        foreach (FieldInfo field in typeof(ClientEffectKinds).GetFields(BindingFlags.Public | BindingFlags.Static))
            Assert.Contains((string)field.GetValue(null)!, kinds);
    }

    /// <summary>
    /// A notification's words travel as a translatable value does, for the page to translate: a string as the author's text, read by
    /// the plain rule, a phrase as its key and arguments.
    /// </summary>
    [Fact]
    public void ANotificationShouldCarryItsWordsForThePage()
    {
        ShowNotificationEffect text = new("home.saved", UIColorStyle.Success);
        ShowNotificationEffect phrase = new(UIPhrase.Of("home.saved-as", ("name", "Ann")));

        using JsonDocument textDocument = JsonDocument.Parse(JsonSerializer.Serialize<ClientEffect>(text, WebOptions));
        using JsonDocument phraseDocument = JsonDocument.Parse(JsonSerializer.Serialize<ClientEffect>(phrase, WebOptions));

        Assert.Equal("home.saved", textDocument.RootElement.GetProperty("message").GetProperty("text").GetString());
        Assert.Equal("home.saved-as", phraseDocument.RootElement.GetProperty("message").GetProperty("key").GetString());
        Assert.Equal("Ann", phraseDocument.RootElement.GetProperty("message").GetProperty("args").GetProperty("name").GetString());

        ShowNotificationEffect read = Assert.IsType<ShowNotificationEffect>(JsonSerializer.Deserialize<ClientEffect>(JsonSerializer.Serialize<ClientEffect>(phrase, WebOptions), WebOptions));

        Assert.Equal(phrase.Message, read.Message);
        Assert.Equal(UIPhrase.Text("home.saved"), text.Message);
    }

    /// <summary>
    /// An announcement's words travel as a notification's do, with how urgently they are said; it reads back whole, and an interaction
    /// may raise it, since it needs nothing of the server.
    /// </summary>
    [Fact]
    public void AnAnnouncementShouldCarryItsWordsAndPoliteness()
    {
        AnnounceEffect polite = new("home.saved");
        AnnounceEffect assertive = new(UIPhrase.Of("home.results", ("count", 12)), AnnouncePoliteness.Assertive);

        using JsonDocument politeDocument = JsonDocument.Parse(JsonSerializer.Serialize<ClientEffect>(polite, WebOptions));
        using JsonDocument assertiveDocument = JsonDocument.Parse(JsonSerializer.Serialize<ClientEffect>(assertive, WebOptions));

        Assert.Equal(ClientEffectKinds.Announce, politeDocument.RootElement.GetProperty("kind").GetString());
        Assert.Equal("home.saved", politeDocument.RootElement.GetProperty("message").GetProperty("text").GetString());
        Assert.Equal((int)AnnouncePoliteness.Polite, politeDocument.RootElement.GetProperty("politeness").GetInt32());
        Assert.Equal("home.results", assertiveDocument.RootElement.GetProperty("message").GetProperty("key").GetString());
        Assert.Equal((int)AnnouncePoliteness.Assertive, assertiveDocument.RootElement.GetProperty("politeness").GetInt32());

        AnnounceEffect read = Assert.IsType<AnnounceEffect>(JsonSerializer.Deserialize<ClientEffect>(JsonSerializer.Serialize<ClientEffect>(assertive, WebOptions), WebOptions));

        Assert.Equal(assertive.Message.Key, read.Message.Key);
        Assert.Equal(AnnouncePoliteness.Assertive, read.Politeness);
        Assert.True(polite.CanRunInInteraction);
    }

    /// <summary>
    /// A notification's action travels as its words and the id the runtime offered it under — never the command or its argument — and
    /// its duration in whole milliseconds; what is sent reads back the same.
    /// </summary>
    [Fact]
    public void ANotificationsActionShouldTravelAsItsWordsAndOfferedId()
    {
        OfferingProbe resolver = new();
        ShowNotificationEffect authored = new(UIPhrase.Of("demo.deleted"), UIColorStyle.Success)
        {
            Action = new UINotificationAction(UIPhrase.Of("demo.undo"), "Restore", "m42", UIButtonVariant.Danger),
            Duration = TimeSpan.FromSeconds(8)
        };

        ShowNotificationEffect sent = Assert.IsType<ShowNotificationEffect>(authored.Resolve(resolver));
        var json = JsonSerializer.Serialize<ClientEffect>(sent, WebOptions);

        using JsonDocument document = JsonDocument.Parse(json);
        JsonElement action = document.RootElement.GetProperty("action");

        Assert.Equal(("Restore", "m42"), resolver.Offered);
        Assert.Equal(8000, document.RootElement.GetProperty("durationMs").GetInt32());
        Assert.Equal("demo.undo", action.GetProperty("title").GetProperty("key").GetString());
        Assert.Equal("offer-1", action.GetProperty("id").GetString());
        Assert.Equal((int)UIButtonVariant.Danger, action.GetProperty("variant").GetInt32());
        Assert.DoesNotContain("Restore", json, StringComparison.Ordinal);
        Assert.DoesNotContain("m42", json, StringComparison.Ordinal);

        ShowNotificationEffect read = Assert.IsType<ShowNotificationEffect>(JsonSerializer.Deserialize<ClientEffect>(json, WebOptions));

        Assert.Equal(sent.Message, read.Message);
        Assert.Equal(TimeSpan.FromSeconds(8), read.Duration);
        Assert.Equal(UIPhrase.Of("demo.undo"), read.Action!.Title);
        Assert.Equal("offer-1", read.Action.Id);
        Assert.Equal(UIButtonVariant.Danger, read.Action.Variant);
        Assert.Equal(UIButtonVariant.Surface, new UINotificationAction("Undo", "Restore").Variant);
        Assert.Same(read, read.Resolve(resolver));
    }

    /// <summary>A plain notification carries neither, and a duration it cannot stand for is refused where it is written.</summary>
    [Fact]
    public void ANotificationWithoutActionShouldCarryNoActionOrDuration()
    {
        using JsonDocument document = JsonDocument.Parse(JsonSerializer.Serialize<ClientEffect>(new ShowNotificationEffect("saved"), WebOptions));

        Assert.False(document.RootElement.TryGetProperty("action", out _));
        Assert.False(document.RootElement.TryGetProperty("durationMs", out _));
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new ShowNotificationEffect("saved") { Duration = TimeSpan.Zero });
    }

    private sealed class OfferingProbe : IUIReferenceResolver
    {
        public (string Command, object? Argument)? Offered { get; private set; }

        public UIComponentId ResolveComponentId(string componentId)
            => new(7);

        public string OfferCommand(string command, object? argument)
        {
            Offered = (command, argument);

            return "offer-1";
        }
    }

    /// <summary>The language travels bare, and the page may raise the switch itself.</summary>
    [Fact]
    public void ALanguageSwitchShouldCarryItsLanguage()
    {
        SetLanguageEffect effect = new("ru");

        using JsonDocument document = JsonDocument.Parse(JsonSerializer.Serialize<ClientEffect>(effect, WebOptions));

        Assert.Equal(ClientEffectKinds.SetLanguage, document.RootElement.GetProperty("kind").GetString());
        Assert.Equal("ru", document.RootElement.GetProperty("language").GetString());
        Assert.True(effect.CanRunInInteraction);
    }

    /// <summary>
    /// An address effect carries the parameters its query is written from, as a navigation's travel: a collection as an array, a
    /// null as itself, for the page to leave out; neither runs in an interaction, since the address is the controller's state.
    /// </summary>
    [Fact]
    public void AnAddressEffectShouldCarryItsParameters()
    {
        ClientEffect[] effects =
        [
            new ReplaceAddressEffect(AddressParameters),
            new PushAddressEffect(AddressParameters)
        ];

        foreach (ClientEffect effect in effects)
        {
            using JsonDocument document = JsonDocument.Parse(JsonSerializer.Serialize(effect, WebOptions));
            JsonElement parameters = document.RootElement.GetProperty("parameters");

            Assert.Equal("db", parameters.GetProperty("role").GetString());
            Assert.Equal(["a", "b"], [.. parameters.GetProperty("tag").EnumerateArray().Select(static tag => tag.GetString())]);
            Assert.Equal(120, parameters.GetProperty("max").GetInt32());
            Assert.Equal(JsonValueKind.Null, parameters.GetProperty("q").ValueKind);
            Assert.False(effect.CanRunInInteraction);
        }

        Assert.Empty(new ReplaceAddressEffect(null).Parameters);
        _ = Assert.Throws<ArgumentException>(() => new PushAddressEffect(new Dictionary<string, object?> { [" "] = "x" }));
    }

    /// <summary>Back names no address a link could carry, so it runs in an interaction; its fallback is the site's root unless given.</summary>
    [Fact]
    public void ABackShouldCarryItsFallbackAndRunInAnInteraction()
    {
        using JsonDocument document = JsonDocument.Parse(JsonSerializer.Serialize<ClientEffect>(new NavigateBackEffect("/notes?folder=work"), WebOptions));

        Assert.Equal("/notes?folder=work", document.RootElement.GetProperty("fallback").GetString());
        Assert.Equal("/", new NavigateBackEffect().Fallback);
        Assert.True(new NavigateBackEffect().CanRunInInteraction);
        Assert.False(new NavigateEffect("/notes").CanRunInInteraction);
        _ = Assert.Throws<ArgumentException>(() => new NavigateBackEffect(" "));
    }

    /// <summary>The discriminator is open: an outside package names its own kind with no registration.</summary>
    [Fact]
    public void AnAddOnsOwnEffectShouldTravelUnderItsOwnKind()
    {
        UICommandResult result = UICommandResult.Ok([new ConfettiEffect("gold")]);

        using JsonDocument document = JsonDocument.Parse(JsonSerializer.Serialize(result, WebOptions));

        JsonElement effect = document.RootElement.GetProperty("effects")[0];

        Assert.Equal("acme.confetti", effect.GetProperty("kind").GetString());
        Assert.Equal("gold", effect.GetProperty("colour").GetString());
    }

    private sealed class ConfettiEffect(string colour) : ClientEffect
    {
        public override string Kind => "acme.confetti";

        public string Colour { get; } = colour;
    }

    [Fact]
    public void ResolvedTargetEffectShouldSerializeItsCompiledAddress()
    {
        ClientEffect resolved = new CompiledScrollToEffectProbe().Resolve();

        using JsonDocument document = JsonDocument.Parse(JsonSerializer.Serialize(resolved, WebOptions));

        Assert.Equal(ClientEffectKinds.ScrollTo, document.RootElement.GetProperty("kind").GetString());
        // The bare number, not an object around it: a compiled id is a number, and the wire says so.
        Assert.Equal(7, document.RootElement.GetProperty("target").GetProperty("id").GetInt32());
        Assert.Equal((int)ScrollToBehavior.Smooth, document.RootElement.GetProperty("behavior").GetInt32());
    }

    /// <summary>The two shapes are one kind: a literal travels as text and a component as its compiled address, never both.</summary>
    [Fact]
    public void CopyEffectShouldCarryEitherTheTextOrTheResolvedTarget()
    {
        CompiledScrollToEffectProbe resolver = new();

        using JsonDocument literal = JsonDocument.Parse(JsonSerializer.Serialize(CopyToClipboardEffect.Literal("copied").Resolve(resolver), WebOptions));
        using JsonDocument value = JsonDocument.Parse(JsonSerializer.Serialize(CopyToClipboardEffect.ValueOf("field").Resolve(resolver), WebOptions));

        Assert.Equal("copied", literal.RootElement.GetProperty("text").GetString());
        Assert.Equal(JsonValueKind.Null, literal.RootElement.GetProperty("target").ValueKind);
        Assert.False(literal.RootElement.TryGetProperty("message", out _));
        Assert.False(literal.RootElement.TryGetProperty("tone", out _));
        Assert.Equal(JsonValueKind.Null, value.RootElement.GetProperty("text").ValueKind);
        Assert.Equal(7, value.RootElement.GetProperty("target").GetProperty("id").GetInt32());

        ClientEffect roundTrippedCopy = JsonSerializer.Deserialize<ClientEffect>(
            JsonSerializer.Serialize(CopyToClipboardEffect.ValueOf("field").WithNotification().Resolve(resolver), WebOptions),
            WebOptions)!;
        CopyToClipboardEffect notifiedCopy = Assert.IsType<CopyToClipboardEffect>(roundTrippedCopy);
        Assert.Equal("ui.notification.copied", notifiedCopy.Message?.Key);
        Assert.Equal(UIColorStyle.Info, notifiedCopy.Tone);

        ClientEffect roundTrippedPermission = JsonSerializer.Deserialize<ClientEffect>(
            JsonSerializer.Serialize<ClientEffect>(new RequestNotificationPermissionEffect().WithDeniedNotification("Blocked.", UIColorStyle.Danger), WebOptions),
            WebOptions)!;
        RequestNotificationPermissionEffect deniedPermission = Assert.IsType<RequestNotificationPermissionEffect>(roundTrippedPermission);
        Assert.Equal("Blocked.", deniedPermission.DeniedMessage?.Key);
        Assert.True(deniedPermission.DeniedMessage?.IsText);
        Assert.Equal(UIColorStyle.Danger, deniedPermission.DeniedTone);
    }

    /// <summary>An insertion travels its field's address and either its text or the mark that the row's key or value is the text.</summary>
    [Fact]
    public void InsertTextEffectShouldCarryItsFieldAndEitherTheTextOrTheRowsKey()
    {
        CompiledScrollToEffectProbe resolver = new();

        using JsonDocument literal = JsonDocument.Parse(JsonSerializer.Serialize(InsertTextEffect.Literal("composer", "hello").Resolve(resolver), WebOptions));
        using JsonDocument key = JsonDocument.Parse(JsonSerializer.Serialize(InsertTextEffect.CurrentItemKey("composer").Resolve(resolver), WebOptions));
        using JsonDocument value = JsonDocument.Parse(JsonSerializer.Serialize(InsertTextEffect.CurrentItemValue("composer").Resolve(resolver), WebOptions));

        Assert.Equal("hello", literal.RootElement.GetProperty("text").GetString());
        Assert.False(literal.RootElement.GetProperty("itemKey").GetBoolean());
        Assert.False(literal.RootElement.GetProperty("itemValue").GetBoolean());
        Assert.Equal(7, literal.RootElement.GetProperty("target").GetProperty("id").GetInt32());
        Assert.Equal(JsonValueKind.Null, key.RootElement.GetProperty("text").ValueKind);
        Assert.True(key.RootElement.GetProperty("itemKey").GetBoolean());
        Assert.False(key.RootElement.GetProperty("itemValue").GetBoolean());
        Assert.Equal(JsonValueKind.Null, value.RootElement.GetProperty("text").ValueKind);
        Assert.False(value.RootElement.GetProperty("itemKey").GetBoolean());
        Assert.True(value.RootElement.GetProperty("itemValue").GetBoolean());
        Assert.True(InsertTextEffect.Literal("composer", "hello").CanRunInInteraction);
    }

    /// <summary>A literal is some text: an empty one would insert nothing and still raise the field's input.</summary>
    [Fact]
    public void InsertTextEffectShouldRefuseAnEmptyLiteral()
    {
        _ = Assert.Throws<ArgumentException>(() => InsertTextEffect.Literal("composer", ""));
        _ = Assert.Throws<ArgumentNullException>(() => InsertTextEffect.Literal("composer", null!));
    }

    /// <summary>A chooser opens only in the reader's own press, so an interaction may raise it; it travels its input's compiled address.</summary>
    /// <summary>Resolving issues a system notification's tag and keeps every other option as it was given.</summary>
    [Fact]
    public void ASystemNotificationResolvesWithEveryOptionKept()
    {
        ShowSystemNotificationEffect effect = new("Title", "Body")
        {
            Icon = "/icon.png",
            Address = "/inbox",
            AddressTitle = UIPhrase.Text("Read"),
            Silent = true,
            RequireInteraction = true,
            When = UINotificationWhen.Always,
            Fallback = UINotificationFallback.None
        };

        ShowSystemNotificationEffect resolved = Assert.IsType<ShowSystemNotificationEffect>(effect.Resolve(new CompiledScrollToEffectProbe()));

        Assert.NotSame(effect, resolved);
        Assert.Null(effect.Tag);
        Assert.False(string.IsNullOrEmpty(resolved.Tag));

        foreach (PropertyInfo option in typeof(ShowSystemNotificationEffect).GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (option.Name != nameof(ShowSystemNotificationEffect.Tag))
                Assert.Equal(option.GetValue(effect), option.GetValue(resolved));
        }
    }

    /// <summary>Whether an effect may run in an interaction is the server's to know; the page never reads it.</summary>
    [Fact]
    public void NoEffectShouldSendWhetherItRunsInAnInteraction()
    {
        CompiledScrollToEffectProbe resolver = new();
        ClientEffect[] effects =
        [
            new NavigateEffect(new UINavigationRequest { Route = "/target" }),
            new NavigateBackEffect(),
            new AnnounceEffect("saved"),
            new FocusEffect("field"),
            new FocusEffect("field").Resolve(resolver),
            CopyToClipboardEffect.Literal("copied"),
            CopyToClipboardEffect.ValueOf("field").Resolve(resolver),
            InsertTextEffect.Literal("composer", "hello"),
            InsertTextEffect.Literal("composer", "hello").Resolve(resolver),
            new OpenPickerEffect("attachments"),
            new OpenPickerEffect("attachments").Resolve(resolver),
            new ShowImageEffect("/images/a.jpg"),
            ShowImageEffect.Of("photo").Resolve(resolver)
        ];

        foreach (ClientEffect effect in effects)
        {
            using JsonDocument document = JsonDocument.Parse(JsonSerializer.Serialize(effect, WebOptions));

            Assert.False(document.RootElement.TryGetProperty("canRunInInteraction", out _), $"{effect.GetType().Name} sends canRunInInteraction.");
        }
    }

    [Fact]
    public void OpenPickerEffectShouldRunInAnInteractionAndCarryItsInput()
    {
        OpenPickerEffect effect = new("attachments");

        using JsonDocument document = JsonDocument.Parse(JsonSerializer.Serialize(effect.Resolve(new CompiledScrollToEffectProbe()), WebOptions));

        Assert.True(effect.CanRunInInteraction);
        Assert.Equal(ClientEffectKinds.OpenPicker, document.RootElement.GetProperty("kind").GetString());
        Assert.Equal(7, document.RootElement.GetProperty("target").GetProperty("id").GetInt32());
    }

    /// <summary>
    /// A lightbox travels its pictures, each with its words, and where to start; or the component to read its picture off when it runs,
    /// with its rows where asked. Either runs in an interaction.
    /// </summary>
    [Fact]
    public void ShowImageEffectShouldCarryEitherItsPicturesOrItsComponent()
    {
        CompiledScrollToEffectProbe resolver = new();
        ShowImageEffect given = new([new UILightboxImage("/images/a.jpg", "Harbour") { AltText = "The harbour at dusk" }, new UILightboxImage("https://cdn.example/b.jpg")], 1);

        using JsonDocument set = JsonDocument.Parse(JsonSerializer.Serialize(given.Resolve(resolver), WebOptions));
        using JsonDocument urls = JsonDocument.Parse(JsonSerializer.Serialize(new ShowImageEffect(["/a.jpg", "/b.jpg", "/c.jpg"], 2).Resolve(resolver), WebOptions));
        using JsonDocument rows = JsonDocument.Parse(JsonSerializer.Serialize(ShowImageEffect.AmongRows("photo").Resolve(resolver), WebOptions));

        JsonElement first = set.RootElement.GetProperty("images")[0];

        Assert.True(given.CanRunInInteraction);
        Assert.True(ShowImageEffect.Of("photo").CanRunInInteraction);
        Assert.Equal("/images/a.jpg", first.GetProperty("source").GetString());
        Assert.Equal("Harbour", first.GetProperty("caption").GetProperty("text").GetString());
        Assert.Equal("The harbour at dusk", first.GetProperty("altText").GetProperty("text").GetString());
        Assert.False(set.RootElement.GetProperty("images")[1].TryGetProperty("caption", out _));
        Assert.Equal(1, set.RootElement.GetProperty("startIndex").GetInt32());
        Assert.Equal(JsonValueKind.Null, set.RootElement.GetProperty("target").ValueKind);
        Assert.Equal(3, urls.RootElement.GetProperty("images").GetArrayLength());
        Assert.Equal(2, urls.RootElement.GetProperty("startIndex").GetInt32());
        Assert.Equal(0, rows.RootElement.GetProperty("images").GetArrayLength());
        Assert.Equal(7, rows.RootElement.GetProperty("target").GetProperty("id").GetInt32());
        Assert.True(rows.RootElement.GetProperty("rows").GetBoolean());
    }

    /// <summary>A picture is fetched only from a path, http(s) or an image data URL; a set is not empty and starts inside itself.</summary>
    [Fact]
    public void ShowImageEffectShouldRefuseWhatNoPictureIsFetchedFrom()
    {
        _ = Assert.Throws<ArgumentException>(() => new ShowImageEffect("javascript:alert(1)"));
        _ = Assert.Throws<ArgumentException>(() => new ShowImageEffect("data:text/html,<script>alert(1)</script>"));
        _ = Assert.Throws<ArgumentException>(() => new ShowImageEffect("//elsewhere.example/a.jpg"));
        _ = Assert.Throws<ArgumentException>(() => new ShowImageEffect(["/a.jpg", "vbscript:x"]));
        _ = Assert.Throws<ArgumentException>(() => new ShowImageEffect(" "));
        _ = Assert.Throws<ArgumentException>(() => new ShowImageEffect(Array.Empty<string>()));
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new ShowImageEffect(["/a.jpg"], 1));
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new ShowImageEffect(["/a.jpg"], -1));
        _ = Assert.Throws<ArgumentException>(() => ShowImageEffect.Of(" "));
        Assert.Equal("data:image/png;base64,AAAA", new ShowImageEffect("data:image/png;base64,AAAA").Images[0].Source);
    }

    /// <summary>A row is named by its host's compiled address and its item's key; at the top at once unless the effect says otherwise.</summary>
    [Fact]
    public void ScrollToItemEffectShouldCarryItsHostTheKeyAndWhereTheRowStands()
    {
        ScrollToItemEffect effect = new("feed", "m5");

        using JsonDocument document = JsonDocument.Parse(JsonSerializer.Serialize(effect.Resolve(new CompiledScrollToEffectProbe()), WebOptions));
        using JsonDocument centred = JsonDocument.Parse(JsonSerializer.Serialize(new ScrollToItemEffect("feed", "m5") { Block = ScrollToBlock.Center, Behavior = ScrollToBehavior.Smooth }.Resolve(new CompiledScrollToEffectProbe()), WebOptions));

        Assert.True(effect.CanRunInInteraction);
        Assert.Equal(7, document.RootElement.GetProperty("target").GetProperty("id").GetInt32());
        Assert.Equal("m5", document.RootElement.GetProperty("key").GetString());
        Assert.Equal((int)ScrollToBlock.Start, document.RootElement.GetProperty("block").GetInt32());
        Assert.Equal((int)ScrollToBehavior.Auto, document.RootElement.GetProperty("behavior").GetInt32());
        Assert.Equal((int)ScrollToBlock.Center, centred.RootElement.GetProperty("block").GetInt32());
        Assert.Equal((int)ScrollToBehavior.Smooth, centred.RootElement.GetProperty("behavior").GetInt32());
        _ = Assert.Throws<ArgumentException>(() => new ScrollToItemEffect("feed", " "));
    }

    [Fact]
    public void UnknownKindsAndDiscoveredEffectsShouldRoundTripThroughClientEffectJsonConverter()
    {
        const string unknownJson = /*lang=json,strict*/ """{"kind":"custom.future-effect","step":4,"label":"ok"}""";
        ClientEffect? unknown = JsonSerializer.Deserialize<ClientEffect>(unknownJson, WebOptions);
        RawClientEffect raw = Assert.IsType<RawClientEffect>(unknown);

        Assert.Equal("custom.future-effect", raw.Kind);
        Assert.Equal(4, raw.Data.GetProperty("step").GetInt32());
        Assert.Equal("ok", raw.Data.GetProperty("label").GetString());

        using JsonDocument roundTripped = JsonDocument.Parse(JsonSerializer.Serialize<ClientEffect>(raw, WebOptions));
        Assert.Equal("custom.future-effect", roundTripped.RootElement.GetProperty("kind").GetString());
        Assert.Equal(4, roundTripped.RootElement.GetProperty("step").GetInt32());

        DiscoveredCustomEffect discovered = new("neon");
        var discoveredJson = JsonSerializer.Serialize<ClientEffect>(discovered, WebOptions);
        DiscoveredCustomEffect deserialized = Assert.IsType<DiscoveredCustomEffect>(JsonSerializer.Deserialize<ClientEffect>(discoveredJson, WebOptions));
        Assert.Equal("neon", deserialized.Accent);

        ClientEffectJsonConverter.Register(DiscoveredCustomEffect.EffectKind, typeof(DiscoveredCustomEffect));
        _ = Assert.Throws<InvalidOperationException>(() => ClientEffectJsonConverter.Register(ClientEffectKinds.Navigate, typeof(DiscoveredCustomEffect)));
        _ = Assert.Throws<InvalidOperationException>(() => ClientEffectJsonConverter.Register(DiscoveredCustomEffect.EffectKind, typeof(OtherUnannotatedEffect)));
    }

    internal sealed class OtherUnannotatedEffect : ClientEffect
    {
        public override string Kind => DiscoveredCustomEffect.EffectKind;
    }

    [UIClientEffect(EffectKind)]
    internal sealed class DiscoveredCustomEffect(string accent) : ClientEffect
    {
        public const string EffectKind = "acme.discovered-effect";

        public override string Kind => EffectKind;

        public string Accent { get; } = accent;
    }

    private sealed class CompiledScrollToEffectProbe : IUIReferenceResolver
    {
        public ClientEffect Resolve()
            => new ScrollToEffect("field").Resolve(this);

        public UIComponentId ResolveComponentId(string componentId)
            => new(7);
    }
}
