using Microsoft.EntityFrameworkCore;
using Reminders.Core.Database;
using Testcontainers.PostgreSql;

namespace Reminders.Worker.Tests.Infrastructure;

public sealed class PostgresFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer container = new PostgreSqlBuilder("postgres:18-alpine")
        .WithDatabase("napomni_tests")
        .Build();

    public string ConnectionString => container.GetConnectionString();

    public async ValueTask InitializeAsync()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        await container.StartAsync(cancellationToken);

        await using var dbContext = CreateDbContext();
        await dbContext.Database.MigrateAsync(cancellationToken);
    }

    public RemindersDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<RemindersDbContext>()
            .UseNpgsql(ConnectionString)
            .UseSnakeCaseNamingConvention()
            .Options;

        return new RemindersDbContext(options);
    }

    public ValueTask DisposeAsync()
    {
        return container.DisposeAsync();
    }
}
