using Microsoft.Extensions.Options;
using Reminders.Core;
using Reminders.Core.Config;
using Reminders.Worker.Jobs;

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

var host = builder.Build();
host.Run();
