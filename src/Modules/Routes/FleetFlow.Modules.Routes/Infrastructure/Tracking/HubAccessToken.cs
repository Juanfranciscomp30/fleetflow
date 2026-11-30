using FleetFlow.Modules.Routes.Contracts.Tracking;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.DependencyInjection;

namespace FleetFlow.Modules.Routes.Infrastructure.Tracking;

/// <summary>
/// El navegador no puede enviar la cabecera Authorization por WebSocket: SignalR manda el JWT en <c>?access_token=</c>.
/// Solo se acepta ahí para el hub; en el resto de la API el token sigue yendo en la cabecera.
/// </summary>
internal static class HubAccessToken
{
    public static void AddHubAccessToken(this IServiceCollection services) =>
        services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
        {
            options.Events ??= new JwtBearerEvents();
            var previous = options.Events.OnMessageReceived;
            options.Events.OnMessageReceived = async context =>
            {
                await previous(context);
                var token = context.Request.Query["access_token"].ToString();
                if (context.Token is null && token.Length > 0 && context.Request.Path.StartsWithSegments(TrackingHubContract.Path))
                {
                    context.Token = token;
                }
            };
        });
}
