using System.Security.Cryptography.X509Certificates;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Reminders.Core.Config;
using Reminders.Core.Database;
using Reminders.Core.Integrations;
using Reminders.Core.Integrations.Telegram;
using Reminders.Core.Models;
using Reminders.Core.Repositories;
using Reminders.Core.Services;
using Reminders.Core.Services.Background;
using Reminders.Core.Utils;
using Telegram.Bot;

namespace Reminders.Core;

public static class DependencyInjection
{
    public static IServiceCollection AddCore(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddLogging();
        services.AddContext(configuration);
        services.AddInviteProtection(configuration);
        services.TryAddSingleton<TimeProvider>(TimeProvider.System);

        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<ITeamRepository, TeamRepository>();
        services.AddScoped<IDeliveryRepository, DeliveryRepository>();
        services.AddScoped<IReminderRepository, ReminderRepository>();
        services.AddScoped<IChannelRepository, ChannelRepository>();
        services.AddScoped<ITelegramBotStateRepository, TelegramBotStateRepository>();
        services.AddScoped<UnitOfWork>();
        services.AddScoped<IUnitOfWork>(provider => provider.GetRequiredService<UnitOfWork>());
        services.AddScoped<ITransactionalUnitOfWork>(provider => provider.GetRequiredService<UnitOfWork>());

        services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();
        services.AddScoped<Security.PasswordHasher>();

        services.AddScoped<AuthService>();
        services.AddScoped<UserService>();
        services.AddScoped<TeamAccess>();
        services.AddScoped<TeamService>();
        services.AddScoped<ReminderService>();
        services.TryAddScoped<ChannelRegistry>(provider => new ChannelRegistry(
            new Dictionary<ChannelType, Func<IChannelSender>>
            {
                [ChannelType.Telegram] = provider.GetRequiredService<IChannelSender>
            },
            new Dictionary<ChannelType, Func<IChannelConnector>>
            {
                [ChannelType.Telegram] = provider.GetRequiredService<IChannelConnector>
            }
        ));
        services.AddScoped<ChannelService>(provider => new ChannelService(
            provider.GetRequiredService<IChannelRepository>(),
            provider.GetRequiredService<TeamAccess>(),
            provider.GetRequiredService<ChannelRegistry>().GetConnector(ChannelType.Telegram),
            provider.GetRequiredService<ITransactionalUnitOfWork>(),
            provider.GetRequiredService<TimeProvider>()
        ));
        services.AddScoped<ChannelBindingService>();
        services.AddScoped<DeliveryService>();
        services.AddSchedulerServices(configuration);
        services.AddDispatcherServices(configuration);
        services.AddTelegramReceiverServices(configuration);
        services.AddTelegram(configuration);
        services.AddChannelRegistry();

        return services;
    }

    private static void AddInviteProtection(this IServiceCollection services, IConfiguration configuration)
    {
        var certificateBase64 = configuration["DataProtection:CertificateBase64"];
        if (string.IsNullOrWhiteSpace(certificateBase64))
        {
            if (!string.Equals(configuration["Environment"], "Development", StringComparison.OrdinalIgnoreCase))
                return;

            services.AddDataProtection().SetApplicationName("naPomni");
        }
        else
        {
            var certificate = X509CertificateLoader.LoadPkcs12(
                Convert.FromBase64String(certificateBase64),
                configuration["DataProtection:CertificatePassword"],
                X509KeyStorageFlags.EphemeralKeySet);

            using var privateKey = certificate.GetRSAPrivateKey();
            if (privateKey is null)
                throw new InvalidOperationException("Сертификат Data Protection должен содержать закрытый ключ RSA.");

            services.AddDataProtection()
                .SetApplicationName("naPomni")
                .PersistKeysToDbContext<RemindersDbContext>()
                .ProtectKeysWithCertificate(certificate);
        }

        services.AddSingleton<Security.SecretProtector>();
    }

