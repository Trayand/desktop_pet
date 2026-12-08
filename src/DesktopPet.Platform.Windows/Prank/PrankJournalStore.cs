using System.Text;
using DesktopPet.Core;
using DesktopPet.Core.Persistence;
using DesktopPet.Core.Prank;

namespace DesktopPet.Platform.Windows.Prank;

/// <summary>
/// Atomic, size-capped journal file (D-17, PRANK-03). A failed save returns false so the runner makes no move
/// (fail-closed); a bad file is reported Rejected and is kept on disk, never deleted. Logs nothing.
/// </summary>
public sealed class PrankJournalStore : IPrankJournalStore
{
    public const string FileName = "prank-journal.json";

    private readonly string _root;

    public PrankJournalStore(string? root = null)
    {
        _root = root ?? AppPaths.DataRoot;
    }

    private string PathOf => Path.Combine(_root, FileName);

    public JournalLoad Load(PxRect virtualScreen)
    {
        try
        {
            var fi = new FileInfo(PathOf);
            if (!fi.Exists) return new JournalLoad(JournalLoadStatus.Missing, null, null);
            if (fi.Length > PrankJournal.MaxBytes) return new JournalLoad(JournalLoadStatus.Rejected, null, "too-large");
            var bytes = File.ReadAllBytes(PathOf);
            var json = new UTF8Encoding(false, false).GetString(bytes);
            if (PrankJournalCodec.TryParse(json, bytes.LongLength, virtualScreen, out var j, out var reason) && j is not null)
                return new JournalLoad(JournalLoadStatus.Ok, j, null);
            return new JournalLoad(JournalLoadStatus.Rejected, null, reason ?? "malformed");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return new JournalLoad(JournalLoadStatus.Rejected, null, "io");
        }
    }

    public bool TrySave(PrankJournal journal)
    {
        try
        {
            var json = PrankJournalCodec.Serialize(journal);
            var data = new UTF8Encoding(false).GetBytes(json);
            if (data.LongLength > PrankJournal.MaxBytes) return false;
            Directory.CreateDirectory(_root);
            var path = PathOf;
            var tmp = path + ".tmp";
            using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                fs.Write(data, 0, data.Length);
                fs.Flush(true); // durable before the atomic replace
            }
            File.Move(tmp, path, overwrite: true);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return false;
        }
    }

    public void Delete()
    {
        try { File.Delete(PathOf); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }
}
