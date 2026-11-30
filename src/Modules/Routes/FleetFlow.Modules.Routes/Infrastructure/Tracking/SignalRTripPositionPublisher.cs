using FleetFlow.Modules.Routes.Application;
using FleetFlow.Modules.Routes.Contracts.Tracking;
using Microsoft.AspNetCore.SignalR;

namespace FleetFlow.Modules.Routes.Infrastructure.Tracking;

/// <summary>Publica por SignalR al grupo de la empresa. Con Redis como backplane llega a todas las instancias.</summary>
internal sealed class SignalRTripPositionPublisher(IHubContext<TrackingHub> hub) : ITripPositionPublisher
{
    public Task PublishAsync(Guid tenantId, TripPositionDto position, CancellationToken ct) =>
        hub.Clients.Group(TrackingHub.GroupFor(tenantId)).SendAsync(TrackingHubContract.PositionUpdated, position, ct);
}
