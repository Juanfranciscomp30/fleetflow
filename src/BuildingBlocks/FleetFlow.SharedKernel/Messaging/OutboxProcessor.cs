using System.Reflection;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace FleetFlow.SharedKernel.Messaging;

/// <summary>
/// Entrega los eventos del Outbox de un módulo a los <see cref="IIntegrationEventHandler{TEvent}"/> registrados.
/// Sondea la tabla cada <c>Outbox:PollingIntervalMilliseconds</c> (2 s por defecto). Si un manejador falla,
/// guarda el error y lo reintenta en la siguiente pasada, hasta <see cref="OutboxMessage.MaxAttempts"/> veces.
/// </summary>
/// <remarks>Entrega "al menos una vez": los manejadores deben tolerar recibir el mismo evento dos veces.</remarks>
public sealed class OutboxProcessor<TContext>(
    IServiceScopeFactory scopeFactory,
    IConfiguration configuration,
    TimeProvider timeProvider,
    ILogger<OutboxProcessor<TContext>> logger) : BackgroundService
    where TContext : DbContext
{
    private const int BatchSize = 20;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var interval = TimeSpan.FromMilliseconds(configuration.GetValue("Outbox:PollingIntervalMilliseconds", 2000));

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ProcessPendingAsync(stoppingToken);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                logger.LogError(e, "Error procesando el Outbox de {Context}", typeof(TContext).Name);
            }

            try
            {
                await Task.Delay(interval, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }

    /// <summary>Procesa un lote de mensajes pendientes. Devuelve cuántos se han entregado.</summary>
    public async Task<int> ProcessPendingAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TContext>();

        // Con varias instancias de la API, cada una se queda con un lote distinto: FOR UPDATE SKIP LOCKED
        // bloquea las filas hasta el commit y las demás instancias se las saltan (no se envía un correo dos veces).
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var entity = db.Model.FindEntityType(typeof(OutboxMessage))
            ?? throw new InvalidOperationException($"{typeof(TContext).Name} no tiene Outbox (llama a AddOutbox en OnModelCreating).");
        var table = $"\"{entity.GetSchema() ?? entity.Model.GetDefaultSchema() ?? "public"}\".\"{entity.GetTableName()}\"";

        // Sin datos del usuario: el nombre de la tabla sale del modelo de EF y el resto son constantes.
        var sql = $"SELECT * FROM {table} WHERE processed_at IS NULL AND attempts < {OutboxMessage.MaxAttempts} "
            + $"ORDER BY occurred_at LIMIT {BatchSize} FOR UPDATE SKIP LOCKED";
        var messages = await db.Set<OutboxMessage>().FromSqlRaw(sql).ToListAsync(cancellationToken);

        var delivered = 0;
        foreach (var message in messages)
        {
            try
            {
                await DispatchAsync(scope.ServiceProvider, message, cancellationToken);
                message.MarkProcessed(timeProvider.GetUtcNow());
                delivered++;
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                logger.LogWarning(e, "No se pudo entregar el evento {Type} ({Id}), intento {Attempt}", message.Type, message.Id, message.Attempts + 1);
                message.MarkFailed(e.Message);
            }

            await db.SaveChangesAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return delivered;
    }

    private static async Task DispatchAsync(IServiceProvider services, OutboxMessage message, CancellationToken cancellationToken)
    {
        var eventType = System.Type.GetType(message.Type, throwOnError: true)!;
        var integrationEvent = JsonSerializer.Deserialize(message.Content, eventType, OutboxMessage.JsonOptions)
            ?? throw new InvalidOperationException($"El evento {message.Id} está vacío.");

        var handlerType = typeof(IIntegrationEventHandler<>).MakeGenericType(eventType);
        var handle = handlerType.GetMethod(nameof(IIntegrationEventHandler<IIntegrationEvent>.HandleAsync))!;

        foreach (var handler in services.GetServices(handlerType))
        {
            await (Task)handle.Invoke(handler, BindingFlags.DoNotWrapExceptions, binder: null, [integrationEvent, cancellationToken], culture: null)!;
        }
    }
}
