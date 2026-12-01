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

    /// <summary>Distancia (en metros) a la última parada por debajo de la cual se considera que el viaje ha llegado.</summary>
    public const double ArrivedMeters = 30;

    /// <summary>
    /// Siguiente parada para una posición real (spec 020): el final del tramo más cercano a la posición,
    /// o null si ya está junto a la última parada.
    /// </summary>
    public static int? NextStopIndex(IReadOnlyList<(double Latitude, double Longitude)> points, (double Latitude, double Longitude) position)
    {
        if (points.Count == 0 || Distance(points[^1], position) <= ArrivedMeters)
        {
            return null;
        }

        if (points.Count == 1)
        {
            return 0;
        }

        var best = 1;
        var bestDistance = double.MaxValue;
        for (var i = 1; i < points.Count; i++)
        {
            var distance = DistanceToSegment(points[i - 1], points[i], position);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = i;
            }
        }

        return best;
    }

    /// <summary>Distancia aproximada a un tramo (proyección plana local; basta para tramos de pocos kilómetros).</summary>
    private static double DistanceToSegment((double Latitude, double Longitude) a, (double Latitude, double Longitude) b, (double Latitude, double Longitude) p)
    {
        var scale = Math.Cos(double.DegreesToRadians(a.Latitude));
        var (bx, by) = ((b.Longitude - a.Longitude) * scale, b.Latitude - a.Latitude);
        var (px, py) = ((p.Longitude - a.Longitude) * scale, p.Latitude - a.Latitude);
        var lengthSquared = (bx * bx) + (by * by);
        var t = lengthSquared == 0 ? 0 : Math.Clamp(((px * bx) + (py * by)) / lengthSquared, 0, 1);
        var closest = (a.Latitude + (t * by), a.Longitude + (scale == 0 ? 0 : t * bx / scale));
        return Distance(closest, p);
    }
}
