namespace FleetFlow.Modules.Routes.Domain;

/// <summary>Recorrido en línea recta por las paradas en orden. Distancias con la fórmula de Haversine.</summary>
public static class RoutePath
{
    private const double EarthRadiusMeters = 6_371_000;

    /// <summary>Punto a <paramref name="meters"/> del inicio y el índice de la siguiente parada (null si ya está en la última).</summary>
    public static (double Latitude, double Longitude, int? NextStopIndex) PositionAt(IReadOnlyList<(double Latitude, double Longitude)> points, double meters)
    {
        if (points.Count == 0)
        {
            throw new ArgumentException("La ruta no tiene paradas.", nameof(points));
        }

        var travelled = 0.0;
        for (var i = 1; i < points.Count; i++)
        {
            var segment = Distance(points[i - 1], points[i]);
            if (meters < travelled + segment)
            {
                var fraction = segment == 0 ? 0 : Math.Max(0, meters - travelled) / segment;
                var from = points[i - 1];
                var to = points[i];
                return (from.Latitude + ((to.Latitude - from.Latitude) * fraction),
                        from.Longitude + ((to.Longitude - from.Longitude) * fraction),
                        i);
            }

            travelled += segment;
        }

        var last = points[^1];
        return (last.Latitude, last.Longitude, null);
    }

    public static double Distance((double Latitude, double Longitude) a, (double Latitude, double Longitude) b)
    {
        var dLat = double.DegreesToRadians(b.Latitude - a.Latitude);
        var dLon = double.DegreesToRadians(b.Longitude - a.Longitude);
        var h = Math.Pow(Math.Sin(dLat / 2), 2)
            + (Math.Cos(double.DegreesToRadians(a.Latitude)) * Math.Cos(double.DegreesToRadians(b.Latitude)) * Math.Pow(Math.Sin(dLon / 2), 2));
        return 2 * EarthRadiusMeters * Math.Asin(Math.Min(1, Math.Sqrt(h)));
    }
}
