namespace FleetFlow.Modules.Routes.Domain;

/// <summary>Parada de una ruta. <see cref="Order"/> empieza en 1 y marca el orden de paso.</summary>
public sealed class Stop
{
    private Stop()
    {
    }

    public Guid Id { get; private set; }

    public Guid RouteId { get; private set; }

    public int Order { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public double Latitude { get; private set; }

    public double Longitude { get; private set; }

    public TimeOnly? ScheduledTime { get; private set; }

    internal static Stop Create(Guid routeId, int order, StopData data)
    {
        var stop = new Stop { Id = Guid.CreateVersion7(), RouteId = routeId };
        stop.Update(order, data);
        return stop;
    }

    internal void Update(int order, StopData data)
    {
        Order = order;
        Name = data.Name.Trim();
        Latitude = data.Latitude;
        Longitude = data.Longitude;
        ScheduledTime = data.ScheduledTime;
    }
}
