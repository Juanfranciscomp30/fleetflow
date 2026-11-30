namespace FleetFlow.Modules.Routes.Application;

/// <summary>Configuración del simulador GPS (sección <c>Routes:Simulation</c>).</summary>
public sealed class RouteSimulationOptions
{
    public const string Section = "Routes:Simulation";

    public bool Enabled { get; set; } = true;

    public int IntervalSeconds { get; set; } = 3;

    public double SpeedKmh { get; set; } = 40;
}
