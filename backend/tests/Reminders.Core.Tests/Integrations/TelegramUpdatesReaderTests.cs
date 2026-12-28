using NSubstitute;
using Reminders.Core.Integrations;
using Reminders.Core.Integrations.Telegram;
using Reminders.Core.Utils;
using Telegram.Bot;
using Telegram.Bot.Requests;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;

namespace Reminders.Core.Tests.Integrations;

public class TelegramUpdatesReaderTests
{
    private readonly ITelegramBotClient botClient = Substitute.For<ITelegramBotClient>();
    private readonly TelegramUpdatesReader reader;

    public TelegramUpdatesReaderTests()
    {
        reader = new TelegramUpdatesReader(botClient);
    }

    [Fact]
    public async Task RequestsMessagesFromOffsetAndParsesGroupStartWithoutLookingUpBotName()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        SetUpUpdates(CreateUpdate(100, ChatType.Group, "/start binding-code"));

        var updates = await reader.ReadAsync(100, cancellationToken);

        var update = Assert.Single(updates);
        Assert.Equal(100L, update.Id);
        Assert.Equal(new ChannelBindingRequest(
            ChannelType.Telegram, "-1001234567890", "Тестовый чат", "binding-code"), update.Binding);
        await botClient.Received(1).SendRequest(Arg.Is<GetUpdatesRequest>(request =>
            request.Offset == 100 && request.Timeout == 20 &&
            request.AllowedUpdates != null && request.AllowedUpdates.SequenceEqual(new[] { UpdateType.Message })),
            cancellationToken);
        await botClient.DidNotReceive().SendRequest(Arg.Any<GetMeRequest>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ChecksAddressedCommandsAgainstOneBotNamePerBatch()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        SetUpUpdates(
            CreateUpdate(101, ChatType.Supergroup, "/start@other_bot other-code"),
            CreateUpdate(102, ChatType.Supergroup, "/start@NAPOMNI_BOT valid-code")
        );
        botClient.SendRequest(Arg.Any<GetMeRequest>(), Arg.Any<CancellationToken>())
            .Returns(new User { Id = 42, IsBot = true, FirstName = "naPomni", Username = "naPomni_bot" });

        var updates = await reader.ReadAsync(null, cancellationToken);

        var binding = new ChannelBindingRequest(
            ChannelType.Telegram, "-1001234567890", "Тестовый чат", "valid-code");
        Assert.Equal(new[] { new ChannelUpdate(101, null), new ChannelUpdate(102, binding) }, updates);
        await botClient.Received(1).SendRequest(
            Arg.Is<GetUpdatesRequest>(request => request.Offset == null), cancellationToken);
        await botClient.Received(1).SendRequest(Arg.Any<GetMeRequest>(), cancellationToken);
    }

    [Theory]
    [InlineData(ChatType.Private, "/start code")]
    [InlineData(ChatType.Group, null)]
    [InlineData(ChatType.Group, "Обычное сообщение")]
    [InlineData(ChatType.Group, "/help code")]
    [InlineData(ChatType.Group, "/start")]
    [InlineData(ChatType.Group, "/start code extra")]
    [InlineData(ChatType.Group, "/start@ code")]
    public async Task KeepsUpdateIdWithoutBindingForUnrelatedOrInvalidMessages(ChatType type, string? text)
    {
        SetUpUpdates(CreateUpdate(103, type, text));

        var updates = await reader.ReadAsync(null, TestContext.Current.CancellationToken);

        Assert.Equal(new ChannelUpdate(103, null), Assert.Single(updates));
        await botClient.DidNotReceive().SendRequest(Arg.Any<GetMeRequest>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Accepts64CharacterCodeAndRejectsLongerCode()
    {
        var code = new string('a', 64);
        SetUpUpdates(
            CreateUpdate(104, ChatType.Group, $"/start {code}", title: null),
            CreateUpdate(105, ChatType.Group, $"/start {code}b")
        );

        var updates = await reader.ReadAsync(null, TestContext.Current.CancellationToken);

        var binding = new ChannelBindingRequest(
            ChannelType.Telegram, "-1001234567890", "-1001234567890", code);
        Assert.Equal(new[] { new ChannelUpdate(104, binding), new ChannelUpdate(105, null) }, updates);
    }

    [Fact]
    public async Task RejectsOffsetOutsideTelegramIntegerRangeBeforeSendingRequest()
    {
        const long offset = (long)int.MaxValue + 1;

        await Assert.ThrowsAsync<OverflowException>(
            () => reader.ReadAsync(offset, TestContext.Current.CancellationToken));

        await botClient.DidNotReceive().SendRequest(Arg.Any<GetUpdatesRequest>(), Arg.Any<CancellationToken>());
    }

    private void SetUpUpdates(params Update[] updates)
    {
        botClient.SendRequest(Arg.Any<GetUpdatesRequest>(), Arg.Any<CancellationToken>()).Returns(updates);
    }

    private static Update CreateUpdate(int id, ChatType type, string? text, string? title = "Тестовый чат")
    {
        return new Update
        {
            Id = id,
            Message = new Message
            {
                Chat = new Chat { Id = -1001234567890, Type = type, Title = title },
                Text = text
            }
        };
    }
}
