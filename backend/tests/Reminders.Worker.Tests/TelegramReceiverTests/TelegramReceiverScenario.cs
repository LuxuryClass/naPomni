using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Time.Testing;
using Npgsql;
using NSubstitute;
using Reminders.Core;
using Reminders.Core.Database;
using Reminders.Core.Integrations;
using Reminders.Core.Models;
using Reminders.Core.Services.Background;
using Reminders.Core.Utils;
using Reminders.Worker.Tests.Infrastructure;
using ChannelBinding = Reminders.Core.Models.ChannelBinding;

namespace Reminders.Worker.Tests.TelegramReceiverTests;

internal sealed class TelegramReceiverScenario
{
    private readonly PostgresFixture fixture;

    public TelegramReceiverScenario(PostgresFixture fixture)
    {
        this.fixture = fixture;
    }

    public FakeTimeProvider Clock { get; } = new(new DateTimeOffset(2026, 1, 15, 10, 0, 0, TimeSpan.Zero));
    public DateTime UtcNow => Clock.GetUtcNow().UtcDateTime;
    public ChannelBindingRequest Request { get; } = new(
        ChannelType.Telegram, "-123456789", "Тестовый чат", "binding-code", "https://t.me/test_chat"
    );
    public IChannelUpdatesReader Reader { get; } = Substitute.For<IChannelUpdatesReader>();

    public HostApplicationBuilder CreateBuilder()
    {
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            DisableDefaults = true
        });
        builder.Configuration["databaseUrl"] = fixture.ConnectionString;
        builder.Services.AddSingleton<TimeProvider>(Clock);
        builder.Services.AddSingleton(Reader);
        builder.Services.AddCore(builder.Configuration);
        return builder;
    }

    public async Task SeedAsync(
        CancellationToken cancellationToken,
        long? offset,
        DateTime? lastUpdateAt,
        params ChannelBindingRequest[] requests)
    {
        await using var db = fixture.CreateDbContext();

        // Тесты одного класса используют общий контейнер и одну запись состояния бота.
        await db.TelegramBotStates.ExecuteDeleteAsync(cancellationToken);
        await db.Teams.ExecuteDeleteAsync(cancellationToken);

        if (offset is not null || lastUpdateAt is not null)
        {
            db.TelegramBotStates.Add(new TelegramBotState
            {
                Id = 1,
                UpdatesOffset = offset,
                LastUpdateAt = lastUpdateAt
            });
        }

        // У общего бота могут быть запросы от разных команд в одной пачке.
        foreach (var request in requests)
        {
            var teamId = Guid.NewGuid();
            db.Teams.Add(new Team { Id = teamId, Name = "Команда", CreatedAt = UtcNow.AddDays(-1) });
            db.ChannelBindings.Add(new ChannelBinding
            {
                Id = Guid.NewGuid(),
                TeamId = teamId,
                Type = request.Type,
                CodeHash = SecretTokens.Hash(request.Code),
                CreatedAt = UtcNow.AddMinutes(-10),
                ExpiresAt = UtcNow.AddMinutes(50)
            });
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    public void ReturnUpdates(long? offset, params ChannelUpdate[] updates)
    {
        Reader.ReadAsync(offset, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<ChannelUpdate>>(updates));
    }

    public async Task ReceiveAsync(CancellationToken cancellationToken)
    {
        using var host = CreateBuilder().Build();
        await using var scope = host.Services.CreateAsyncScope();
        var receiver = scope.ServiceProvider.GetRequiredService<TelegramReceiverService>();
        await receiver.ReceiveAsync(cancellationToken);
    }

    public static async Task TerminateSessionAsync(
        PostgresFixture fixture, RemindersDbContext readerContext, CancellationToken cancellationToken)
    {
        var connection = (NpgsqlConnection)readerContext.Database.GetDbConnection();
        await using var db = fixture.CreateDbContext();
        var terminated = await db.Database
            .SqlQuery<bool>($"SELECT pg_terminate_backend({connection.ProcessID}, 5000) AS \"Value\"")
            .SingleAsync(cancellationToken);
        Assert.True(terminated);

        // Пока Receiver ждёт Telegram, Npgsql может ещё не знать об обрыве сессии.
        if (connection.State == ConnectionState.Open)
        {
            await using var probe = new NpgsqlCommand("SELECT 1", connection);
            await Assert.ThrowsAnyAsync<NpgsqlException>(() => probe.ExecuteScalarAsync(cancellationToken));
        }
    }

    public async Task AssertStateAsync(long? offset, DateTime? lastUpdateAt, CancellationToken cancellationToken)
    {
        await using var db = fixture.CreateDbContext();
        var state = await db.TelegramBotStates.SingleAsync(cancellationToken);

        Assert.Equal(1, state.Id);
        Assert.Equal(offset, state.UpdatesOffset);
        Assert.Equal(lastUpdateAt, state.LastUpdateAt);
    }

    public async Task AssertBindingAsync(
        ChannelBindingRequest request, DateTime? usedAt, CancellationToken cancellationToken)
    {
        await using var db = fixture.CreateDbContext();
        var hash = SecretTokens.Hash(request.Code);
        var binding = await db.ChannelBindings.SingleAsync(b => b.CodeHash == hash, cancellationToken);
        Assert.Equal(usedAt, binding.UsedAt);

        var target = await db.ChannelTargets.SingleOrDefaultAsync(
            t => t.Type == request.Type && t.Address == request.Address, cancellationToken);

        if (usedAt is null)
        {
            Assert.Null(target);
            return;
        }

        Assert.NotNull(target);
        Assert.Equal(binding.TeamId, target.TeamId);
        Assert.Equal(request.ChatLink, target.ChatLink);
        Assert.Equal(request.Title, target.Title);
        Assert.Equal(usedAt.Value, target.CreatedAt);
    }
}
