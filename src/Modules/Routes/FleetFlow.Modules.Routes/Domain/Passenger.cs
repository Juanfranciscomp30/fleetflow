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

    /// <summary>Correo de la familia (spec 021). Opcional.</summary>
    public string? FamilyEmail { get; private set; }

    /// <summary>Avisar a la familia por correo al subir y bajar (spec 021).</summary>
    public bool NotifyBoarding { get; private set; }

    /// <summary>Va en silla de ruedas y necesita una plaza adaptada en el vehículo (spec 026).</summary>
    public bool NeedsWheelchairSpace { get; private set; }

    /// <summary>Nombre de pila: lo único que ve la familia en la página pública (spec 021, CA-9).</summary>
    public string FirstName => FullName.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? string.Empty;

    public static Passenger Create(Guid tenantId, Guid routeId, Guid stopId, string fullName, bool needsWheelchairSpace = false) => new()
    {
        Id = Guid.CreateVersion7(),
        TenantId = tenantId,
        RouteId = routeId,
        StopId = stopId,
        FullName = fullName.Trim(),
        NeedsWheelchairSpace = needsWheelchairSpace,
    };

    public void Update(Guid stopId, string fullName, bool needsWheelchairSpace = false)
    {
        StopId = stopId;
        FullName = fullName.Trim();
        NeedsWheelchairSpace = needsWheelchairSpace;
    }

    public void SetFamilyContact(string? email, bool notifyBoarding)
    {
        FamilyEmail = string.IsNullOrWhiteSpace(email) ? null : email.Trim();
        NotifyBoarding = notifyBoarding;
    }

    public void Delete(DateTimeOffset now) => DeletedAt ??= now;
}
