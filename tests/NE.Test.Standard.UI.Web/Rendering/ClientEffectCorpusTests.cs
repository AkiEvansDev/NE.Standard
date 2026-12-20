using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using NE.Colors;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Effects;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Abstractions.Navigation;
using NE.Standard.UI.Abstractions.Styling.Theme;
using NE.Standard.UI.Primitives.Localization;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Shell.Transport;
using NE.Standard.UI.Web.Abstractions.Rendering;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// The server half of the effect payload check: every built-in effect, each field it can carry set, as the wire writes it, is
/// <c>Client/tests/effect-corpus.json</c>; <c>Client/tests/effect-corpus.test.ts</c> runs each through the page's effect registry
/// and its types and fails on a field the page reads that the payload does not carry.
/// </summary>
/// <remarks>A changed effect rewrites the corpus with <c>NE_WRITE_CORPUS=1</c>; the client test then says what the page has to follow.</remarks>
public sealed class ClientEffectCorpusTests
{
    private static readonly Dictionary<string, object?> Parameters = new(StringComparer.Ordinal) { ["tab"] = "files", ["page"] = 2 };

    [Fact]
    public void TheCorpusShouldBeWhatTheServerWrites()
    {
        var written = Write();
        var path = RepositoryPaths.SharedFile("effect-corpus.json");

        if (Environment.GetEnvironmentVariable("NE_WRITE_CORPUS") == "1")
            File.WriteAllText(path, written);

        Assert.True(File.Exists(path) && File.ReadAllText(path).ReplaceLineEndings("\n") == written,
            "effect-corpus.json is not what the server writes for its effects: an effect's shape changed. Run this test with NE_WRITE_CORPUS=1 to write it again, then make the page follow what Client/tests/effect-corpus.test.ts reports.");
    }

    [Fact]
    public void TheCorpusShouldCoverEveryBuiltInKind()
    {
        HashSet<string> covered = [.. Cases().Select(static entry => entry.Effect.Kind)];
        string[] missing = [.. typeof(ClientEffectKinds).GetFields().Select(static field => (string)field.GetRawConstantValue()!).Where(kind => !covered.Contains(kind))];

        Assert.True(missing.Length == 0, $"These effect kinds have no case in the corpus: [{string.Join(", ", missing)}].");
    }

    [Fact]
    public void ANotificationShouldCarryItsToneAndASystemOneItsAddressTitle()
    {
        JsonObject notification = Serialize(Cases().First(static entry => entry.Effect is ShowNotificationEffect).Effect);
        JsonObject system = Serialize(Cases().First(static entry => entry.Effect is ShowSystemNotificationEffect).Effect);

        Assert.True(notification.ContainsKey("tone"));
        Assert.False(notification.ContainsKey("severity"));
        Assert.True(system.ContainsKey("addressTitle"));
    }

    private static string Write()
    {
        JsonArray cases = [];

        foreach ((var name, ClientEffect effect) in Cases())
            cases.Add(new JsonObject { ["name"] = name, ["effect"] = Serialize(effect) });

        JsonObject corpus = new()
        {
            ["comment"] = "Every built-in client effect as the server writes it, each field set; written by ClientEffectCorpusTests (C#), read by Client/tests/effect-corpus.test.ts (node).",
            ["cases"] = cases
        };

        return corpus.ToJsonString(new JsonSerializerOptions { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }).ReplaceLineEndings("\n") + "\n";
    }

    private static JsonObject Serialize(ClientEffect effect)
        => JsonSerializer.SerializeToNode(effect, WebWireJson.Options)!.AsObject();

