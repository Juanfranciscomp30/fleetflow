using FleetFlow.SharedKernel.MultiTenancy;

namespace FleetFlow.Modules.Routes.Domain;

/// <summary>Ruta de una empresa: paradas ordenadas, vehículo y conductor asignados. Baja lógica con <see cref="DeletedAt"/>.</summary>
public sealed class Route : ITenantOwned
{
    private readonly List<Stop> _stops = [];

    private Route()
    {
    }

    public Guid Id { get; private set; }

    public Guid TenantId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    /// <summary>Nombre en mayúsculas: el índice único lo usa para no distinguir mayúsculas.</summary>
    public string NormalizedName { get; private set; } = string.Empty;

    /// <summary>Vehículo del módulo Fleet.</summary>
    public Guid? VehicleId { get; private set; }

    /// <summary>Usuario con rol Driver (claim <c>sub</c>).</summary>
    public Guid? DriverId { get; private set; }

    public DateTimeOffset? DeletedAt { get; private set; }

    /// <summary>Versión de la fila (columna de sistema <c>xmin</c> de PostgreSQL). Cambia en cada guardado.</summary>
    public uint Version { get; private set; }

    public IReadOnlyList<Stop> Stops => _stops;

    public static string Normalize(string name) => name.Trim().ToUpperInvariant();

    public static Route Create(Guid tenantId, string name, IReadOnlyList<StopData> stops)
    {
        var route = new Route { Id = Guid.CreateVersion7(), TenantId = tenantId };
        route.Rename(name);
        route.ReplaceStops(stops);
        return route;
    }

    public void Update(string name, IReadOnlyList<StopData> stops)
    {
        Rename(name);
        ReplaceStops(stops);
    }

    public void Assign(Guid? vehicleId, Guid? driverId)
    {
        VehicleId = vehicleId;
        DriverId = driverId;
    }

    public void Delete(DateTimeOffset now) => DeletedAt ??= now;

    private void Rename(string name)
    {
        Name = name.Trim();
        NormalizedName = Normalize(name);
    }

    /// <summary>
    /// Deja exactamente las paradas recibidas, en ese orden. Las que llegan con el Id de una parada existente
    /// se actualizan (conservan su Id); el resto son nuevas; las que no llegan se eliminan.
    /// </summary>
    private void ReplaceStops(IReadOnlyList<StopData> stops)
    {
        var existing = _stops.ToDictionary(s => s.Id);
        _stops.Clear();

        for (var i = 0; i < stops.Count; i++)
        {
            var data = stops[i];
            var order = i + 1;
            if (data.Id is { } id && existing.Remove(id, out var stop))
            {
                stop.Update(order, data);
            }
            else
            {
                stop = Stop.Create(Id, order, data);
            }

            _stops.Add(stop);
        }
    }
}

/// <summary>Datos de una parada ya validados.</summary>
public sealed record StopData(string Name, double Latitude, double Longitude, TimeOnly? ScheduledTime, Guid? Id);
