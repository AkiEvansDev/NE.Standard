using System;
using System.Text.Json;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Binding.Properties;
using NE.Standard.UI.Abstractions.Effects;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Abstractions.Items;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Primitives.Localization;
using NE.Standard.UI.Runtime;
using NE.Standard.UI.Shell.Updates.Server;
using Xunit;

namespace NE.Test.Standard.UI.Localization;

/// <summary>
/// A text property takes a string or a phrase: a string is the author's text, and standing as the property's whole value it travels
/// as the plain string it did before, while a key with its arguments travels as a phrase; as an argument an author's text stays one.
/// </summary>
public sealed class UIPhraseValueTests
{
    private static readonly JsonSerializerOptions WebOptions = new(JsonSerializerDefaults.Web);
    private static readonly DateTimeOffset Sent = new(2026, 9, 30, 14, 5, 0, TimeSpan.Zero);

    [Fact]
    public void AStringShouldBeTheAuthorsTextAndNullShouldStayNull()
    {
        MenuItem item = new() { Id = "anna", Title = "Anna", Description = UIPhrase.Of("chat.sent", ("at", Sent)) };
        string? none = null;
        UIPhrase? converted = none;

        Assert.Equal(UIPhrase.Text("Anna"), item.Title);
        Assert.True(item.Title.IsText);
        Assert.False(item.Description.IsText);
        Assert.Null(converted);
        Assert.True(item.Title == "Anna");
        Assert.Equal("Anna", item.Title.ToString());
    }

    /// <summary>The one rule every place requiring words reads: a key says something, an author's text unless blank, none nothing.</summary>
    [Fact]
    public void WordsAreAKeyOrAnAuthorsTextThatIsNotBlank()
    {
        Assert.True(UIPhrase.HasWords(UIPhrase.Of("chat.sent")));
        Assert.True(UIPhrase.HasWords("Anna"));
        Assert.False(UIPhrase.HasWords(""));
        Assert.False(UIPhrase.HasWords("  "));
        Assert.False(UIPhrase.HasWords(null));
        Assert.False(new UITableColumn("name", " ", UIGridUnit.Auto()).HasCaption);
        Assert.True(new UITableColumn("name", "Name", UIGridUnit.Auto()).HasCaption);
        _ = Assert.Throws<ArgumentException>(() => new UINotificationAction(" ", "Undo"));
    }

    [Fact]
    public void AnEmptyStringShouldBeAnEmptyText()
    {
        BadgeItem badge = new() { BadgeTitle = string.Empty };

        Assert.Equal(string.Empty, badge.BadgeTitle.Key);
        Assert.True(badge.BadgeTitle.IsText);
    }

    [Fact]
    public void AnItemsTextShouldTravelAsAStringAndItsKeyAsAPhrase()
    {
        MenuItem item = new() { Id = "anna", Title = "Anna", Description = UIPhrase.Of("chat.sent", ("at", Sent)) };

        using JsonDocument document = JsonDocument.Parse(JsonSerializer.Serialize(item, WebOptions));

        Assert.Equal("Anna", document.RootElement.GetProperty("title").GetString());
        Assert.Equal(/*lang=json,strict*/ """{"key":"chat.sent","args":{"at":{"moment":"2026-09-30T14:05:00.000Z"}}}""", document.RootElement.GetProperty("description").GetRawText());
        Assert.Equal(JsonValueKind.Null, document.RootElement.GetProperty("tooltip").ValueKind);
    }

    [Fact]
    public void AnItemShouldReadBackEqualAndAPropertyRefuseAnythingButAStringOrAPhrase()
    {
        MenuItem item = new() { Id = "anna", Title = "Anna", Description = UIPhrase.Of("chat.sent", ("count", 2L)) };

        MenuItem? read = JsonSerializer.Deserialize<MenuItem>(JsonSerializer.Serialize(item, WebOptions), WebOptions);

        Assert.Equal(item.Title, read!.Title);
        Assert.Equal(item.Description, read.Description);
        _ = Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<MenuItem>(/*lang=json,strict*/ """{"title":12}""", WebOptions));
        _ = Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<MenuItem>(/*lang=json,strict*/ """{"title":{"args":{}}}""", WebOptions));
    }

    [Fact]
    public void ARefusalsTextShouldTravelAsAPlainStringAndItsPhraseAsAPhrase()
    {
        UIPropertyAddress address = new(new UIComponentId(1), new UIProperty("Value"));

        Assert.Contains("\"message\":\"ui.value.format\"", JsonSerializer.Serialize(new ServerValidationUIUpdate { Address = address, Message = "ui.value.format" }, WebOptions), StringComparison.Ordinal);
        Assert.Contains("\"message\":{\"key\":\"app.digits\"}", JsonSerializer.Serialize(new ServerValidationUIUpdate { Address = address, Message = UIPhrase.Of("app.digits") }, WebOptions), StringComparison.Ordinal);
    }

    [Fact]
    public void AnAuthorsTextShouldStayOneAsAnArgument()
    {
        UIPhrase phrase = UIPhrase.Of("ui.select.remove", ("label", (UIPhrase)"Monday"));

        Assert.Contains(/*lang=json,strict*/ """{"label":{"text":"Monday"}}""", JsonSerializer.Serialize(phrase, WebOptions), StringComparison.Ordinal);
        Assert.Equal(UIPhrase.Text("Monday"), JsonSerializer.Deserialize<UIPhrase>("\"Monday\"", WebOptions));
    }

    [Fact]
    public void AnAuthorsTextShouldReachThePageAsItsPlainStringAndAKeyAsAPhrase()
    {
        UIPhrase key = UIPhrase.Of("chat.sent");

        Assert.Equal("Anna", UIBoundValueConverter.Convert(UIPhrase.Text("Anna"), typeof(UIPhrase)));
        Assert.Same(key, UIBoundValueConverter.Convert(key, typeof(UIPhrase)));
        Assert.Equal("Anna", UIBoundValueConverter.Convert("Anna", typeof(UIPhrase)));
        Assert.Equal("Anna", UIPhrase.AsValue(UIPhrase.Text("Anna")));
        Assert.Same(key, UIPhrase.AsValue(key));
    }

    [Fact]
    public void AStringWrittenBackShouldBecomeTheAuthorsTextAndAPhraseReadAsAStringItsTextOrKey()
    {
        Assert.True(RecursiveValueCoercion.TryCoerce("Renamed", typeof(UIPhrase), out var renamed));
        Assert.Equal(UIPhrase.Text("Renamed"), renamed);
        Assert.True(RecursiveValueCoercion.TryCoerce(UIPhrase.Of("chat.sent"), typeof(string), out var key));
        Assert.Equal("chat.sent", key);
    }
}
