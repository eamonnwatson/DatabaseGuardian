namespace SnowflakeGuardian.Core.Extensions;

public static class DateTimeOffsetFormattingExtensions
{
    private static readonly TimeZoneInfo EasternTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Eastern Standard Time");

    public static string ToDefaultOutputString(this DateTimeOffset value)
    {
        var easternTime = TimeZoneInfo.ConvertTime(value, EasternTimeZone);
        var offset = easternTime.ToString("zzz").Replace(":", string.Empty);

        return $"{easternTime:yyyy-MM-dd h:mm:ss tt} EST ({offset})";
    }
}
