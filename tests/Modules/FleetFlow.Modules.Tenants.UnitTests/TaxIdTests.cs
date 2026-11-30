using FleetFlow.Modules.Tenants.Domain;

namespace FleetFlow.Modules.Tenants.UnitTests;

/// <summary>Spec 01 · CA-04 (formato del CIF): letra de tipo de sociedad, 7 dígitos y carácter de control.</summary>
public sealed class TaxIdTests
{
    [Theory]
    [InlineData("B12345678")]
    [InlineData("A58818501")]
    [InlineData("Q2826000H")]
    [InlineData("b12345678")]
    [InlineData(" B12345678 ")]
    public void CA04_acepta_cif_con_formato_valido(string value)
    {
        Assert.True(TaxId.IsValid(value));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("12345678Z")]
    [InlineData("B1234567")]
    [InlineData("B123456789")]
    [InlineData("I12345678")]
    [InlineData("B1234567K")]
    [InlineData("B12-45678")]
    public void CA04_rechaza_cif_con_formato_no_valido(string? value)
    {
        Assert.False(TaxId.IsValid(value));
    }
}
