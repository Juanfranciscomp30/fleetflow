using FleetFlow.SharedKernel.MultiTenancy;

namespace FleetFlow.Modules.Routes.Domain;

/// <summary>
/// Revisión de salida de un viaje (spec 023): los 8 puntos que el conductor comprueba antes de arrancar.
/// Una por viaje (la clave es el propio <see cref="TripId"/>); se guarda en la misma transacción que el viaje.
/// </summary>
public sealed class TripInspection : ITenantOwned
{
    private readonly List<TripInspectionItem> _items = [];

    private TripInspection()
    {
    }

    public Guid TripId { get; private set; }

    public Guid TenantId { get; private set; }

    /// <summary>Usuario que envió la revisión (el conductor; o quien iniciara el viaje si la oficina la envió).</summary>
    public Guid DriverId { get; private set; }

    public Guid? VehicleId { get; private set; }

    public DateTimeOffset SubmittedAt { get; private set; }

    /// <summary>Los 8 puntos, guardados como jsonb.</summary>
    public IReadOnlyList<TripInspectionItem> Items => _items;

    public bool HasFailures => _items.Exists(i => !i.Ok);

    public static TripInspection Submit(Trip trip, Guid driverId, IEnumerable<TripInspectionItem> items, DateTimeOffset now)
    {
        var inspection = new TripInspection
        {
            TripId = trip.Id,
            TenantId = trip.TenantId,
            DriverId = driverId,
            VehicleId = trip.VehicleId,
            SubmittedAt = now,
        };
        inspection._items.AddRange(items);
        return inspection;
    }
}

/// <summary>Un punto revisado. <see cref="Note"/> solo cuando no está OK.</summary>
public sealed class TripInspectionItem
{
    private TripInspectionItem()
    {
    }

    public TripInspectionItem(string key, bool ok, string? note)
    {
        Key = key;
        Ok = ok;
        Note = note;
    }

    public string Key { get; private set; } = string.Empty;

    public bool Ok { get; private set; }

    public string? Note { get; private set; }
}
