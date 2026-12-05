using FleetFlow.Modules.Incidents.Contracts;
using FleetFlow.Modules.Notifications.Email;
using FleetFlow.Modules.Routes.Contracts.Tracking;
using FleetFlow.Modules.Tenants.Contracts;
using FleetFlow.SharedKernel.Messaging;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace FleetFlow.Modules.Notifications.Routes;

/// <summary>
/// Correo de aviso de retraso a cada familia de la ruta (spec 025, CA-1 y CA-6). Llega por el Outbox de Incidents.
/// Solo lleva el nombre de la empresa, la ruta, el mensaje de la oficina, el retraso y el enlace de seguimiento:
/// nada más de la incidencia (ni título, ni descripción, ni vehículo).
/// </summary>
/// <remarks>
/// Un fallo con una familia no hace fallar el mensaje del Outbox: si no, cada reintento repetiría el correo a las que
/// ya lo recibieron. Solo si fallan todas (SMTP caído) se lanza la excepción y el Outbox lo reintenta entero.
/// </remarks>
internal sealed partial class FamilyNoticeEmailHandler(
    IFamilyContactDirectory families,
    ITenantDirectory tenants,
    IEmailSender sender,
    IConfiguration configuration,
    ILogger<FamilyNoticeEmailHandler> logger) : IIntegrationEventHandler<FamilyNoticeRequestedIntegrationEvent>
{
    public async Task HandleAsync(FamilyNoticeRequestedIntegrationEvent integrationEvent, CancellationToken ct)
    {
        var route = await families.GetAsync(integrationEvent.TenantId, integrationEvent.RouteId, ct);
        if (route is null || route.Contacts.Count == 0)
        {
            return;
        }

        var company = await tenants.GetNameAsync(integrationEvent.TenantId, ct) is { Length: > 0 } name ? name : "Tu empresa de transporte";
        var subject = $"Aviso de {company}: incidencia en la ruta {route.RouteName}";
        var delay = integrationEvent.DelayMinutes is { } minutes ? $"\nRetraso estimado: unos {minutes} minutos.\n" : string.Empty;
        var baseUrl = PublicBaseUrl();
        var sent = 0;
        Exception? lastError = null;

        foreach (var contact in route.Contacts)
        {
            var link = contact.TrackingPath is { } path
                ? $"Sigue el viaje aquí: {baseUrl}{path}"
                : "Puedes seguir el viaje desde el enlace que te dio la empresa de transporte.";
            var body = $"""
                Hola:

                {company} informa de una incidencia en la ruta {route.RouteName}:

                {integrationEvent.Message}
                {delay}
                {link}

                Un saludo.
                """;

            try
            {
                await sender.SendAsync(new EmailMessage(contact.Email, subject, body, []), ct);
                sent++;
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                lastError = ex;
                LogSendFailed(logger, integrationEvent.EventId, contact.PassengerId, ex);
            }
        }

        if (sent == 0 && lastError is not null)
        {
            throw new InvalidOperationException("No se ha podido enviar el aviso a ninguna familia.", lastError);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "No se ha podido enviar el aviso {EventId} a la familia del pasajero {PassengerId}")]
    private static partial void LogSendFailed(ILogger logger, Guid eventId, Guid passengerId, Exception exception);

    /// <summary>URL pública de la app: <c>Notifications:PublicBaseUrl</c>, la que pone Render o, en local, la de Docker.</summary>
    private string PublicBaseUrl() =>
        (configuration["Notifications:PublicBaseUrl"] ?? configuration["RENDER_EXTERNAL_URL"] ?? "http://localhost:8080").TrimEnd('/');
}