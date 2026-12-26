using System.Linq;
using System.Threading.Tasks;
using DemoApp;
using DemoApp.Controllers.Screens;
using NE.Standard.UI.Abstractions.Effects;
using NE.Standard.UI.Client;
using NE.Standard.UI.Testing;
using Xunit;

namespace NE.Test.DemoApp.Screens;

/// <summary>
/// The chat: a message's Delete acts at once and offers the way back for as long as its toast stands; its Copy and the composer's quick
/// replies run on the page with no round trip.
/// </summary>
public sealed class ChatScreenTests
{
    [Fact]
    public async Task DeleteRemovesTheMessageAndUndoPutsItBack()
    {
        await using UITestApp app = UITestApp.Create<DemoAppStartup>();
        UITestPage chat = await app.OpenAsync("/screens/chat", cancellationToken: TestContext.Current.CancellationToken);
        UIClientComponent conversation = chat.Component(ChatController.ConversationId);
        UIClientRow last = conversation.Rows[^1];

        UIClientCommandResult delete = await last.ContextMenu.Row("delete").ClickAsync(TestContext.Current.CancellationToken);
        ShowNotificationEffect toast = Assert.Single(delete.Effects.OfType<ShowNotificationEffect>());

        Assert.DoesNotContain(conversation.Rows, row => row.Key == last.Key);
        Assert.Equal("Message deleted.", chat.Words(toast.Message));
        Assert.Equal("Undo", chat.Words(toast.Action?.Title));

        UIClientCommandResult undo = await chat.PressNotificationActionAsync(toast, TestContext.Current.CancellationToken);

        Assert.True(undo.Succeeded);
        Assert.Equal(last.Key, conversation.Rows[^1].Key);
    }

    [Fact]
    public async Task TheToastSpeaksTheReadersLanguage()
    {
        await using UITestApp app = UITestApp.Create<DemoAppStartup>();
        UITestPage chat = await app.OpenAsync("/screens/chat", session => session.InLanguage("ru"), TestContext.Current.CancellationToken);
        UIClientRow last = chat.Component(ChatController.ConversationId).Rows[^1];

        UIClientCommandResult delete = await last.ContextMenu.Row("delete").ClickAsync(TestContext.Current.CancellationToken);
        ShowNotificationEffect toast = Assert.Single(delete.Effects.OfType<ShowNotificationEffect>());

        Assert.Equal("Вернуть", chat.Words(toast.Action?.Title));
    }

    [Fact]
    public async Task CopyTakesTheMessagesWordsOnThePage()
    {
        await using UITestApp app = UITestApp.Create<DemoAppStartup>();
        UITestPage chat = await app.OpenAsync("/screens/chat", session => session.InLanguage("ru"), TestContext.Current.CancellationToken);
        UIClientRow last = chat.Component(ChatController.ConversationId).Rows[^1];

        UIClientCommandResult copy = await last.ContextMenu.Row(DemoChatMessage.CopyAction).ClickAsync(TestContext.Current.CancellationToken);

        Assert.False(copy.Sent);
        CopyToClipboardEffect copied = Assert.IsType<CopyToClipboardEffect>(Assert.Single(copy.Effects));
        Assert.Equal("Скопировано.", chat.Words(copied.Message));
    }

    [Fact]
    public async Task AQuickReplyIsInsertedOnThePage()
    {
        await using UITestApp app = UITestApp.Create<DemoAppStartup>();
        UITestPage chat = await app.OpenAsync("/screens/chat", cancellationToken: TestContext.Current.CancellationToken);

        UIClientCommandResult reply = await chat.ComponentNamed("Quick replies").Menu.Row("on-it").ClickAsync(TestContext.Current.CancellationToken);

        Assert.False(reply.Sent);
        Assert.Equal(ClientEffectKinds.InsertText, Assert.Single(reply.Effects).Kind);
    }

    [Fact]
    public async Task EditLoadsMessageIntoComposerAndSendUpdatesItInPlace()
    {
        await using UITestApp app = UITestApp.Create<DemoAppStartup>();
        UITestPage chat = await app.OpenAsync("/screens/chat", cancellationToken: TestContext.Current.CancellationToken);
        UIClientComponent conversation = chat.Component(ChatController.ConversationId);
        UIClientRow last = conversation.Rows[^1];
        var countBefore = conversation.Rows.Count;

        _ = await last.ContextMenu.Row("edit").ClickAsync(TestContext.Current.CancellationToken);

        ChatController controller = chat.Controller<ChatController>();
        Assert.Equal("Editing", controller.ReplyAuthor);

        _ = await chat.Component(ChatController.ComposerId).SetValueAsync("Updated Friday deploy slot.", TestContext.Current.CancellationToken);
        _ = await chat.ComponentNamed("Send").ClickAsync(TestContext.Current.CancellationToken);

        Assert.Equal(countBefore, conversation.Rows.Count);
        Assert.Equal("Updated Friday deploy slot.", conversation.Rows[^1].ItemAs<DemoChatMessage>().Text);
    }

    [Fact]
    public async Task AddedFolderFiltersChatListByCategory()
    {
        await using UITestApp app = UITestApp.Create<DemoAppStartup>();
        UITestPage chat = await app.OpenAsync("/screens/chat", cancellationToken: TestContext.Current.CancellationToken);

        _ = await chat.ComponentNamed("Add a folder").ClickAsync(TestContext.Current.CancellationToken);
        _ = await chat.Component("chat-rail").Row("folder-1").ClickAsync(TestContext.Current.CancellationToken);

        UIClientComponent list = chat.ComponentBoundTo(nameof(ChatController.Chats));
        Assert.NotEmpty(list.Rows);
        Assert.All(list.Rows, static row => Assert.Equal("Ops", row.ItemAs<DemoChatItem>().Folder));
    }
}
