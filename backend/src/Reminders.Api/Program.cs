using Reminders.Api;
using Reminders.Api.Infrastructure;
using Reminders.Core;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddCore(builder.Configuration);
builder.Services.AddApi(builder.Configuration, builder.Environment);

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages(context =>
{
    var httpContext = context.HttpContext;
    var error = ApiErrorResponse.FromStatusCode(httpContext.Response.StatusCode);
    return httpContext.Response.WriteAsJsonAsync(error, httpContext.RequestAborted);
});

app.UseForwardedHeaders();
app.UseRouting();
app.UseCors();
app.UseCookiePolicy();
app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("../openapi/v1.json", "naPomni API v1");
        options.UseRequestInterceptor(SwaggerCsrf.RequestInterceptor);
    });
}

app.MapControllers().RequireAuthorization();
app.Run();

public partial class Program { }
