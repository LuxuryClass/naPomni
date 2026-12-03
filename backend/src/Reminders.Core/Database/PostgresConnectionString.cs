using Microsoft.Extensions.Configuration;
using Npgsql;

namespace Reminders.Core.Database;

public static class PostgresConnectionString
{
    public static string? FromConfiguration(IConfiguration configuration)
    {
        var connectionString = configuration["databaseUrl"];
        if (string.IsNullOrWhiteSpace(connectionString))
            return null;

        if (!connectionString.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase)
            && !connectionString.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                return new NpgsqlConnectionStringBuilder(connectionString).ConnectionString;
            }
            catch (ArgumentException)
            {
                throw new InvalidOperationException("Некорректная строка подключения PostgreSQL в databaseUrl.");
            }
        }

        if (!Uri.TryCreate(connectionString, UriKind.Absolute, out var uri)
            || string.IsNullOrEmpty(uri.Host))
        {
            throw new InvalidOperationException("Некорректный адрес PostgreSQL в databaseUrl.");
        }

        var credentials = uri
            .GetComponents(UriComponents.UserInfo, UriFormat.UriEscaped)
            .Split(':', 2);
        var builder = new NpgsqlConnectionStringBuilder
        {
            Host = uri.Host,
            Database = Uri.UnescapeDataString(uri.AbsolutePath.TrimStart('/'))
        };

        if (uri.Port == 0)
            throw new InvalidOperationException("Некорректный порт PostgreSQL в databaseUrl.");
        if (!uri.IsDefaultPort && uri.Port > 0)
            builder.Port = uri.Port;
        if (credentials.Length > 0 && credentials[0].Length > 0)
            builder.Username = Uri.UnescapeDataString(credentials[0]);
        if (credentials.Length > 1)
            builder.Password = Uri.UnescapeDataString(credentials[1]);

        var queryParameters = uri.Query
            .TrimStart('?')
            .Split('&', StringSplitOptions.RemoveEmptyEntries);

        foreach (var queryParameter in queryParameters)
        {
            var parameterParts = queryParameter.Split('=', 2);
            if (parameterParts.Length != 2)
                throw new InvalidOperationException("Некорректный параметр PostgreSQL в databaseUrl.");

            var parameterName = Uri
                .UnescapeDataString(parameterParts[0])
                .Replace('_', ' ');
            var parameterValue = Uri.UnescapeDataString(parameterParts[1]);

            try
            {
                if (parameterName.Equals("sslmode", StringComparison.OrdinalIgnoreCase)
                    || parameterName.Equals("ssl mode", StringComparison.OrdinalIgnoreCase))
                {
                    var normalizedMode = parameterValue
                        .Replace("-", "")
                        .Replace("_", "");
                    if (normalizedMode.Any(char.IsDigit)
                        || !Enum.TryParse<SslMode>(normalizedMode, ignoreCase: true, out var sslMode)
                        || !Enum.IsDefined(sslMode))
                    {
                        throw new ArgumentException("Некорректный режим SSL.");
                    }

                    builder.SslMode = sslMode;
                }
                else
                {
                    var optionName = parameterName.ToLowerInvariant() switch
                    {
                        "sslrootcert" => "Root Certificate",
                        "sslcert" => "SSL Certificate",
                        "sslkey" => "SSL Key",
                        _ => parameterName
                    };
                    builder[optionName] = parameterValue;
                }
            }
            catch (ArgumentException)
            {
                throw new InvalidOperationException("Некорректный параметр PostgreSQL в databaseUrl.");
            }
        }

        return builder.ConnectionString;
    }
}
