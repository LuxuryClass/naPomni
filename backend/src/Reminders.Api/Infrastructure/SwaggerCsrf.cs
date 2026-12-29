using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;
using Reminders.Api.Auth;

namespace Reminders.Api.Infrastructure;

internal sealed class SwaggerCsrf : IOpenApiDocumentTransformer
{
    private const string Scheme = "CsrfToken";

    public const string RequestInterceptor = $$"""
        function (request) {
            const method = (request.method || "GET").toUpperCase();
            if (!["POST", "PUT", "PATCH", "DELETE"].includes(method))
                return request;

            const url = new URL(request.url, document.baseURI);
            if (url.origin !== window.location.origin)
                throw new Error("Запрос к другому источнику запрещён.");

            const tokenUrl = new URL("../api/auth/csrf", document.baseURI);
            return fetch(tokenUrl, { credentials: "same-origin", cache: "no-store" })
                .then(response => {
                    if (!response.ok)
                        throw new Error("Не удалось получить CSRF-токен. HTTP " + response.status);

                    return response.json();
                })
                .then(data => {
                    if (typeof data.token !== "string" || !data.token.trim())
                        throw new Error("Сервер не вернул CSRF-токен.");

                    request.headers["{{CookieAuthSetup.CsrfHeaderName}}"] = data.token;
                    return request;
                });
        }
        """;

    public Task TransformAsync(
        OpenApiDocument document,
        OpenApiDocumentTransformerContext context,
        CancellationToken cancellationToken)
    {
        document.Components ??= new OpenApiComponents();
        document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
        document.Components.SecuritySchemes[Scheme] = new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.ApiKey,
            In = ParameterLocation.Header,
            Name = CookieAuthSetup.CsrfHeaderName,
            Description = "Swagger UI получает токен автоматически. Для других клиентов используйте GET /api/auth/csrf."
        };

        foreach (var path in document.Paths.Values)
        {
            if (path.Operations is null)
                continue;

            foreach (var (method, operation) in path.Operations)
            {
                if (method.Method is not ("POST" or "PUT" or "PATCH" or "DELETE"))
                    continue;

                operation.Security ??= [];
                operation.Security.Add(new OpenApiSecurityRequirement
                {
                    [new OpenApiSecuritySchemeReference(Scheme, document)] = []
                });
            }
        }

        return Task.CompletedTask;
    }
}
