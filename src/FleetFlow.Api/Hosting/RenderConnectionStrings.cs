namespace FleetFlow.Api.Hosting;

/// <summary>Convierte las URLs de conexión que inyecta Render al formato de los clientes .NET (spec 010).</summary>
public static class RenderConnectionStrings
{
    public static string ToNpgsql(string databaseUrl) => throw new NotImplementedException();

    public static string ToStackExchangeRedis(string redisUrl) => throw new NotImplementedException();

    public static IConfigurationManager AddRenderConnectionStrings(this IConfigurationManager configuration) =>
        throw new NotImplementedException();
}
