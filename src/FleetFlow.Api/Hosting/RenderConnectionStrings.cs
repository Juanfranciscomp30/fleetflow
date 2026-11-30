using Npgsql;

namespace FleetFlow.Api.Hosting;

/// <summary>
/// Convierte las URLs de conexión que inyecta Render (<c>DATABASE_URL</c>, <c>REDIS_URL</c>)
/// al formato que esperan Npgsql y StackExchange.Redis (spec 010).
/// Solo actúa si la cadena no está ya configurada, así Aspire, docker compose y los tests no cambian.
/// </summary>
public static class RenderConnectionStrings
{
    public const string DatabaseUrlKey = "DATABASE_URL";
    public const string RedisUrlKey = "REDIS_URL";
    public const string DatabaseConnectionName = "fleetflowdb";
    public const string RedisConnectionName = "redis";

    public static IConfigurationManager AddRenderConnectionStrings(this IConfigurationManager configuration)
    {
        var databaseUrl = configuration[DatabaseUrlKey];
        if (!string.IsNullOrWhiteSpace(databaseUrl) && string.IsNullOrWhiteSpace(configuration.GetConnectionString(DatabaseConnectionName)))
        {
            configuration[$"ConnectionStrings:{DatabaseConnectionName}"] = ToNpgsql(databaseUrl);
        }

        var redisUrl = configuration[RedisUrlKey];
        if (!string.IsNullOrWhiteSpace(redisUrl) && string.IsNullOrWhiteSpace(configuration.GetConnectionString(RedisConnectionName)))
        {
            configuration[$"ConnectionStrings:{RedisConnectionName}"] = ToStackExchangeRedis(redisUrl);
        }

        return configuration;
    }

    public static string ToNpgsql(string databaseUrl)
    {
        if (!Uri.TryCreate(databaseUrl, UriKind.Absolute, out var uri)
            || uri.Scheme is not ("postgres" or "postgresql")
            || string.IsNullOrEmpty(uri.Host))
        {
            throw Invalid(DatabaseUrlKey, "postgresql://usuario:clave@host:puerto/basededatos");
        }

        var database = Uri.UnescapeDataString(uri.AbsolutePath.Trim('/'));
        if (database.Length == 0)
        {
            throw Invalid(DatabaseUrlKey, "postgresql://usuario:clave@host:puerto/basededatos");
        }

        var (user, password) = ParseUserInfo(uri);
        var builder = new NpgsqlConnectionStringBuilder
        {
            Host = uri.Host,
            Port = uri.IsDefaultPort || uri.Port < 0 ? 5432 : uri.Port,
            Database = database,
            Username = user,
            Password = password,
        };

        return builder.ConnectionString;
    }

    public static string ToStackExchangeRedis(string redisUrl)
    {
        if (!Uri.TryCreate(redisUrl, UriKind.Absolute, out var uri)
            || uri.Scheme is not ("redis" or "rediss")
            || string.IsNullOrEmpty(uri.Host))
        {
            throw Invalid(RedisUrlKey, "redis://host:puerto o rediss://usuario:clave@host:puerto");
        }

        var port = uri.IsDefaultPort || uri.Port < 0 ? 6379 : uri.Port;
        var parts = new List<string> { $"{uri.Host}:{port}" };

        var (user, password) = ParseUserInfo(uri);
        if (!string.IsNullOrEmpty(user))
        {
            parts.Add($"user={user}");
        }

        if (!string.IsNullOrEmpty(password))
        {
            parts.Add($"password={password}");
        }

        if (uri.Scheme == "rediss")
        {
            parts.Add("ssl=true");
        }

        parts.Add("abortConnect=false");
        return string.Join(',', parts);
    }

    private static (string? User, string? Password) ParseUserInfo(Uri uri)
    {
        if (string.IsNullOrEmpty(uri.UserInfo))
        {
            return (null, null);
        }

        var separator = uri.UserInfo.IndexOf(':');
        return separator < 0
            ? (Uri.UnescapeDataString(uri.UserInfo), null)
            : (Uri.UnescapeDataString(uri.UserInfo[..separator]), Uri.UnescapeDataString(uri.UserInfo[(separator + 1)..]));
    }

    private static InvalidOperationException Invalid(string key, string expected) =>
        new($"La variable {key} no tiene un formato válido. Se esperaba {expected}.");
}
