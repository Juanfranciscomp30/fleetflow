namespace FleetFlow.Modules.Routes.Application;

/// <summary>Configuración del simulador GPS (sección <c>Routes:Simulation</c>).</summary>
public sealed class RouteSimulationOptions
{
    public const string Section = "Routes:Simulation";

    /// <summary>Sin valor, el simulador corre salvo en el entorno Testing (los tests de otros módulos no lo necesitan).</summary>
    public bool? Enabled { get; set; }

    public int IntervalSeconds { get; set; } = 3;

    public double SpeedKmh { get; set; } = 40;
}
