namespace FleetFlow.Modules.Billing.Application;

/// <summary>La facturación se razona en hora de España: "el mes en curso" es el de Madrid, no el de UTC.</summary>
internal static class BillingClock
{
    public static readonly TimeZoneInfo TimeZone = FindMadrid();

    public static DateTimeOffset LocalNow(TimeProvider timeProvider) =>
        TimeZoneInfo.ConvertTime(timeProvider.GetUtcNow(), TimeZone);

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
