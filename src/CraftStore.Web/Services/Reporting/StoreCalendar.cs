namespace CraftStore.Web.Services.Reporting;

/// <summary>
/// The store's own calendar. Orders are saved in UTC, but "today" and each day on a chart mean the store's local day,
/// in the time zone set by <see cref="TimeZoneSetting"/> (an IANA id; default <see cref="DefaultTimeZone"/>, Central
/// Time). Without this, an evening sale in Alabama would land on tomorrow's bar.
/// </summary>
public class StoreCalendar
{
    public const string TimeZoneSetting = "Store:TimeZone";
    public const string DefaultTimeZone = "America/Chicago";

    private readonly TimeProvider _clock;

    public StoreCalendar(IConfiguration configuration, TimeProvider clock)
    {
        _clock = clock;
        Zone = TimeZoneInfo.FindSystemTimeZoneById(configuration[TimeZoneSetting] ?? DefaultTimeZone);
    }

    public TimeZoneInfo Zone { get; }

    public DateTime UtcNow => _clock.GetUtcNow().UtcDateTime;

    public DateOnly Today => ToStoreDate(UtcNow);

    public DateOnly ToStoreDate(DateTime utc) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), Zone));

    /// <summary>The UTC instant the store's <paramref name="date"/> begins (midnight local time).</summary>
    public DateTime StartOfDayUtc(DateOnly date) =>
        TimeZoneInfo.ConvertTimeToUtc(date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified), Zone);
}
