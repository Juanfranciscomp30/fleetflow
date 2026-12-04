namespace FleetFlow.Modules.Fleet.IntegrationTests;

/// <summary>Reloj controlable: el semáforo de caducidades depende de la fecha de hoy en Madrid (spec 022).</summary>
public sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
{
    public DateTimeOffset Now { get; set; } = now;

    public override DateTimeOffset GetUtcNow() => Now;
}
