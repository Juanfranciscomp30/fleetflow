using FleetFlow.Modules.Tenants.Contracts;
using FleetFlow.Modules.Tenants.Domain;
using FleetFlow.Modules.Tenants.Infrastructure;
using FleetFlow.SharedKernel.MultiTenancy;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;

namespace FleetFlow.Modules.Tenants.Endpoints;

/// <summary>Registro público de empresas (CA-01 a CA-04).</summary>
internal static class TenantEndpoints
{
    public static void MapTenantEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/api/tenants", RegisterAsync)
            .WithTags("Tenants")
            .AllowAnonymous();
    }

    private static async Task<Results<Created<RegisterTenantResponse>, ValidationProblem, ProblemHttpResult>> RegisterAsync(
        RegisterTenantRequest request,
        TenantsDbContext db,
        UserManager<User> userManager,
        TenantContext tenantContext,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        // Registrar otra empresa con una sesión abierta mezclaría dos tenants en la misma petición.
        if (tenantContext.TenantId is not null)
        {
            return TypedResults.Problem(statusCode: StatusCodes.Status400BadRequest, title: "Sesión iniciada",
                detail: "Para registrar una empresa nueva, hazlo sin haber iniciado sesión.");
        }

        var errors = new ValidationErrors()
            .Required("companyName", request.CompanyName)
            .Required("adminFullName", request.AdminFullName)
            .Email("adminEmail", request.AdminEmail);
        if (!TaxId.IsValid(request.TaxId))
        {
            errors.Add("taxId", "No es un CIF con formato válido (p. ej. B12345678).");
        }

        await errors.PasswordAsync("adminPassword", request.AdminPassword, userManager);
        if (errors.HasErrors)
        {
            return TypedResults.ValidationProblem(errors.ToDictionary());
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var tenant = Tenant.Create(request.CompanyName!, request.TaxId!, timeProvider.GetUtcNow());
        db.Tenants.Add(tenant);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation(TenantsDbContext.TaxIdIndex))
        {
            return TaxIdConflict();
        }

        // Flujo anónimo: la empresa recién creada pasa a ser la de esta petición, para que el interceptor
        // asigne su TenantId al administrador.
        tenantContext.UseTenant(tenant.Id);
        var admin = User.Create(request.AdminEmail!, request.AdminFullName!, Roles.Admin);
        IdentityResult result;
        try
        {
            result = await userManager.CreateAsync(admin, request.AdminPassword!);
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation(TenantsDbContext.EmailIndex) || ex.IsUniqueViolation(TenantsDbContext.UserNameIndex))
        {
            return EmailConflict();
        }

        if (!result.Succeeded)
        {
            return result.IsDuplicate()
                ? EmailConflict()
                : TypedResults.ValidationProblem(result.ToFieldErrors("adminEmail", "adminPassword"));
        }

        await transaction.CommitAsync(cancellationToken);
        return TypedResults.Created($"/api/tenants/{tenant.Id}", new RegisterTenantResponse(tenant.Id, admin.Id));
    }

    private static ProblemHttpResult TaxIdConflict() =>
        TypedResults.Problem(statusCode: StatusCodes.Status409Conflict, title: "CIF ya registrado",
            detail: "Ya existe una empresa con ese CIF.");

    internal static ProblemHttpResult EmailConflict() =>
        TypedResults.Problem(statusCode: StatusCodes.Status409Conflict, title: "Email ya registrado",
            detail: "Ya existe un usuario con ese email.");
}
