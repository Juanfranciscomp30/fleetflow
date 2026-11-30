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
