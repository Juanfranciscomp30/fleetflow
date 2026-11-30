namespace FleetFlow.Modules.Billing.IntegrationTests;

/// <summary>Reloj controlable: la facturación depende del mes en curso (solo se facturan meses cerrados).</summary>
public sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
{
    public DateTimeOffset Now { get; set; } = now;

    public override DateTimeOffset GetUtcNow() => Now;
}
