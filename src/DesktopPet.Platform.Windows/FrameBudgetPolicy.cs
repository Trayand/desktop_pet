namespace DesktopPet.Platform.Windows;

/// <summary>
/// Total frame-memory cap across all pets (D-26). One pet keeps today's 40 MiB; more pets share the 96 MiB total so the sum
/// of per-cache budgets never exceeds <see cref="TotalBytes"/> for any pet count.
/// </summary>
public static class FrameBudgetPolicy
{
    public const long TotalBytes = 96L * 1024 * 1024;
    public const long SinglePetBytes = 40L * 1024 * 1024;

    public static long PerCacheBytes(int petCount) => Math.Min(SinglePetBytes, TotalBytes / Math.Max(1, petCount));
}
