using System.Net;
using FleetFlow.Api.Hosting;
using Microsoft.Extensions.Configuration;
using Npgsql;
using StackExchange.Redis;

namespace FleetFlow.Api.Tests;

public sealed class RenderConnectionStringsTests
{
    [Fact]
    public void CA1_DATABASE_URL_de_Render_se_convierte_a_cadena_Npgsql()
    {
        var connectionString = RenderConnectionStrings.ToNpgsql(
            "postgresql://fleetflow:p%40ss%3Aw0rd@dpg-abc123-a.frankfurt-postgres.render.com:5433/fleetflowdb");

        var builder = new NpgsqlConnectionStringBuilder(connectionString);
        Assert.Equal("dpg-abc123-a.frankfurt-postgres.render.com", builder.Host);
        Assert.Equal(5433, builder.Port);
        Assert.Equal("fleetflowdb", builder.Database);
        Assert.Equal("fleetflow", builder.Username);
        Assert.Equal("p@ss:w0rd", builder.Password);
    }

    [Fact]
    public void CA1_DATABASE_URL_sin_puerto_usa_el_5432()
    {
        var connectionString = RenderConnectionStrings.ToNpgsql("postgres://fleetflow:clave@dpg-abc123-a/fleetflowdb");

        Assert.Equal(5432, new NpgsqlConnectionStringBuilder(connectionString).Port);
    }

    [Fact]
    public void CA2_No_sobrescribe_una_cadena_ya_configurada()
    {
        var configuration = CreateConfiguration(new()
        {
            ["ConnectionStrings:fleetflowdb"] = "Host=localhost;Database=local",
            ["ConnectionStrings:redis"] = "localhost:6379",
            ["DATABASE_URL"] = "postgresql://u:p@render-host/fleetflowdb",
            ["REDIS_URL"] = "redis://red-abc123:6379",
        });

        configuration.AddRenderConnectionStrings();

        Assert.Equal("Host=localhost;Database=local", configuration.GetConnectionString("fleetflowdb"));
        Assert.Equal("localhost:6379", configuration.GetConnectionString("redis"));
    }

    [Fact]
    public void CA2_Sin_cadena_previa_aplica_DATABASE_URL_y_REDIS_URL()
    {
        var configuration = CreateConfiguration(new()
        {
            ["DATABASE_URL"] = "postgresql://u:p@render-host/fleetflowdb",
            ["REDIS_URL"] = "redis://red-abc123:6379",
        });

        configuration.AddRenderConnectionStrings();

        Assert.Equal("render-host", new NpgsqlConnectionStringBuilder(configuration.GetConnectionString("fleetflowdb")).Host);
        Assert.Equal("red-abc123:6379,abortConnect=false", configuration.GetConnectionString("redis"));
    }

    [Fact]
    public void CA3_REDIS_URL_interna_sin_clave()
    {
        Assert.Equal("red-abc123:6379,abortConnect=false", RenderConnectionStrings.ToStackExchangeRedis("redis://red-abc123:6379"));
    }

    [Fact]
    public void CA3_REDIS_URL_con_tls_usuario_y_clave()
    {
        var connectionString = RenderConnectionStrings.ToStackExchangeRedis(
            "rediss://default:s3cr%2Bt@red-abc123.frankfurt-keyvalue.render.com:6379");

        var options = ConfigurationOptions.Parse(connectionString);
        Assert.True(options.Ssl);
        Assert.Equal("default", options.User);
        Assert.Equal("s3cr+t", options.Password);
        Assert.False(options.AbortOnConnectFail);
        Assert.Contains(options.EndPoints, e => e is DnsEndPoint { Host: "red-abc123.frankfurt-keyvalue.render.com", Port: 6379 });
    }

    [Theory]
    [InlineData("no-es-una-url")]
    [InlineData("mysql://u:p@host/fleetflowdb")]
    [InlineData("postgresql://u:p@host")]
    public void CA4_DATABASE_URL_no_valida_falla_nombrando_la_variable(string databaseUrl)
    {
        var configuration = CreateConfiguration(new() { ["DATABASE_URL"] = databaseUrl });

        var exception = Assert.Throws<InvalidOperationException>(() => configuration.AddRenderConnectionStrings());

        Assert.Contains("DATABASE_URL", exception.Message);
    }

    private static ConfigurationManager CreateConfiguration(Dictionary<string, string?> values)
    {
        var configuration = new ConfigurationManager();
        configuration.AddInMemoryCollection(values);
        return configuration;
    }
}
