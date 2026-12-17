namespace DesktopPet.Platform.Windows;

/// <summary>
/// Total frame-memory cap across all pets (D-26). One pet keeps today's 40 MiB; more pets share the 160 MiB total so the sum
/// of per-cache budgets never exceeds <see cref="TotalBytes"/> for any pet count.
/// </summary>
public static class FrameBudgetPolicy
{
    public const long TotalBytes = 160L * 1024 * 1024; // 0.4.0: five pets at 32 MiB each
    public const long SinglePetBytes = 40L * 1024 * 1024;

    public static long PerCacheBytes(int petCount) => Math.Min(SinglePetBytes, TotalBytes / Math.Max(1, petCount));
}
