namespace FleetFlow.Modules.Routes.Contracts.Tracking;

/// <summary>
/// Familia a la que avisar (spec 025). <paramref name="TrackingPath"/> es el enlace de seguimiento activo del pasajero
/// (<c>/seguimiento/{token}</c>), o null si no tiene o no se puede reconstruir.
/// </summary>
public sealed record FamilyContactDto(Guid PassengerId, string Email, string? TrackingPath);

/// <summary>Familias con correo de los pasajeros activos de una ruta.</summary>
public sealed record RouteFamilyContactsDto(Guid RouteId, string RouteName, IReadOnlyList<FamilyContactDto> Contacts);

/// <summary>
/// Contactos de las familias de una ruta (spec 025). Recibe la empresa de forma explícita porque también se usa
/// desde los manejadores del Outbox, que no tienen petición HTTP ni JWT.
/// </summary>
public interface IFamilyContactDirectory
{
    /// <summary>Null si la ruta no existe en esa empresa (o está dada de baja).</summary>
    Task<RouteFamilyContactsDto?> GetAsync(Guid tenantId, Guid routeId, CancellationToken ct);
}
