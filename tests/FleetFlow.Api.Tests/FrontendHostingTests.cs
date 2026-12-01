using System.Net;

namespace FleetFlow.Api.Tests;

public sealed class FrontendHostingTests(FrontendApiFactory factory) : IClassFixture<FrontendApiFactory>
{
    [Fact]
    public async Task CA5_La_raiz_sirve_el_index_de_Angular()
    {
        var response = await factory.CreateClient().GetAsync("/");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(FrontendApiFactory.IndexMarker, await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task CA6_Una_ruta_de_Angular_sirve_el_index()
    {
        var response = await factory.CreateClient().GetAsync("/flota");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(FrontendApiFactory.IndexMarker, await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task CA7_Una_ruta_de_API_inexistente_devuelve_404_sin_HTML()
    {
        var response = await factory.CreateClient().GetAsync("/api/no-existe");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.DoesNotContain(FrontendApiFactory.IndexMarker, await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task CA8_Las_sondas_de_salud_no_las_captura_el_frontend()
    {
        var response = await factory.CreateClient().GetAsync("/alive");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync());
    }
}

/// <summary>Spec 020 · CA-3: cabeceras que necesita la PWA.</summary>
public sealed class PwaHostingTests(FrontendApiFactory factory) : IClassFixture<FrontendApiFactory>
{
    [Fact]
    public async Task CA3_El_manifest_se_sirve_como_application_manifest_json()
    {
        var response = await factory.CreateClient().GetAsync("/manifest.webmanifest");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/manifest+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/index.html")]
    [InlineData("/conductor")]
    [InlineData("/ngsw.json")]
    [InlineData("/ngsw-worker.js")]
    public async Task CA3_Index_y_ficheros_del_service_worker_llevan_no_cache(string path)
    {
        var response = await factory.CreateClient().GetAsync(path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoCache, $"{path} debe llevar Cache-Control: no-cache");
    }

    [Fact]
    public async Task CA3_Un_bundle_con_hash_no_lleva_no_cache()
    {
        var response = await factory.CreateClient().GetAsync("/main-ABC123.js");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotEqual(true, response.Headers.CacheControl?.NoCache);
    }

    [Fact]
    public async Task CA3_Una_ruta_de_API_inexistente_sigue_dando_404_sin_HTML()
    {
        var response = await factory.CreateClient().GetAsync("/api/no-existe");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.DoesNotContain(FrontendApiFactory.IndexMarker, await response.Content.ReadAsStringAsync());
    }
}
