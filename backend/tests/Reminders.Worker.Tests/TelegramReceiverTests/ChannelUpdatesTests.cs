using Microsoft.EntityFrameworkCore;
using Npgsql;
using NSubstitute;
using Reminders.Core.Integrations;
using Reminders.Core.Models;
using Reminders.Core.Utils;
using Reminders.Worker.Tests.Infrastructure;

namespace Reminders.Worker.Tests.TelegramReceiverTests;

public class ChannelUpdatesTests : IClassFixture<PostgresFixture>
{
    private readonly PostgresFixture fixture;
    private readonly TelegramReceiverScenario scenario;

    public ChannelUpdatesTests(PostgresFixture fixture)
    {
        this.fixture = fixture;
        scenario = new TelegramReceiverScenario(fixture);
    }

    [Fact]
    public async Task FirstUpdateCreatesBotStateAndBindsChatToTeam()
    {
        var token = TestContext.Current.CancellationToken;
        await scenario.SeedAsync(token, null, null, scenario.Request);
        scenario.ReturnUpdates(null, new ChannelUpdate(100, scenario.Request));

        await scenario.ReceiveAsync(token);

        await scenario.AssertBindingAsync(scenario.Request, scenario.UtcNow, token);
        await scenario.AssertStateAsync(101, scenario.UtcNow, token);
    }

    [Fact]
    public async Task ReplayedUpdateKeepsOriginalBindingAndProcessingTime()
    {
        var token = TestContext.Current.CancellationToken;
        var firstReadAt = scenario.UtcNow;
        await scenario.SeedAsync(token, 100, firstReadAt.AddMinutes(-1), scenario.Request);
        var update = new ChannelUpdate(100, scenario.Request);
        scenario.ReturnUpdates(100, update);
        await scenario.ReceiveAsync(token);

        scenario.Clock.Advance(TimeSpan.FromMinutes(5));
        scenario.ReturnUpdates(101, update);
        await scenario.ReceiveAsync(token);

        await scenario.Reader.Received(1).ReadAsync(101, Arg.Any<CancellationToken>());
        await scenario.AssertBindingAsync(scenario.Request, firstReadAt, token);
        await scenario.AssertStateAsync(101, firstReadAt, token);
    }

    [Fact]
    public async Task InvalidCodeAdvancesOffsetWithoutBindingChatOrUsingValidCode()
    {
        var token = TestContext.Current.CancellationToken;
        await scenario.SeedAsync(token, 100, scenario.UtcNow.AddMinutes(-1), scenario.Request);
        var invalidRequest = scenario.Request with { Code = "unknown-code" };
        scenario.ReturnUpdates(100, new ChannelUpdate(100, invalidRequest));

        await scenario.ReceiveAsync(token);

        await scenario.AssertBindingAsync(scenario.Request, null, token);
        await scenario.AssertStateAsync(101, scenario.UtcNow, token);
    }

    [Fact]
    public async Task FailedCommitRollsBackBindingAndBotStateAndAllowsRetry()
    {
        var token = TestContext.Current.CancellationToken;
        var lastUpdateAt = scenario.UtcNow.AddMinutes(-1);
        await scenario.SeedAsync(token, 101, lastUpdateAt, scenario.Request);
        scenario.ReturnUpdates(101, new ChannelUpdate(101, scenario.Request));

        await RejectCommitAtOffset102Async(token);

        await scenario.AssertBindingAsync(scenario.Request, null, token);
        await scenario.AssertStateAsync(101, lastUpdateAt, token);

        await scenario.ReceiveAsync(token);

        await scenario.Reader.Received(2).ReadAsync(101, Arg.Any<CancellationToken>());
        await scenario.AssertBindingAsync(scenario.Request, scenario.UtcNow, token);
        await scenario.AssertStateAsync(102, scenario.UtcNow, token);
    }

