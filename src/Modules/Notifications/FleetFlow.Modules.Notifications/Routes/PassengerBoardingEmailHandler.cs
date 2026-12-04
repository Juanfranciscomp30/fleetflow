using FleetFlow.Modules.Notifications.Email;
using FleetFlow.Modules.Routes.Contracts.Tracking;
using FleetFlow.Modules.Routes.Contracts.Trips;
using FleetFlow.SharedKernel.Messaging;

namespace FleetFlow.Modules.Notifications.Routes;

/// <summary>
/// Avisa a la familia por correo cuando su hijo sube o baja del autobús (spec 021, CA-8).
/// Llega por el Outbox de Routes; si la familia no lo ha pedido o no hay correo, no hace nada.
/// </summary>
internal sealed class PassengerBoardingEmailHandler(IEmailSender sender) : IIntegrationEventHandler<PassengerBoardingChangedIntegrationEvent>
{
    private static readonly TimeZoneInfo Madrid = TimeZoneInfo.FindSystemTimeZoneById("Europe/Madrid");

    public async Task HandleAsync(PassengerBoardingChangedIntegrationEvent integrationEvent, CancellationToken ct)
    {
        if (!integrationEvent.NotifyBoarding || string.IsNullOrWhiteSpace(integrationEvent.FamilyEmail))
        {
            return;
        }

        var time = TimeZoneInfo.ConvertTime(integrationEvent.At, Madrid).ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture);
        var name = integrationEvent.PassengerFirstName;
        var (subject, text) = integrationEvent.Kind == PassengerTripStates.Boarded
            ? ($"{name} ha subido al autobús", $"{name} ha subido al autobús a las {time}.")
            : ($"{name} ha bajado del autobús", $"{name} ha bajado del autobús a las {time}.");

        var body = $"""
            Hola:

            {text}

            Puedes seguir el viaje desde el enlace que te dio la empresa de transporte.

            Un saludo.
            """;

        await sender.SendAsync(new EmailMessage(integrationEvent.FamilyEmail, subject, body, []), ct);
    }
}
