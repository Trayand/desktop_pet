namespace DesktopPet.Core.Update;

/// <summary>D-19 update scheduling rules. Pure; the App owns the timer.</summary>
public static class UpdateCadence
{
    public static readonly TimeSpan StartupDelay = TimeSpan.FromMinutes(2);
    public static readonly TimeSpan Interval = TimeSpan.FromHours(6);

    /// <summary>15 min after the first failure, 1 h after the second, 6 h after the third and later.</summary>
    public static TimeSpan BackoffAfterFailure(int consecutiveFailures) => consecutiveFailures switch
    {
        <= 0 => Interval,
        1 => TimeSpan.FromMinutes(15),
        2 => TimeSpan.FromHours(1),
        _ => TimeSpan.FromHours(6),
    };
}
