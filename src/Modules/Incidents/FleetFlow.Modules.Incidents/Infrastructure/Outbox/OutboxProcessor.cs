using System.Text.Json;

using FleetFlow.Modules.Incidents.Contracts;
using FleetFlow.Modules.Incidents.Infrastructure.Persistence;
using FleetFlow.SharedKernel.Messaging;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace FleetFlow.Modules.Incidents.Infrastructure.Outbox;

/// <summary>
/// Entrega los eventos del Outbox del módulo a los <see cref="IIntegrationEventHandler{TEvent}"/> registrados en el contenedor.
/// Revisa la tabla cada <c>Incidents:Outbox:PollIntervalMilliseconds</c> (2 s por defecto). Entrega "al menos una vez":
/// los consumidores deben ser idempotentes (usar <see cref="IIntegrationEvent.EventId"/>).
/// </summary>
internal sealed partial class OutboxProcessor(
    IServiceScopeFactory scopeFactory,
    IConfiguration configuration,
    TimeProvider timeProvider,
    ILogger<OutboxProcessor> logger) : BackgroundService
{
    private const int BatchSize = 20;

    /// <summary>Tipos de evento que publica el módulo. Explícito y sin reflexión: un evento nuevo se añade aquí.</summary>
    private static readonly Dictionary<string, Func<IServiceProvider, string, CancellationToken, Task>> Dispatchers = new()
    {
        [nameof(IncidentReportedIntegrationEvent)] = DispatchAsync<IncidentReportedIntegrationEvent>,
        [nameof(IncidentStatusChangedIntegrationEvent)] = DispatchAsync<IncidentStatusChangedIntegrationEvent>,
        [nameof(FamilyNoticeRequestedIntegrationEvent)] = DispatchAsync<FamilyNoticeRequestedIntegrationEvent>,
    };

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var interval = TimeSpan.FromMilliseconds(configuration.GetValue("Incidents:Outbox:PollIntervalMilliseconds", 2000));
        using var timer = new PeriodicTimer(interval, timeProvider);
        do
        {
            try
            {
                await ProcessBatchAsync(stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                LogBatchFailed(logger, ex);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    /// <summary>Procesa un lote. <c>FOR UPDATE SKIP LOCKED</c> permite varias instancias de la API sin entregar dos veces el mismo mensaje a la vez.</summary>
    internal async Task ProcessBatchAsync(CancellationToken ct)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IncidentsDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        var messages = await db.OutboxMessages
            .FromSql($"""
                SELECT * FROM incidents.outbox_messages
                WHERE "ProcessedAt" IS NULL AND "Attempts" < {OutboxMessage.MaxAttempts}
                ORDER BY "OccurredAt"
                LIMIT {BatchSize}
                FOR UPDATE SKIP LOCKED
                """)
            .ToListAsync(ct);

        foreach (var message in messages)
        {
            try
            {
                if (!Dispatchers.TryGetValue(message.Type, out var dispatch))
                {
                    throw new InvalidOperationException($"Tipo de evento desconocido en el Outbox: {message.Type}");
                }

                await dispatch(scope.ServiceProvider, message.Content, ct);
                message.MarkProcessed(timeProvider.GetUtcNow());
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                // Incluye el TaskCanceledException de un timeout del consumidor: solo el apagado de la API corta el lote.
                LogMessageFailed(logger, message.Id, message.Type, ex);
                message.MarkFailed(ex.Message);
            }
        }

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
    }

    private static async Task DispatchAsync<TEvent>(IServiceProvider services, string content, CancellationToken ct)
        where TEvent : IIntegrationEvent
    {
        var integrationEvent = JsonSerializer.Deserialize<TEvent>(content, JsonSerializerOptions.Web)
            ?? throw new InvalidOperationException($"Contenido vacío para {typeof(TEvent).Name}");

        foreach (var handler in services.GetServices<IIntegrationEventHandler<TEvent>>())
        {
            await handler.HandleAsync(integrationEvent, ct);
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Fallo al procesar el Outbox de Incidents")]
    private static partial void LogBatchFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Fallo al entregar el mensaje {MessageId} ({Type}) del Outbox")]
    private static partial void LogMessageFailed(ILogger logger, Guid messageId, string type, Exception exception);
}