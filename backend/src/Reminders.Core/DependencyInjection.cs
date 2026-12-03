using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Reminders.Core.Config;
using Reminders.Core.Database;
using Reminders.Core.Models;
using Reminders.Core.Repositories;
using Reminders.Core.Services;
using Reminders.Core.Services.Background;

namespace Reminders.Core;

public static class DependencyInjection
{
    public static IServiceCollection AddCore(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = PostgresConnectionString.FromConfiguration(configuration);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "Не задана строка подключения к PostgreSQL: databaseUrl.");
        }

        services.AddDbContext<RemindersDbContext>(options =>
            options
                .UseNpgsql(connectionString)
                .UseSnakeCaseNamingConvention()
        );

        services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();
        services.AddScoped<Security.PasswordHasher>();

        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<ITeamRepository, TeamRepository>();
        services.AddScoped<IDeliveryRepository, DeliveryRepository>();
        services.AddScoped<IReminderRepository, ReminderRepository>();
        services.AddScoped<IChannelRepository, ChannelRepository>();
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<AuthService>();

        services.TryAddSingleton<TimeProvider>(TimeProvider.System);

        services.AddOptions<SchedulerOptions>()
            .Bind(configuration.GetSection(SchedulerOptions.SectionName));

        services.AddScoped<ISchedulerService>(provider =>
        {
            var options = provider.GetRequiredService<IOptions<SchedulerOptions>>().Value;
            return new SchedulerService(
                provider.GetRequiredService<IReminderRepository>(),
                provider.GetRequiredService<IChannelRepository>(),
                provider.GetRequiredService<IDeliveryRepository>(),
                provider.GetRequiredService<IUnitOfWork>(),
                provider.GetRequiredService<TimeProvider>(),
                options.BatchSize
            );
        });

        return services;
    }
}
