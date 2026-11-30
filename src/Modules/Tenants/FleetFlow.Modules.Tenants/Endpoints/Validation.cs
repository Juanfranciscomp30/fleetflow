using System.ComponentModel.DataAnnotations;
using FleetFlow.Modules.Tenants.Domain;
using Microsoft.AspNetCore.Identity;
using Npgsql;

namespace FleetFlow.Modules.Tenants.Endpoints;

/// <summary>Acumula errores de validación por campo (nombres en camelCase, como en el JSON).</summary>
internal sealed class ValidationErrors
{
    private static readonly EmailAddressAttribute EmailAttribute = new();
    private readonly Dictionary<string, List<string>> _errors = [];

    public bool HasErrors => _errors.Count > 0;

    public ValidationErrors Required(string field, string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            Add(field, "Es obligatorio.");
        }

        return this;
    }

    public ValidationErrors Email(string field, string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            Add(field, "Es obligatorio.");
        }
        else if (!EmailAttribute.IsValid(value.Trim()))
        {
            Add(field, "No es un email válido.");
        }

        return this;
    }

    public async Task<ValidationErrors> PasswordAsync(string field, string? value, UserManager<User> userManager)
    {
        if (string.IsNullOrEmpty(value))
        {
            Add(field, "Es obligatorio.");
            return this;
        }

        foreach (var validator in userManager.PasswordValidators)
        {
            var result = await validator.ValidateAsync(userManager, null!, value);
            foreach (var error in result.Errors)
            {
                Add(field, error.Description);
            }
        }

        return this;
    }

    public ValidationErrors Add(string field, string message)
    {
        if (!_errors.TryGetValue(field, out var messages))
        {
            _errors[field] = messages = [];
        }

        messages.Add(message);
        return this;
    }

    public Dictionary<string, string[]> ToDictionary() => _errors.ToDictionary(e => e.Key, e => e.Value.ToArray());
}

internal static class PostgresErrors
{
    /// <summary>Violación de índice único (23505) sobre el índice indicado.</summary>
    public static bool IsUniqueViolation(this Exception exception, string indexName) =>
        exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } pg
        && pg.ConstraintName == indexName;
}
