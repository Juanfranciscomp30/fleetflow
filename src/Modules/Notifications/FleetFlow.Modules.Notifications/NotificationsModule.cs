using FleetFlow.Modules.Billing.Contracts.Invoices;
using FleetFlow.Modules.Billing.Contracts.Quotes;
using FleetFlow.Modules.Fleet.Contracts.Documents;
using FleetFlow.Modules.Incidents.Contracts;
using FleetFlow.Modules.Notifications.Billing;
using FleetFlow.Modules.Notifications.Email;
using FleetFlow.Modules.Notifications.Routes;
using FleetFlow.Modules.Routes.Contracts.Tracking;
using FleetFlow.Modules.Notifications.Fleet;
using FleetFlow.SharedKernel.Messaging;
using FleetFlow.SharedKernel.Modules;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FleetFlow.Modules.Notifications;

/// <summary>Punto de entrada del módulo Notifications: correos a partir de eventos de integración de otros módulos.</summary>
public sealed class NotificationsModule : IModule
{
    public string Name => "notifications";

    public void Register(IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<SmtpOptions>().Bind(configuration.GetSection(SmtpOptions.Section));
        services.AddScoped<IEmailSender, SmtpEmailSender>();

        // Manejadores de eventos que llegan por el Outbox de otros módulos.
        services.AddScoped<IIntegrationEventHandler<InvoiceIssuedIntegrationEvent>, InvoiceIssuedEmailHandler>();
        services.AddScoped<IIntegrationEventHandler<PassengerBoardingChangedIntegrationEvent>, PassengerBoardingEmailHandler>();
        services.AddScoped<IIntegrationEventHandler<QuoteSentIntegrationEvent>, QuoteSentEmailHandler>();
        services.AddScoped<IIntegrationEventHandler<ComplianceDocumentsExpiringIntegrationEvent>, ComplianceDocumentsExpiringEmailHandler>();
        services.AddScoped<IIntegrationEventHandler<FamilyNoticeRequestedIntegrationEvent>, FamilyNoticeEmailHandler>();
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/notifications").WithTags("Notifications");
        group.MapGet("/ping", () => TypedResults.Ok(new { module = Name, status = "ok" }));
    }
}