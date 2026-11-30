using System.Reflection;

namespace FleetFlow.ArchitectureTests;

/// <summary>Catálogo de módulos y sus ensamblados. Al añadir un módulo nuevo, se añade aquí.</summary>
public static class Modules
{
    public sealed record ModuleAssemblies(string Name, Assembly Implementation, Assembly Contracts)
    {
        public override string ToString() => Name;
    }

    public static readonly IReadOnlyList<ModuleAssemblies> All =
    [
        new("Tenants", typeof(FleetFlow.Modules.Tenants.AssemblyReference).Assembly, typeof(FleetFlow.Modules.Tenants.Contracts.AssemblyReference).Assembly),
        new("Fleet", typeof(FleetFlow.Modules.Fleet.AssemblyReference).Assembly, typeof(FleetFlow.Modules.Fleet.Contracts.AssemblyReference).Assembly),
        new("Routes", typeof(FleetFlow.Modules.Routes.AssemblyReference).Assembly, typeof(FleetFlow.Modules.Routes.Contracts.AssemblyReference).Assembly),
        new("Incidents", typeof(FleetFlow.Modules.Incidents.AssemblyReference).Assembly, typeof(FleetFlow.Modules.Incidents.Contracts.AssemblyReference).Assembly),
        new("Billing", typeof(FleetFlow.Modules.Billing.AssemblyReference).Assembly, typeof(FleetFlow.Modules.Billing.Contracts.AssemblyReference).Assembly),
        new("Notifications", typeof(FleetFlow.Modules.Notifications.AssemblyReference).Assembly, typeof(FleetFlow.Modules.Notifications.Contracts.AssemblyReference).Assembly),
    ];

    public static ModuleAssemblies Get(string name) => All.Single(m => m.Name == name);

    /// <summary>
    /// Nombres completos de todos los tipos de los ensamblados dados.
    /// Se usan nombres de tipo (no prefijos de namespace) porque el namespace de los Contracts
    /// (FleetFlow.Modules.X.Contracts) empieza igual que el de la implementación (FleetFlow.Modules.X).
    /// </summary>
    public static string[] TypeNames(IEnumerable<Assembly> assemblies) =>
        assemblies
            .SelectMany(a => a.GetTypes())
            .Where(t => t.FullName is not null && !t.IsNested)
            .Select(t => t.FullName!)
            .Distinct()
            .ToArray();
}
