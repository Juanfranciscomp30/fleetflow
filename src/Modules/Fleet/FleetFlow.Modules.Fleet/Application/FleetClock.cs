namespace FleetFlow.Modules.Fleet.Application;

/// <summary>Las caducidades se razonan en hora de España: "hoy" es el día de Madrid, no el de UTC.</summary>
internal static class FleetClock
{
    public static readonly TimeZoneInfo TimeZone = FindMadrid();

    public static DateOnly Today(TimeProvider timeProvider) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(timeProvider.GetUtcNow(), TimeZone).DateTime);

    private static TimeZoneInfo FindMadrid()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById("Europe/Madrid");
        }
        catch (TimeZoneNotFoundException)
        {
            // Imágenes sin tzdata: mejor UTC que no arrancar.
            return TimeZoneInfo.Utc;
        }
    }
}
