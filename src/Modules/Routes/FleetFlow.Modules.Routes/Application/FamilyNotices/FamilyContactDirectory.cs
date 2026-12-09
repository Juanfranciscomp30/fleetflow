using FleetFlow.Modules.Routes.Contracts.Tracking;
using FleetFlow.Modules.Routes.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace FleetFlow.Modules.Routes.Application.FamilyNotices;

/// <summary>
/// Familias con correo de los pasajeros activos de una ruta y su enlace de seguimiento (spec 025). Avisa a todas,
/// tengan o no <c>NotifyBoarding</c>: un retraso importa a todas las familias.
/// </summary>
internal sealed class FamilyContactDirectory(DbContextOptions<RoutesDbContext> dbOptions, TrackingTokens tokens, TimeProvider timeProvider)
    : IFamilyContactDirectory
{
    public async Task<RouteFamilyContactsDto?> GetAsync(Guid tenantId, Guid routeId, CancellationToken ct)
    {
        await using var db = TenantRoutesDbContext.Create(dbOptions, tenantId);
        var route = await db.Routes.AsNoTracking().Where(r => r.Id == routeId).Select(r => new { r.Id, r.Name }).FirstOrDefaultAsync(ct);
        if (route is null)
        {
            return null;
        }

        var passengers = await db.Passengers.AsNoTracking()
            .Where(p => p.RouteId == routeId && p.FamilyEmail != null)
            .OrderBy(p => p.Id)
            .Select(p => new { p.Id, p.FamilyEmail })
            .ToListAsync(ct);
        var ids = passengers.Select(p => p.Id).ToList();
        // Debería haber como mucho uno activo por pasajero; si hubiera más, vale el más reciente.
        // Spec 028: un enlace del curso pasado no se manda (ya no funciona).
        var now = timeProvider.GetUtcNow();
        var links = (await db.TrackingLinks.AsNoTracking()
                .Where(l => ids.Contains(l.PassengerId) && l.RevokedAt == null && l.ExpiresAt > now)
                .ToListAsync(ct))
            .GroupBy(l => l.PassengerId)
            .ToDictionary(g => g.Key, g => g.MaxBy(l => l.CreatedAt)!);

        var contacts = passengers
            .Select(p => new FamilyContactDto(
                p.Id,
                p.FamilyEmail!,
                links.TryGetValue(p.Id, out var link) && tokens.Rebuild(link) is { } token ? FamilyTrackingService.PublicPath + token : null))
            .ToList();
        return new RouteFamilyContactsDto(route.Id, route.Name, contacts);
    }
}