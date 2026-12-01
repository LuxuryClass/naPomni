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

var host = builder.Build();
host.Run();
