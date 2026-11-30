using FleetFlow.Modules.Billing.Api;
using FleetFlow.Modules.Billing.Application;
using FleetFlow.Modules.Billing.Contracts.Invoices;
using FleetFlow.Modules.Billing.Infrastructure;
using FleetFlow.Modules.Billing.Infrastructure.Persistence;
using FleetFlow.SharedKernel.Messaging;
using FleetFlow.SharedKernel.Modules;
using FleetFlow.SharedKernel.MultiTenancy;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

using Npgsql;

namespace FleetFlow.Modules.Billing;

/// <summary>Punto de entrada del módulo Billing: facturación mensual, PDF y Outbox de facturas emitidas (spec 004).</summary>
public sealed class BillingModule : IModule
{
    /// <summary>Admin u Office con empresa: clientes y facturas.</summary>
    public const string ReadPolicy = "billing:read";

    /// <summary>Solo Admin con empresa: datos fiscales y lanzar la facturación.</summary>
    public const string AdminPolicy = "billing:admin";

    internal const string MigrationsHistoryTable = "__EFMigrationsHistory";

    public string Name => "billing";

    public void Register(IServiceCollection services, IConfiguration configuration)
    {
        services.AddHttpContextAccessor();
        services.TryAddScoped<ITenantContext, HttpTenantContext>();
        services.TryAddSingleton(TimeProvider.System);

        services.AddDbContext<BillingDbContext>((sp, options) =>
            options.UseNpgsql(
                sp.GetRequiredService<NpgsqlDataSource>(),
                npgsql => npgsql.MigrationsHistoryTable(MigrationsHistoryTable, BillingDbContext.Schema)));

        // Orden importante: primero las migraciones, luego el job y el procesador del Outbox.
        services.AddHostedService<BillingMigrationsHostedService>();
        services.AddHostedService<BillingJobsRegistration>();
        services.AddHostedService<OutboxProcessor<BillingDbContext>>();

        services.AddScoped<BillingProfileService>();
        services.AddScoped<CustomerService>();
        services.AddScoped<InvoiceService>();
        services.AddScoped<InvoiceGenerator>();
        services.AddScoped<IInvoiceDocuments, InvoiceDocuments>();
        services.AddTransient<MonthlyInvoicingJob>();

        services.AddAuthorizationBuilder()
            .AddPolicy(ReadPolicy, policy => policy
                .RequireAuthenticatedUser()
                .RequireRole(BillingRoles.Admin, BillingRoles.Office)
                .RequireAssertion(context => HttpTenantContext.TryGetTenantId(context.User, out _)))
            .AddPolicy(AdminPolicy, policy => policy
                .RequireAuthenticatedUser()
                .RequireRole(BillingRoles.Admin)
                .RequireAssertion(context => HttpTenantContext.TryGetTenantId(context.User, out _)));
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/billing").WithTags("Billing");
        group.MapGet("/ping", () => TypedResults.Ok(new { module = Name, status = "ok" }));
        group.MapBillingEndpoints();
    }
}