    private static void AddContext(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = PostgresConnectionString.FromConfiguration(configuration);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "Не задана строка подключения к PostgreSQL: databaseUrl.");
        }

        services.AddSingleton<PostgresSessionConnectionInterceptor>();
        services.AddDbContext<RemindersDbContext>((provider, options) =>
        {
            var interceptor = provider.GetRequiredService<PostgresSessionConnectionInterceptor>();

            options.UseNpgsql(connectionString)
                .UseSnakeCaseNamingConvention()
                .AddInterceptors(interceptor);
        });

        services.AddScoped<PostgresSessionLock>();
    }

    private static void AddTelegram(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.TryAddSingleton<ITelegramBotClient>(_ =>
            TelegramClientFactory.Create(configuration["Telegram:BotToken"]));
        services.TryAddSingleton<TelegramSender>();
        services.TryAddSingleton<IChannelUpdatesReader, TelegramUpdatesReader>();
        services.TryAddScoped<IChannelConnector>(provider =>
            new TelegramConnector(
                provider.GetRequiredService<ITelegramBotClient>,
                provider.GetRequiredService<ILogger<TelegramConnector>>()
            ));
    }

    private static void AddChannelRegistry(this IServiceCollection services)
    {
        services.TryAddScoped<ChannelRegistry>(provider =>
        {
            // Ошибка конфигурации клиента должна обнаружиться до захвата доставок.
            var telegramSender = provider.GetRequiredService<TelegramSender>();

            return new ChannelRegistry(
                new Dictionary<ChannelType, Func<IChannelSender>>
                {
                    [ChannelType.Telegram] = () => telegramSender
                },
                new Dictionary<ChannelType, Func<IChannelConnector>>
                {
                    [ChannelType.Telegram] = provider.GetRequiredService<IChannelConnector>
                });
        });
    }

    private static void AddTelegramReceiverServices(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddOptions<TelegramReceiverOptions>()
            .Bind(configuration.GetSection(TelegramReceiverOptions.SectionName))
        .Validate(
            options => options.PollInterval > TimeSpan.Zero,
            "TelegramReceiver:PollInterval должен быть больше нуля.")
        .Validate(
            options => options.OffsetExpiration > TimeSpan.Zero,
            "TelegramReceiver:OffsetExpiration должен быть больше нуля.");

        services.AddScoped<TelegramReceiverService>(provider =>
        {
            var options = provider.GetRequiredService<IOptions<TelegramReceiverOptions>>().Value;

            return new TelegramReceiverService(
                provider.GetRequiredService<ITelegramBotStateRepository>(),
                provider.GetRequiredService<IChannelUpdatesReader>(),
                provider.GetRequiredService<ChannelBindingService>(),
                provider.GetRequiredService<ITransactionalUnitOfWork>(),
                provider.GetRequiredService<TimeProvider>(),
                options.OffsetExpiration
            );
        });
    }

    private static void AddSchedulerServices(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddOptions<SchedulerOptions>()
            .Bind(configuration.GetSection(SchedulerOptions.SectionName));

        services.AddScoped<SchedulerService>(provider =>
        {
            var options = provider.GetRequiredService<IOptions<SchedulerOptions>>().Value;

            return new SchedulerService(
                provider.GetRequiredService<IReminderRepository>(),
                provider.GetRequiredService<IChannelRepository>(),
                provider.GetRequiredService<IDeliveryRepository>(),
                provider.GetRequiredService<ITransactionalUnitOfWork>(),
                provider.GetRequiredService<TimeProvider>(),
                options.BatchSize
            );
        });
    }

    private static void AddDispatcherServices(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        const string appBaseUrlError =
            "Задайте App__BaseUrl как абсолютный HTTP- или HTTPS-адрес приложения.";

        Uri? appBaseUri = null;
        if (Uri.TryCreate(configuration["App:BaseUrl"], UriKind.Absolute, out var uri) &&
            (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
        {
            appBaseUri = uri;
        }

        services.AddOptions<DispatcherOptions>()
            .Bind(configuration.GetSection(DispatcherOptions.SectionName))
            .Validate(
                options => options.LeaseDuration > TimeSpan.Zero,
                "Dispatcher:LeaseDuration должен быть больше нуля.")
            .Validate(
                options => options.SendTimeout > TimeSpan.Zero,
                "Dispatcher:SendTimeout должен быть больше нуля.")
            .Validate(_ => appBaseUri is not null, appBaseUrlError);

        services.AddScoped<DispatcherService>(provider =>
        {
            var options = provider.GetRequiredService<IOptions<DispatcherOptions>>().Value;

            return new DispatcherService(
                provider.GetRequiredService<IDeliveryRepository>(),
                provider.GetRequiredService<IChannelRepository>(),
                provider.GetRequiredService<IReminderRepository>(),
                provider.GetRequiredService<ChannelRegistry>(),
                provider.GetRequiredService<TimeProvider>(),
                provider.GetRequiredService<ILogger<DispatcherService>>(),
                options.LeaseDuration,
                options.SendTimeout,
                appBaseUri ?? throw new InvalidOperationException(appBaseUrlError)
            );
        });
    }
}