    [Fact]
    public async Task FailedSecondUpdateKeepsFirstCommitAndResumesFromFailedUpdate()
    {
        var token = TestContext.Current.CancellationToken;
        var first = scenario.Request;
        var second = first with { Address = "-202", Code = "second-code" };
        var third = first with { Address = "-303", Code = "third-code" };
        var firstReadAt = scenario.UtcNow;
        await scenario.SeedAsync(token, 100, firstReadAt.AddMinutes(-1), first, second, third);
        var secondUpdate = new ChannelUpdate(101, second);
        var thirdUpdate = new ChannelUpdate(102, third);
        scenario.ReturnUpdates(100, new ChannelUpdate(100, first), secondUpdate, thirdUpdate);

        await RejectCommitAtOffset102Async(token);

        await scenario.AssertStateAsync(101, firstReadAt, token);
        await scenario.AssertBindingAsync(first, firstReadAt, token);
        await scenario.AssertBindingAsync(second, null, token);
        await scenario.AssertBindingAsync(third, null, token);

        scenario.Clock.Advance(TimeSpan.FromMinutes(1));
        scenario.ReturnUpdates(101, secondUpdate, thirdUpdate);
        await scenario.ReceiveAsync(token);

        await scenario.Reader.Received(1).ReadAsync(101, Arg.Any<CancellationToken>());
        await scenario.AssertStateAsync(103, scenario.UtcNow, token);
        await scenario.AssertBindingAsync(first, firstReadAt, token);
        await scenario.AssertBindingAsync(second, scenario.UtcNow, token);
        await scenario.AssertBindingAsync(third, scenario.UtcNow, token);
    }

