using FleetFlow.Modules.Routes.Contracts.Tracking;

namespace FleetFlow.Modules.Routes.Application;

/// <summary>Envía una posición a los usuarios de una empresa (SignalR en producción).</summary>
public interface ITripPositionPublisher
{
    Task PublishAsync(Guid tenantId, TripPositionDto position, CancellationToken ct);
}