    // Resolved as the runtime resolves an effect before it is sent: a target to its address, an action to its offer.
    private static IEnumerable<(string Name, ClientEffect Effect)> Cases()
    {
        Resolver resolver = new();
        UIThemeColors colors = UIThemeColors.Create(new ColorVariant(ColorName.Flare), new ColorVariant(ColorName.Photon));
        UINotificationAction action = new(UIPhrase.Text("Undo"), "Undo");

        (string, ClientEffect)[] cases =
        [
            ("a navigation", new NavigateEffect(new UINavigationRequest { Route = "/notes", Parameters = Parameters })),
            ("a navigation back", new NavigateBackEffect("/notes")),
            ("a focus", new FocusEffect("field")),
            ("a scroll into view", new ScrollToEffect("field", ScrollToBehavior.Smooth, ScrollToBlock.Center)),
            ("a scroll to an item", new ScrollToItemEffect("feed", "m5") { Block = ScrollToBlock.Center, Behavior = ScrollToBehavior.Smooth }),
            ("a dialog opened", new OpenDialogEffect("details", UISurfaceLoadingMode.Fresh)),
            ("a dialog opened from a source value", OpenDialogEffect.FromValue("tabs", new Dictionary<string, string>(StringComparer.Ordinal) { ["persona"] = "details" }, UISurfaceLoadingMode.Fresh)),
            ("a dialog closed by the viewer", new CloseDialogEffect("details") { RaisesClose = true }),
            ("a notification", new ShowNotificationEffect(UIPhrase.Text("Saved."), UIColorStyle.Warning) { Action = action, Duration = TimeSpan.FromSeconds(8) }),
            ("an announcement", new AnnounceEffect("Saved.", AnnouncePoliteness.Assertive)),
            ("a download", new DownloadFileEffect("/files/report.pdf", "report.pdf")),
            ("a scroll", new ScrollEffect("feed", ScrollPosition.Offset) { Axis = UIOrientation.Horizontal, Offset = 120, Behavior = ScrollToBehavior.Auto }),
            ("a theme", new SetThemeEffect(UIThemeMode.Dark) { Stored = true }),
            ("the reader's colours", new SetThemeColorsEffect(colors)),
            ("the reader's colours a session holds", new UIStoredThemeColorsWireEffect(colors, ":root{--ui-primary:#000}")),
            ("a language", new SetLanguageEffect("ru")),
            ("a language a session holds", new UIStoredLanguageWireEffect("ru", "/_ui/words/ru")),
            ("an item renamed", new RenameItemEffect("files", "readme")),
            ("a literal copied", CopyToClipboardEffect.Literal("copied").WithNotification(UIPhrase.Text("Copied."), UIColorStyle.Success)),
            ("a value copied", CopyToClipboardEffect.ValueOf("field")),
            ("a literal inserted", InsertTextEffect.Literal("composer", "hello")),
            ("a row's key inserted", InsertTextEffect.CurrentItemKey("composer")),
            ("a row's value inserted", InsertTextEffect.CurrentItemValue("composer")),
            ("a form discarded", new DiscardFormEffect("editor")),
            ("a picker opened", new OpenPickerEffect("attachments")),
            ("a field expanded", new ExpandFieldEffect("prompt")),
            ("a leave asked about", new ConfirmLeaveEffect("/target")),
            ("an address replaced", new ReplaceAddressEffect(Parameters)),
            ("an address pushed", new PushAddressEffect(Parameters)),
            ("a notification permission asked", new RequestNotificationPermissionEffect().WithDeniedNotification(UIPhrase.Text("Notifications are blocked."), UIColorStyle.Warning)),
            ("a system notification", new ShowSystemNotificationEffect(UIPhrase.Text("New reply"), UIPhrase.Text("From Ann"))
            {
                Tag = "chat:42",
                Icon = "/icon.png",
                Address = "/threads/7",
                AddressTitle = UIPhrase.Text("Open thread"),
                Silent = true,
                RequireInteraction = true,
                Action = action,
                When = UINotificationWhen.Always,
                Fallback = UINotificationFallback.None
            }),
            ("pictures given", new ShowImageEffect([new UILightboxImage("/images/a.jpg", UIPhrase.Text("A")) { AltText = UIPhrase.Text("The first") }, new UILightboxImage("/images/b.jpg", UIPhrase.Text("B")) { AltText = UIPhrase.Text("The second") }], 1)),
            ("pictures among rows", ShowImageEffect.AmongRows("photo")),
            ("a development report", new DevelopmentReportEffect("A command's effect named nothing."))
        ];

        return cases.Select(entry => (entry.Item1, entry.Item2.Resolve(resolver)));
    }

    private sealed class Resolver : IUIReferenceResolver
    {
        public UIComponentId ResolveComponentId(string componentId)
            => new(7);

        public UIComponentAddress ResolveComponent(UIComponentReference reference)
            => new(new UIComponentId(7), ["row-1"]);

        public string OfferCommand(string command, object? argument)
            => "offer-1";
    }
}
