using FleetFlow.SharedKernel.MultiTenancy;

namespace FleetFlow.Modules.Fleet.Domain;

/// <summary>Vehículo de la flota de una empresa. La baja es lógica (<see cref="DeletedAt"/>) para conservar el histórico.</summary>
public sealed class Vehicle : ITenantOwned
{
    private Vehicle()
    {
    }

    public Guid Id { get; private set; }

    public Guid TenantId { get; private set; }

    /// <summary>Matrícula normalizada (ver <see cref="Domain.Plate.Normalize"/>).</summary>
    public string Plate { get; private set; } = string.Empty;

    public string Brand { get; private set; } = string.Empty;

    public string Model { get; private set; } = string.Empty;

    public int Seats { get; private set; }

    /// <summary>Plazas para silla de ruedas (spec 026). 0 = no adaptado.</summary>
    public int WheelchairSpaces { get; private set; }

    public DateTimeOffset? DeletedAt { get; private set; }

    public static Vehicle Create(Guid tenantId, string plate, string brand, string model, int seats, int wheelchairSpaces = 0) => new()
    {
        Id = Guid.CreateVersion7(),
        TenantId = tenantId,
        Plate = Domain.Plate.Normalize(plate),
        Brand = brand.Trim(),
        Model = model.Trim(),
        Seats = seats,
        WheelchairSpaces = wheelchairSpaces,
    };

    public void Update(string plate, string brand, string model, int seats, int wheelchairSpaces = 0)
    {
        Plate = Domain.Plate.Normalize(plate);
        Brand = brand.Trim();
        Model = model.Trim();
        Seats = seats;
        WheelchairSpaces = wheelchairSpaces;
    }

    public void Delete(DateTimeOffset now) => DeletedAt ??= now;
}
