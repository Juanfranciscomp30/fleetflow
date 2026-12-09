namespace FleetFlow.Modules.Routes.Domain;

/// <summary>
/// Curso escolar (spec 028): acaba el 30 de junio, incluido, en hora de Madrid. Julio y agosto ya cuentan para el
/// curso siguiente, así que un enlace generado en verano vale hasta el 30 de junio del año que viene.
/// </summary>
public static class SchoolYear
{
    private const int LastMonth = 6;
    private const int LastDay = 30;

    private static readonly TimeZoneInfo Madrid = FindMadrid();

    /// <summary>Último día del curso al que pertenece <paramref name="day"/>.</summary>
    public static DateOnly EndOf(DateOnly day) =>
        new(day.Month > LastMonth ? day.Year + 1 : day.Year, LastMonth, LastDay);

    /// <summary>Día de hoy en Madrid para el instante <paramref name="now"/>.</summary>
    public static DateOnly Today(DateTimeOffset now) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, Madrid).DateTime);

    /// <summary>Instante (UTC) en que deja de valer algo que vale hasta el final de <paramref name="lastDay"/>: las 00:00 de Madrid del día siguiente.</summary>
    public static DateTimeOffset EndOfDay(DateOnly lastDay)
    {
        var midnight = lastDay.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        return new DateTimeOffset(midnight, Madrid.GetUtcOffset(midnight)).ToUniversalTime();
    }

    private static TimeZoneInfo FindMadrid()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById("Europe/Madrid");
        }
        catch (TimeZoneNotFoundException)
        {
            return TimeZoneInfo.Utc;
        }
    }
}
