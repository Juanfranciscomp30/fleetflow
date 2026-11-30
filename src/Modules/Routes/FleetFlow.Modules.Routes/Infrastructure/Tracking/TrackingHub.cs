using FleetFlow.SharedKernel.MultiTenancy;
using Microsoft.AspNetCore.SignalR;

namespace FleetFlow.Modules.Routes.Infrastructure.Tracking;

/// <summary>
/// Hub de posiciones en tiempo real (spec 007). Cada conexión entra en el grupo de su empresa,
/// así una posición solo llega a los usuarios de la empresa del viaje.
/// </summary>
public sealed class TrackingHub : Hub
{
    public static string GroupFor(Guid tenantId) => $"tenant:{tenantId}";

    public override async Task OnConnectedAsync()
    {
        // La política del hub ya exige un tenant_id válido; si faltara, se corta la conexión.
        if (Context.User is null || !TenantContext.TryGetTenantId(Context.User, out var tenantId))
        {
            Context.Abort();
            return;
        }

        await Groups.AddToGroupAsync(Context.ConnectionId, GroupFor(tenantId));
        await base.OnConnectedAsync();
    }
}
