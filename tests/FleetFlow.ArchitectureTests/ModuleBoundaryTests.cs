using NetArchTest.Rules;

namespace FleetFlow.ArchitectureTests;

/// <summary>Spec 000 · Reglas de dependencia del monolito modular (docs/specs/000-arquitectura-modular.md).</summary>
public class ModuleBoundaryTests
{
    public static TheoryData<string> ModuleNames => new(Modules.All.Select(m => m.Name));

    [Theory]
    [MemberData(nameof(ModuleNames))]
    public void CA1_un_modulo_no_depende_de_la_implementacion_de_otro_modulo(string moduleName)
    {
        var module = Modules.Get(moduleName);
        var otherImplementations = Modules.All.Where(m => m != module).Select(m => m.Implementation);

        var result = Types.InAssembly(module.Implementation)
            .ShouldNot()
            .HaveDependencyOnAny(Modules.TypeNames(otherImplementations))
            .GetResult();

        Assert.True(result.IsSuccessful, Failure($"El módulo {moduleName} usa la implementación de otro módulo; usa su .Contracts.", result));
    }

    [Fact]
    public void CA2_un_modulo_puede_depender_de_los_contracts_de_otro_modulo()
    {
        // La regla de CA-1 solo prohíbe tipos de implementación: los Contracts quedan fuera de la lista prohibida.
        var forbiddenForFleet = Modules.TypeNames(Modules.All.Where(m => m.Name != "Fleet").Select(m => m.Implementation));
        var tenantsContractType = typeof(FleetFlow.Modules.Tenants.Contracts.AssemblyReference).FullName!;

        Assert.DoesNotContain(tenantsContractType, forbiddenForFleet);
    }

    [Theory]
    [MemberData(nameof(ModuleNames))]
    public void CA3_los_contracts_no_dependen_de_ninguna_implementacion(string moduleName)
    {
        var module = Modules.Get(moduleName);

        var result = Types.InAssembly(module.Contracts)
            .ShouldNot()
            .HaveDependencyOnAny(Modules.TypeNames(Modules.All.Select(m => m.Implementation)))
            .GetResult();

        Assert.True(result.IsSuccessful, Failure($"Los Contracts de {moduleName} dependen de una implementación.", result));
    }

    [Fact]
    public void CA4_el_shared_kernel_no_depende_de_ningun_modulo()
    {
        var result = Types.InAssembly(typeof(FleetFlow.SharedKernel.AssemblyReference).Assembly)
            .ShouldNot()
            .HaveDependencyOn("FleetFlow.Modules")
            .GetResult();

        Assert.True(result.IsSuccessful, Failure("El SharedKernel depende de un módulo.", result));
    }

    [Theory]
    [MemberData(nameof(ModuleNames))]
    public void CA5_ningun_modulo_referencia_el_ensamblado_de_implementacion_de_otro(string moduleName)
    {
        var module = Modules.Get(moduleName);
        var otherImplementationNames = Modules.All
            .Where(m => m != module)
            .Select(m => m.Implementation.GetName().Name)
            .ToHashSet();

        var offending = module.Implementation.GetReferencedAssemblies()
            .Select(a => a.Name)
            .Where(otherImplementationNames.Contains)
            .ToList();

        Assert.True(offending.Count == 0, $"El módulo {moduleName} referencia: {string.Join(", ", offending)}. Referencia su .Contracts.");
    }

    private static string Failure(string message, TestResult result) =>
        $"{message} Tipos infractores: {string.Join(", ", result.FailingTypeNames ?? [])}";
}
