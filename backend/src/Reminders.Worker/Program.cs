using Microsoft.Extensions.Options;
using Reminders.Core;
using Reminders.Core.Config;
using Reminders.Worker.Jobs;
using Telegram.Bot;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddCore(builder.Configuration);

builder.Services.AddHostedService<SchedulerJob>(provider =>
{
    var options = provider.GetRequiredService<IOptions<SchedulerOptions>>().Value;

    return new SchedulerJob(
        options.PollInterval,
        provider.GetRequiredService<TimeProvider>(),
        provider.GetRequiredService<ILogger<SchedulerJob>>(),
        provider.GetRequiredService<IServiceScopeFactory>()
    );
});

var telegramSection = builder.Configuration.GetSection(TelegramOptions.SectionName);
var skipTelegram = builder.Environment.IsDevelopment()
    && string.IsNullOrWhiteSpace(telegramSection[nameof(TelegramOptions.BotToken)]);

if (!skipTelegram)
{
    builder.Services.AddOptions<AppOptions>().ValidateOnStart();

    builder.Services.AddHostedService<DispatcherJob>(provider =>
    {
        var options = provider.GetRequiredService<IOptions<DispatcherOptions>>().Value;

        return new DispatcherJob(
            options.PollInterval,
            provider.GetRequiredService<TimeProvider>(),
            provider.GetRequiredService<ILogger<DispatcherJob>>(),
            provider.GetRequiredService<IServiceScopeFactory>(),
            options.MaxParallelSends
        );
    });

    builder.Services.AddHostedService<TelegramReceiverJob>(provider =>
    {
        var options = provider.GetRequiredService<IOptions<TelegramReceiverOptions>>().Value;

        return new TelegramReceiverJob(
            options.PollInterval,
            provider.GetRequiredService<TimeProvider>(),
            provider.GetRequiredService<ILogger<TelegramReceiverJob>>(),
            provider.GetRequiredService<IServiceScopeFactory>()
        );
    });
}

var host = builder.Build();
if (skipTelegram)
{
    host.Services.GetRequiredService<ILogger<Program>>()
        .LogWarning("Не задан Telegram__BotToken. В Development запущен только SchedulerJob.");
}
else
{
    host.Services.GetRequiredService<ITelegramBotClient>();
}

host.Run();
