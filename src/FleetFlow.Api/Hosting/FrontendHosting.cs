using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Net.Http.Headers;

namespace FleetFlow.Api.Hosting;

/// <summary>
/// Sirve el build de Angular desde wwwroot en la misma imagen que la API (spec 010), con las cabeceras de la PWA (spec 020).
/// </summary>
public static class FrontendHosting
{
    /// <summary>
    /// Ficheros sin hash en el nombre que el navegador debe revalidar siempre (spec 020, CA-3): si se guardan en caché,
    /// una versión nueva no llega y el service worker viejo se queda atascado.
    /// </summary>
    private static readonly HashSet<string> AlwaysRevalidate = new(StringComparer.OrdinalIgnoreCase)
    {
        "index.html",
        "ngsw.json",
        "ngsw-worker.js",
        "safety-worker.js",
        "worker-basic.min.js",
    };

    /// <summary>index.html en "/" y ficheros estáticos (js, css, assets). Va antes de los endpoints.</summary>
    public static WebApplication UseFrontendStaticFiles(this WebApplication app)
    {
        app.UseDefaultFiles();
        app.UseStaticFiles(StaticFileOptions());
        return app;
    }

    /// <summary>Rutas de Angular → index.html. Una ruta /api inexistente da 404, nunca HTML. Va después de los endpoints.</summary>
    public static WebApplication MapFrontendFallback(this WebApplication app)
    {
        app.Map("/api/{**rest}", () => Results.NotFound()).ExcludeFromDescription();
        app.MapFallbackToFile("index.html", StaticFileOptions());
        return app;
    }

    private static StaticFileOptions StaticFileOptions()
    {
        var contentTypes = new FileExtensionContentTypeProvider();
        contentTypes.Mappings[".webmanifest"] = "application/manifest+json";
        return new StaticFileOptions
        {
            ContentTypeProvider = contentTypes,
            OnPrepareResponse = context =>
            {
                if (AlwaysRevalidate.Contains(context.File.Name))
                {
                    context.Context.Response.Headers[HeaderNames.CacheControl] = "no-cache";
                }
            },
        };
    }
}
