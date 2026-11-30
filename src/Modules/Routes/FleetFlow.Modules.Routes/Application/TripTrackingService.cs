namespace FleetFlow.Modules.Routes.Application;

/// <summary>Un paso del simulador GPS (spec 005). Esqueleto para los tests en rojo.</summary>
public sealed class TripTrackingService
{
    public Task<int> TickAsync(DateTimeOffset now, CancellationToken ct) => throw new NotImplementedException();
}
