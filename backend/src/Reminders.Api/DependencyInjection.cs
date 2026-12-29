using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;
using Reminders.Api.Auth;
using Reminders.Api.Infrastructure;
using Reminders.Core.Dtos;
using Reminders.Core.Utils;

namespace Reminders.Api;

public static class DependencyInjection
{
    public static IServiceCollection AddApi(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        services.AddExceptionHandler<AppExceptionHandler>();
        services.AddProblemDetails();
        services.AddCookieAuth(environment);
        services.AddApiRateLimiting(configuration);

        services.AddControllers(ConfigureControllers)
            .AddJsonOptions(options =>
            {
                options.AllowInputFormatterExceptionMessages = false;
                options.JsonSerializerOptions.Converters.Add(new StrictEnumJsonConverterFactory());
                ConfigureJson(options.JsonSerializerOptions);
            })
            .ConfigureApiBehaviorOptions(options =>
            {
                options.SuppressMapClientErrors = true;
                options.InvalidModelStateResponseFactory = context =>
                    new BadRequestObjectResult(ApiErrorResponse.FromModelState(context.ModelState));
            });
        services.ConfigureHttpJsonOptions(options => ConfigureJson(options.SerializerOptions));

        if (environment.IsDevelopment())
        {
            services.AddOpenApi(options =>
            {
                options.AddOperationTransformer<RateLimitResponseTransformer>();
                options.AddDocumentTransformer<SwaggerCsrf>();
                options.AddSchemaTransformer(async (schema, context, cancellationToken) =>
                {
                    if (context.JsonTypeInfo.Type == typeof(ChangeMemberRoleRequest) && schema.Properties is not null)
                    {
                        schema.Properties["role"] = await context.GetOrCreateSchemaAsync(
                            typeof(MemberRole), cancellationToken: cancellationToken);
                    }
                });
            });
        }

        var origins = GetAllowedOrigins(configuration, environment);
        services.AddCors(options => options.AddDefaultPolicy(policy =>
        {
            if (origins.Length == 0)
                return;

            policy.WithOrigins(origins)
                .WithMethods(HttpMethods.Get, HttpMethods.Post, HttpMethods.Put, HttpMethods.Patch, HttpMethods.Delete)
                .AllowAnyHeader()
                .WithExposedHeaders("Retry-After")
                .AllowCredentials();
        }));

        return services;
    }

    private static void ConfigureControllers(MvcOptions options)
    {
        options.Conventions.Add(new ApiRouteConvention());
        options.Filters.Add<CsrfFilter>();
        options.ModelMetadataDetailsProviders.Add(new SystemTextJsonValidationMetadataProvider());

        var messages = options.ModelBindingMessageProvider;
        messages.SetAttemptedValueIsInvalidAccessor((_, _) => "Некорректное значение.");
        messages.SetNonPropertyAttemptedValueIsInvalidAccessor(_ => "Некорректное значение.");
        messages.SetUnknownValueIsInvalidAccessor(_ => "Некорректное значение.");
        messages.SetNonPropertyUnknownValueIsInvalidAccessor(() => "Некорректное значение.");
        messages.SetValueMustNotBeNullAccessor(_ => "Укажите значение.");
        messages.SetMissingBindRequiredValueAccessor(_ => "Укажите значение.");
    }

    private static void ConfigureJson(JsonSerializerOptions options)
    {
        options.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
        options.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false));
    }

    private static string[] GetAllowedOrigins(IConfiguration configuration, IHostEnvironment environment)
    {
        var origins = configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
            ?? (environment.IsDevelopment() ? ["http://localhost:5173"] : []);

        for (var index = 0; index < origins.Length; index++)
        {
            if (!Uri.TryCreate(origins[index], UriKind.Absolute, out var uri)
                || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
                || uri.UserInfo.Length != 0
                || uri.AbsolutePath != "/"
                || uri.Query.Length != 0
                || uri.Fragment.Length != 0)
            {
                throw new InvalidOperationException(
                    $"В Cors:AllowedOrigins:{index} укажите HTTP- или HTTPS-адрес без пути, параметров и данных входа.");
            }

            origins[index] = uri.GetLeftPart(UriPartial.Authority);
        }

        return origins;
    }
}
