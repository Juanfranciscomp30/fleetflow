using System.Globalization;
using System.Text;

using FleetFlow.Modules.Fleet.Contracts.Documents;
using FleetFlow.Modules.Notifications.Email;
using FleetFlow.Modules.Tenants.Contracts;
using FleetFlow.SharedKernel.Messaging;

namespace FleetFlow.Modules.Notifications.Fleet;

/// <summary>
/// Aviso diario de caducidades (spec 022, CA-6): un único correo, con los Admin de la empresa en copia oculta, con todos los
/// documentos que caducan dentro de 30, 7 o 0 días. Llega por el Outbox de Fleet; los Admin y los nombres de
/// los conductores se piden a Tenants por su contrato <see cref="ITenantUserDirectory"/>.
/// </summary>
internal sealed class ComplianceDocumentsExpiringEmailHandler(ITenantUserDirectory users, IEmailSender sender)
    : IIntegrationEventHandler<ComplianceDocumentsExpiringIntegrationEvent>
{
    private static readonly CultureInfo Spanish = CultureInfo.GetCultureInfo("es-ES");

    private static readonly Dictionary<ComplianceDocumentType, string> TypeNames = new()
    {
        [ComplianceDocumentType.Itv] = "ITV",
        [ComplianceDocumentType.Insurance] = "Seguro",
        [ComplianceDocumentType.Tachograph] = "Tacógrafo",
        [ComplianceDocumentType.DrivingLicence] = "Carnet de conducir",
        [ComplianceDocumentType.Cap] = "CAP",
        [ComplianceDocumentType.TachographCard] = "Tarjeta de tacógrafo",
        [ComplianceDocumentType.MedicalCheck] = "Reconocimiento médico",
    };

    public async Task HandleAsync(ComplianceDocumentsExpiringIntegrationEvent integrationEvent, CancellationToken ct)
    {
        if (integrationEvent.Documents.Count == 0)
        {
            return;
        }

        var admins = await users.ListByRoleAsync(integrationEvent.TenantId, Roles.Admin, ct);
        if (admins.Count == 0)
        {
            return;
        }

        var drivers = (await users.ListByRoleAsync(integrationEvent.TenantId, Roles.Driver, ct)).ToDictionary(u => u.Id, u => u.FullName);
        var body = BuildBody(integrationEvent, drivers);
        var subject = integrationEvent.Documents.Count == 1
            ? "FleetFlow: 1 documento por renovar"
            : $"FleetFlow: {integrationEvent.Documents.Count} documentos por renovar";

        // Un solo envío con todos los Admin en copia oculta: si el SMTP falla y el Outbox reintenta, nadie lo recibe
        // dos veces (con un envío por Admin, los que ya lo tenían lo recibirían de nuevo), y no ven los correos de los demás.
        await sender.SendAsync(new EmailMessage(null, subject, $"Hola:\n\n{body}", [], admins.Select(a => a.Email).ToList()), ct);
    }

    private static string BuildBody(ComplianceDocumentsExpiringIntegrationEvent integrationEvent, Dictionary<Guid, string> drivers)
    {
        var text = new StringBuilder();
        text.AppendLine("Estos documentos de tu flota caducan pronto:");
        text.AppendLine();
        foreach (var document in integrationEvent.Documents.OrderBy(d => d.ExpiresOn))
        {
            var holder = document.VehiclePlate is { } plate
                ? $"vehículo {plate}"
                : document.DriverUserId is { } driverId && drivers.TryGetValue(driverId, out var name)
                    ? $"conductor {name}"
                    : "conductor";
            var reference = document.Reference is { } r ? $" ({r})" : string.Empty;
            var when = document.DaysLeft switch
            {
                0 => "caduca hoy",
                1 => "caduca mañana",
                var days => $"caduca en {days} días",
            };

            text.AppendLine(CultureInfo.InvariantCulture, $"- {TypeNames.GetValueOrDefault(document.Type, document.Type.ToString())}{reference} del {holder}: {when}, el {document.ExpiresOn.ToString("dd/MM/yyyy", Spanish)}.");
        }

        text.AppendLine();
        text.AppendLine("Renuévalos en FleetFlow editando su fecha de caducidad.");
        return text.ToString();
    }
}
