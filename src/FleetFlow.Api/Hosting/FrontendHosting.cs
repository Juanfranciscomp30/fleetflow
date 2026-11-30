namespace FleetFlow.Api.Hosting;

/// <summary>
/// Sirve el build de Angular desde wwwroot en la misma imagen que la API (spec 010).
/// </summary>
public static class FrontendHosting
{
    /// <summary>index.html en "/" y ficheros estáticos (js, css, assets). Va antes de los endpoints.</summary>
    public static WebApplication UseFrontendStaticFiles(this WebApplication app)
    {
        app.UseDefaultFiles();
        app.UseStaticFiles();
        return app;
    }

    /// <summary>Rutas de Angular → index.html. Una ruta /api inexistente da 404, nunca HTML. Va después de los endpoints.</summary>
    public static WebApplication MapFrontendFallback(this WebApplication app)
    {
        app.Map("/api/{**rest}", () => Results.NotFound()).ExcludeFromDescription();
        app.MapFallbackToFile("index.html");
        return app;
    }
}
