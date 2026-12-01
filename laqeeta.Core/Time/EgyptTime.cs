namespace Laqeeta.Core.Time;

/// <summary>Cairo calendar-day helpers used by matching and startup timezone checks.</summary>
public static class EgyptTime
{
    public static TimeZoneInfo Zone => EgyptTimeZone.TimeZone;

    public static DateTimeOffset StartOfDayUtc(DateOnly date)
    {
        var local = date.ToDateTime(TimeOnly.MinValue);
        if (Zone.IsInvalidTime(local))
            local = local.AddHours(1);

        return new DateTimeOffset(local, Zone.GetUtcOffset(local)).ToUniversalTime();
    }

    public static DateOnly DateOf(DateTimeOffset utc) => EgyptTimeZone.ToLocalDate(utc);
}
