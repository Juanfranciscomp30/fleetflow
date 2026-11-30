using FleetFlow.Modules.Tenants.Contracts;
using FleetFlow.Modules.Tenants.Domain;
using FleetFlow.Modules.Tenants.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;

namespace FleetFlow.Modules.Tenants.Endpoints;

/// <summary>Usuarios de la propia empresa (CA-10 a CA-16). El filtro global limita todo a la empresa del JWT.</summary>
internal static class UserEndpoints
{
    public static void MapUserEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/users").WithTags("Users");

        group.MapPost("/", CreateAsync).RequireAuthorization(p => p.RequireRole(Roles.Admin));
        group.MapGet("/", ListAsync).RequireAuthorization(p => p.RequireRole(Roles.Admin, Roles.Office));
        group.MapGet("/{id:guid}", GetAsync).RequireAuthorization(p => p.RequireRole(Roles.Admin, Roles.Office));
    }

    private static async Task<Results<Created<CreateUserResponse>, ValidationProblem, ProblemHttpResult>> CreateAsync(
        CreateUserRequest request,
        UserManager<User> userManager)
    {
        var errors = new ValidationErrors()
            .Email("email", request.Email)
            .Required("fullName", request.FullName);
        if (request.Role is null || !User.ValidRoles.Contains(request.Role))
        {
            errors.Add("role", $"Rol no válido. Valores permitidos: {string.Join(", ", User.ValidRoles)}.");
        }

        await errors.PasswordAsync("password", request.Password, userManager);
        if (errors.HasErrors)
        {
            return TypedResults.ValidationProblem(errors.ToDictionary());
        }

        // El TenantId lo pone el interceptor con la empresa del JWT; un tenantId en el cuerpo ni se lee (CA-16).
        var user = User.Create(request.Email!, request.FullName!, request.Role!);
        IdentityResult result;
        try
        {
            result = await userManager.CreateAsync(user, request.Password!);
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation(TenantsDbContext.EmailIndex) || ex.IsUniqueViolation(TenantsDbContext.UserNameIndex))
        {
            return TenantEndpoints.EmailConflict();
        }

        if (!result.Succeeded)
        {
            return result.Errors.Any(e => e.Code is "DuplicateUserName" or "DuplicateEmail")
                ? TenantEndpoints.EmailConflict()
                : TypedResults.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["password"] = result.Errors.Select(e => e.Description).ToArray(),
                });
        }

        return TypedResults.Created($"/api/users/{user.Id}", new CreateUserResponse(user.Id));
    }

    private static async Task<Ok<List<UserDto>>> ListAsync(TenantsDbContext db, CancellationToken cancellationToken)
    {
        var users = await db.Users.AsNoTracking().OrderBy(u => u.Email).ToListAsync(cancellationToken);
        return TypedResults.Ok(users.Select(u => u.ToDto()).ToList());
    }

    // Un usuario de otra empresa no existe para el filtro global: 404, nunca 403 (CA-15).
    private static async Task<Results<Ok<UserDto>, NotFound>> GetAsync(Guid id, TenantsDbContext db, CancellationToken cancellationToken)
    {
        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == id, cancellationToken);
        return user is null ? TypedResults.NotFound() : TypedResults.Ok(user.ToDto());
    }
}
