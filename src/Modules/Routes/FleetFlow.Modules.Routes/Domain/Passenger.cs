using FleetFlow.SharedKernel.MultiTenancy;

namespace FleetFlow.Modules.Routes.Domain;

/// <summary>Pasajero de una ruta que sube en una de sus paradas. Baja lógica para conservar el histórico de viajes.</summary>
public sealed class Passenger : ITenantOwned
{
    private Passenger()
    {
    }

    public Guid Id { get; private set; }

    public Guid TenantId { get; private set; }

    public Guid RouteId { get; private set; }

    public Guid StopId { get; private set; }

    public string FullName { get; private set; } = string.Empty;

    public DateTimeOffset? DeletedAt { get; private set; }

    public static Passenger Create(Guid tenantId, Guid routeId, Guid stopId, string fullName) => new()
    {
        Id = Guid.CreateVersion7(),
        TenantId = tenantId,
        RouteId = routeId,
        StopId = stopId,
        FullName = fullName.Trim(),
    };

    public void Update(Guid stopId, string fullName)
    {
        StopId = stopId;
        FullName = fullName.Trim();
    }

    public void Delete(DateTimeOffset now) => DeletedAt ??= now;
}
