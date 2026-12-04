using FleetFlow.Modules.Fleet.Contracts.Documents;

namespace FleetFlow.Modules.Fleet.Application;

internal enum ComplianceDocumentFailure
{
    None,
    Invalid,
    NotFound,
    Duplicate,
}

/// <summary>Resultado de un caso de uso de documentos. Los endpoints lo traducen a códigos HTTP.</summary>
internal sealed record ComplianceDocumentResult(
    ComplianceDocumentFailure Failure,
    ComplianceDocumentDto? Document = null,
    Dictionary<string, string[]>? Errors = null)
{
    public static ComplianceDocumentResult Ok(ComplianceDocumentDto document) => new(ComplianceDocumentFailure.None, document);

    public static ComplianceDocumentResult Invalid(Dictionary<string, string[]> errors) => new(ComplianceDocumentFailure.Invalid, Errors: errors);

    public static readonly ComplianceDocumentResult NotFound = new(ComplianceDocumentFailure.NotFound);

    public static readonly ComplianceDocumentResult Duplicate = new(ComplianceDocumentFailure.Duplicate);
}
