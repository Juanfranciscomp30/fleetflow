using System.Security.Claims;
using FleetFlow.Modules.Tenants.Auth;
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

/// <summary>Login y perfil propio (CA-05 a CA-09).</summary>
internal static class AuthEndpoints
{
    // Hash de una contraseña cualquiera: si el email no existe se verifica contra él igualmente,
    // para que la respuesta tarde lo mismo y no revele qué emails están registrados.
    private static readonly Lazy<string> DummyHash = new(() => new PasswordHasher<User>().HashPassword(null!, "no-existe-Fleet1234"));

    public static void MapAuthEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/api/auth/login", LoginAsync).WithTags("Auth").AllowAnonymous();
        endpoints.MapGet("/api/me", MeAsync).WithTags("Auth").RequireAuthorization();
    }

    private static async Task<Results<Ok<LoginResponse>, ProblemHttpResult>> LoginAsync(
        LoginRequest request,
        TenantsDbContext db,
        UserManager<User> userManager,
        IPasswordHasher<User> passwordHasher,
        JwtTokenIssuer tokenIssuer,
        CancellationToken cancellationToken)
    {
        User? user = null;
        if (!string.IsNullOrWhiteSpace(request.Email))
        {
            var normalizedEmail = userManager.NormalizeEmail(request.Email.Trim());
            // Único IgnoreQueryFilters del módulo: en el login todavía no hay empresa en contexto
            // y el email es único en toda la plataforma.
            user = await db.Users
                .IgnoreQueryFilters()
                .SingleOrDefaultAsync(u => u.NormalizedEmail == normalizedEmail, cancellationToken);
        }

        var hash = user?.PasswordHash ?? DummyHash.Value;
        var verification = passwordHasher.VerifyHashedPassword(user!, hash, request.Password ?? string.Empty);
        if (user is null || verification == PasswordVerificationResult.Failed)
        {
            return TypedResults.Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Credenciales no válidas",
                detail: "El email o la contraseña no son correctos.");
        }

        var token = tokenIssuer.Issue(user);
        return TypedResults.Ok(new LoginResponse(token.Token, token.ExpiresAt));
    }

    private static async Task<Results<Ok<MeResponse>, NotFound>> MeAsync(
        ClaimsPrincipal principal,
        TenantsDbContext db,
        CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(principal.FindFirstValue(FleetFlowClaims.UserId), out var userId))
        {
            return TypedResults.NotFound();
        }

        var me = await db.Users
            .Where(u => u.Id == userId)
            .Join(db.Tenants, u => u.TenantId, t => t.Id, (u, t) => new MeResponse(u.Id, u.Email!, u.FullName, u.Role, t.Id, t.Name))
            .SingleOrDefaultAsync(cancellationToken);

        return me is null ? TypedResults.NotFound() : TypedResults.Ok(me);
    }
}
