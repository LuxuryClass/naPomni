using NSubstitute;
using Reminders.Core.Integrations;
using Reminders.Core.Integrations.Telegram;
using Telegram.Bot;
using Telegram.Bot.Requests;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;

namespace Reminders.Core.Tests.Integrations;

public class TelegramSenderTests
{
    [Fact]
    public async Task SendsLocalTimeAndClickableLinkAfterEmoji()
    {
        var uri = new Uri("https://napomni.example.test/teams/123/reminders");
        var message = new ChannelMessage(
            "Встреча 🚀", new DateTimeOffset(2026, 12, 6, 14, 30, 0, TimeSpan.FromHours(5)), uri);

        var request = await SendAsync(message);

        Assert.Equal("🔔 Напоминание: Встреча 🚀\n\n🕒 Время: 06.12.2026 14:30\n\n🔗 Открыть в naPomni", request.Text);
        Assert.NotNull(request.Entities);
        var link = Assert.Single(request.Entities);
        Assert.Equal(MessageEntityType.TextLink, link.Type);
        Assert.Equal(uri.AbsoluteUri, link.Url);
        Assert.Equal("Открыть в naPomni", request.Text.Substring(link.Offset, link.Length));
    }

    [Theory]
    [InlineData(false, "06.12.2026 09:30")]
    [InlineData(true, "06.12.2026 09:30 +00:00")]
    public async Task ShowsUtcOffsetOnlyForFallbackTime(bool isFallbackTime, string expectedTime)
    {
        var message = new ChannelMessage(
            "Встреча", new DateTimeOffset(2026, 12, 6, 9, 30, 0, TimeSpan.Zero), isFallbackTime: isFallbackTime);

        var request = await SendAsync(message);

        Assert.Equal($"🔔 Напоминание: Встреча\n\n🕒 Время: {expectedTime}", request.Text);
        Assert.Null(request.Entities);
    }

    private static async Task<SendMessageRequest> SendAsync(ChannelMessage message)
    {
        var token = TestContext.Current.CancellationToken;
        var client = Substitute.For<ITelegramBotClient>();
        var requests = new List<SendMessageRequest>();
        client.SendRequest(Arg.Do<SendMessageRequest>(requests.Add), token).Returns(new Message());

        var result = await new TelegramSender(client).SendAsync("-123", message, token);

        Assert.Equal(SendStatus.Succeeded, result.Status);
        return Assert.Single(requests);
    }
}