    [Fact]
    public async Task ExpiredOffsetAllowsLowerIdAndNextReaderUsesNewSequence()
    {
        var token = TestContext.Current.CancellationToken;
        await scenario.SeedAsync(token, 950001, scenario.UtcNow.AddDays(-10), scenario.Request);
        scenario.ReturnUpdates(null, new ChannelUpdate(120000, scenario.Request));

        await scenario.ReceiveAsync(token);

        await scenario.Reader.Received(1).ReadAsync(null, Arg.Any<CancellationToken>());
        await scenario.AssertBindingAsync(scenario.Request, scenario.UtcNow, token);
        await scenario.AssertStateAsync(120001, scenario.UtcNow, token);

        scenario.ReturnUpdates(120001);
        await scenario.ReceiveAsync(token);
        await scenario.Reader.Received(1).ReadAsync(120001, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ReplacementRollsBackDetachmentAndRetriesTheSameUpdate()
    {
        var token = TestContext.Current.CancellationToken;
        var lastUpdateAt = scenario.UtcNow.AddMinutes(-1);
        await scenario.SeedAsync(token, 101, lastUpdateAt, scenario.Request);
        var previousId = await SeedCurrentTargetAsync(ChannelBindingKind.Replace, token);
        scenario.ReturnUpdates(101, new ChannelUpdate(101, scenario.Request));

        await RejectCommitAtOffset102Async(token);

        await scenario.AssertStateAsync(101, lastUpdateAt, token);
        await scenario.AssertBindingAsync(scenario.Request, null, token);
        await using (var afterFailure = fixture.CreateDbContext())
        {
            var previous = await afterFailure.ChannelTargets.SingleAsync(token);
            Assert.Equal(previousId, previous.Id);
            Assert.Null(previous.DetachedAt);
        }

        await scenario.ReceiveAsync(token);

        await scenario.AssertStateAsync(102, scenario.UtcNow, token);
        await scenario.AssertBindingAsync(scenario.Request, scenario.UtcNow, token);
        await using var db = fixture.CreateDbContext();
        var targets = await db.ChannelTargets.ToListAsync(token);
        Assert.Equal(2, targets.Count);
        Assert.Equal(scenario.UtcNow, targets.Single(target => target.Id == previousId).DetachedAt);
        Assert.Equal(scenario.Request.Address, targets.Single(target => target.DetachedAt == null).Address);
    }

    [Fact]
    public async Task ReconnectionRepairsExistingChatAndPreservesItsIdentity()
    {
        var token = TestContext.Current.CancellationToken;
        await scenario.SeedAsync(token, 101, scenario.UtcNow.AddMinutes(-1), scenario.Request);
        var targetId = await SeedCurrentTargetAsync(ChannelBindingKind.Reconnect, token);
        scenario.ReturnUpdates(101, new ChannelUpdate(101, scenario.Request));

        await scenario.ReceiveAsync(token);

        await scenario.AssertStateAsync(102, scenario.UtcNow, token);
        await using var db = fixture.CreateDbContext();
        var target = await db.ChannelTargets.SingleAsync(token);
        Assert.Equal(targetId, target.Id);
        Assert.Equal(scenario.Request.Title, target.Title);
        Assert.Equal(scenario.Request.ChatLink, target.ChatLink);
        Assert.Null(target.BrokenReason);
        Assert.Null(target.DetachedAt);
        Assert.Equal(scenario.UtcNow, (await db.ChannelBindings.SingleAsync(token)).UsedAt);
    }

    [Fact]
    public async Task FailedReconnectionCommitsReasonWithOffsetAndRejectsReuseOfCode()
    {
        var token = TestContext.Current.CancellationToken;
        var lastUpdateAt = scenario.UtcNow.AddMinutes(-1);
        await scenario.SeedAsync(token, 101, lastUpdateAt, scenario.Request);
        var targetId = await SeedCurrentTargetAsync(ChannelBindingKind.Reconnect, token);
        var wrongChat = scenario.Request with { Address = "-999" };
        scenario.ReturnUpdates(101, new ChannelUpdate(101, wrongChat));

        await RejectCommitAtOffset102Async(token);
        await scenario.AssertStateAsync(101, lastUpdateAt, token);
        await using (var afterRollback = fixture.CreateDbContext())
        {
            Assert.Null((await afterRollback.ChannelBindings.SingleAsync(token)).FailureReason);
        }

        await scenario.ReceiveAsync(token);
        await scenario.AssertStateAsync(102, scenario.UtcNow, token);
        string? reason;
        await using (var afterFailure = fixture.CreateDbContext())
        {
            var binding = await afterFailure.ChannelBindings.SingleAsync(token);
            Assert.Null(binding.UsedAt);
            reason = binding.FailureReason;
            Assert.Contains("исходный чат", reason);
        }

        // Даже из правильного чата нельзя повторно использовать код завершённой попытки.
        scenario.ReturnUpdates(102, new ChannelUpdate(102, scenario.Request));
        await scenario.ReceiveAsync(token);
        await scenario.AssertStateAsync(103, scenario.UtcNow, token);
        await using var db = fixture.CreateDbContext();
        var saved = await db.ChannelBindings.SingleAsync(token);
        Assert.Equal(reason, saved.FailureReason);
        Assert.Null(saved.UsedAt);
        var target = await db.ChannelTargets.SingleAsync(token);
        Assert.Equal(targetId, target.Id);
        Assert.NotNull(target.BrokenReason);
        Assert.Null(target.DetachedAt);
    }

    private async Task<Guid> SeedCurrentTargetAsync(ChannelBindingKind kind, CancellationToken token)
    {
        await using var db = fixture.CreateDbContext();
        var binding = await db.ChannelBindings.SingleAsync(token);
        var reconnect = kind == ChannelBindingKind.Reconnect;
        var target = new ChannelTarget
        {
            Id = Guid.NewGuid(),
            TeamId = binding.TeamId,
            Type = binding.Type,
            Title = "Старое название",
            Address = reconnect ? scenario.Request.Address : "-987",
            BrokenReason = reconnect ? "Бот удалён" : null,
            CreatedAt = scenario.UtcNow.AddHours(-1)
        };

        binding.Kind = kind;
        binding.TargetId = target.Id;
        db.ChannelTargets.Add(target);
        await db.SaveChangesAsync(token);
        return target.Id;
    }

    private async Task RejectCommitAtOffset102Async(CancellationToken cancellationToken)
    {
        await using var db = fixture.CreateDbContext();
        // Отложенный триггер срабатывает на COMMIT, когда все команды EF уже выполнены.
        await db.Database.ExecuteSqlRawAsync(
            """
            CREATE FUNCTION reject_test_offset() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN
                RAISE EXCEPTION 'Rejected test offset 102';
            END;
            $$;

            CREATE CONSTRAINT TRIGGER reject_test_offset
            AFTER INSERT OR UPDATE ON telegram_bot_state
            DEFERRABLE INITIALLY DEFERRED
            FOR EACH ROW WHEN (NEW.updates_offset = 102)
            EXECUTE FUNCTION reject_test_offset();
            """, cancellationToken);

        try
        {
            var error = await Record.ExceptionAsync(() => scenario.ReceiveAsync(cancellationToken));
            var postgresError = Assert.IsType<PostgresException>(error?.GetBaseException());
            Assert.Equal("Rejected test offset 102", postgresError.MessageText);
        }
        finally
        {
            using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            await db.Database.ExecuteSqlRawAsync(
                """
                DROP TRIGGER reject_test_offset ON telegram_bot_state;
                DROP FUNCTION reject_test_offset();
                """, cleanup.Token);
        }
    }
}
