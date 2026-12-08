using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DesktopPet.Core.Persistence;
using DesktopPet.Core.Shell;

namespace DesktopPet.Core.Prank;

internal sealed record RectDto(int Left, int Top, int Right, int Bottom);

internal sealed record IconEntryDto(string? NameHash, int FromX, int FromY, int ToX, int ToY, string? State);

internal sealed record WindowEntryDto(long Hwnd, int Pid, RectDto? Original, RectDto? Nudged, string? State);

internal sealed record PrankJournalDto(
    int SchemaVersion,
    string? Phase,
    string? CreatedUtc,
    string? Layout,
    List<IconEntryDto>? Icons,
    List<WindowEntryDto>? Windows);

/// <summary>
/// Strict, capped, never-throwing journal codec. Out-of-range coordinates reject the whole
/// file; they are never clamped because a clamped value could restore an icon to a wrong spot.
/// </summary>
public static class PrankJournalCodec
{
    public static string Serialize(PrankJournal j)
    {
        var dto = new PrankJournalDto(
            j.SchemaVersion,
            j.Phase.ToString(),
            j.CreatedUtc,
            j.Layout,
            j.Icons.Select(i => new IconEntryDto(i.NameHash, i.FromX, i.FromY, i.ToX, i.ToY, i.State.ToString())).ToList(),
            j.Windows.Select(w => new WindowEntryDto(w.Hwnd, w.Pid, ToDto(w.Original), ToDto(w.Nudged), w.State.ToString())).ToList());
        return JsonSerializer.Serialize(dto, DesktopPetJsonContext.Default.PrankJournalDto);
    }

    public static bool TryParse(string json, long byteLength, PxRect virtualScreen, out PrankJournal? journal, out string? reason)
    {
        journal = null;
        reason = null;
        try
        {
            if (byteLength > PrankJournal.MaxBytes || byteLength < 0) { reason = "too-large"; return false; }
            if (json is null) { reason = "malformed"; return false; }
            PrankJournalDto? dto;
            try { dto = JsonSerializer.Deserialize(json, DesktopPetJsonContext.Default.PrankJournalDto); }
            catch (JsonException) { reason = "malformed"; return false; }
            if (dto is null) { reason = "malformed"; return false; }
            if (dto.SchemaVersion != PrankJournal.CurrentSchema) { reason = "schema"; return false; }
            if (!TryEnum<JournalPhase>(dto.Phase, out var phase)) { reason = "phase"; return false; }
            var layout = dto.Layout ?? string.Empty;
            if (layout.Length > PrankJournal.MaxLayoutChars) { reason = "layout-length"; return false; }
            var created = dto.CreatedUtc ?? string.Empty;
            if (created.Length > 40) { reason = "created-length"; return false; }
            var icons = dto.Icons ?? new List<IconEntryDto>();
            var windows = dto.Windows ?? new List<WindowEntryDto>();
            if (icons.Count > PrankJournal.MaxIcons) { reason = "icon-count"; return false; }
            if (windows.Count > PrankJournal.MaxWindows) { reason = "window-count"; return false; }

            var bounds = new PxRect(
                virtualScreen.Left - PrankJournal.CoordinateSlackPx,
                virtualScreen.Top - PrankJournal.CoordinateSlackPx,
                virtualScreen.Right + PrankJournal.CoordinateSlackPx,
                virtualScreen.Bottom + PrankJournal.CoordinateSlackPx);

            var outIcons = new List<IconJournalEntry>(icons.Count);
            foreach (var i in icons)
            {
                if (i is null || !IconNameHash.IsValid(i.NameHash)) { reason = "hash"; return false; }
                if (!TryEnum<EntryState>(i.State, out var st)) { reason = "state"; return false; }
                if (!In(bounds, i.FromX, i.FromY) || !In(bounds, i.ToX, i.ToY)) { reason = "coordinate"; return false; }
                outIcons.Add(new IconJournalEntry(i.NameHash!, i.FromX, i.FromY, i.ToX, i.ToY, st));
            }

            var outWindows = new List<WindowJournalEntry>(windows.Count);
            foreach (var w in windows)
            {
                if (w is null || w.Hwnd < 0 || w.Pid < 0) { reason = "window-id"; return false; }
                if (!TryEnum<EntryState>(w.State, out var st)) { reason = "state"; return false; }
                if (!TryRect(w.Original, bounds, out var o) || !TryRect(w.Nudged, bounds, out var n)) { reason = "coordinate"; return false; }
                outWindows.Add(new WindowJournalEntry(w.Hwnd, w.Pid, o, n, st));
            }

            journal = new PrankJournal(dto.SchemaVersion, phase, created, layout, outIcons, outWindows);
            return true;
        }
        catch (Exception)
        {
            journal = null;
            reason = "malformed";
            return false;
        }
    }

    private static RectDto ToDto(PxRect r) => new(r.Left, r.Top, r.Right, r.Bottom);

    private static bool In(PxRect b, int x, int y) => x >= b.Left && x <= b.Right && y >= b.Top && y <= b.Bottom;

    private static bool TryRect(RectDto? d, PxRect bounds, out PxRect r)
    {
        r = default;
        if (d is null) return false;
        if (d.Right < d.Left || d.Bottom < d.Top) return false;
        if (!In(bounds, d.Left, d.Top) || !In(bounds, d.Right, d.Bottom)) return false;
        r = new PxRect(d.Left, d.Top, d.Right, d.Bottom);
        return true;
    }

    private static bool TryEnum<T>(string? s, out T value) where T : struct, Enum
    {
        value = default;
        if (string.IsNullOrEmpty(s) || char.IsDigit(s[0]) || s[0] == '-') return false;
        return Enum.TryParse(s, ignoreCase: false, out value) && Enum.IsDefined(value);
    }
}

/// <summary>Short stable signature of the monitor layout, used to detect a changed display setup.</summary>
public static class LayoutSignature
{
    public static string Compute(IReadOnlyList<MonitorInfo> monitors, PxRect virtualScreen)
    {
        var parts = monitors
            .Select(m => $"{m.Bounds.Left},{m.Bounds.Top},{m.Bounds.Right},{m.Bounds.Bottom},{m.Dpi}")
            .OrderBy(s => s, StringComparer.Ordinal);
        var text = string.Join(";", parts) + $"|{virtualScreen.Left},{virtualScreen.Top},{virtualScreen.Right},{virtualScreen.Bottom}";
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text))).ToLowerInvariant();
    }
}
