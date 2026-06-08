using Sub2ApiWatcher.Core.Usage;

namespace Sub2ApiWatcher.App.ViewModels;

internal static class Formatters
{
    public static string Money(decimal value) => $"${value:N2}";

    public static string MoneyAmount(decimal value) => value.ToString("N2");

    public static string Count(long value) => value.ToString("N0");

    public static string Tokens(long value)
    {
        if (value >= 1_000_000)
        {
            return $"{value / 1_000_000d:0.#}M";
        }

        if (value >= 1_000)
        {
            return $"{value / 1_000d:0.#}K";
        }

        return value.ToString("N0");
    }

    public static string Percent(decimal value) => $"{Math.Round(value):0}%";

    public static string ProgressText(UsageProgress? progress)
    {
        if (progress is null)
        {
            return "No quota data";
        }

        return progress.Unit == "$"
            ? $"{Money(progress.Used)} / {Money(progress.Limit)}"
            : $"{progress.Used:N0} / {progress.Limit:N0} {progress.Unit}";
    }

    public static string LastRefresh(DateTimeOffset? value)
        => value is null ? "Never" : value.Value.ToLocalTime().ToString("HH:mm");
}
