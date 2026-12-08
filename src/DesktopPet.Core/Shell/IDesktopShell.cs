namespace DesktopPet.Core.Shell;

/// <summary>Read-only view of the desktop icons. Holders of this type can never move an icon.</summary>
public interface IDesktopShellReader
{
    ShellReadResult ReadSnapshot();
    ShellPositionResult ReadPosition(string nameHash);

    /// <summary>Drops any cached shell objects so the next read re-acquires them.</summary>
    void Invalidate();
}

/// <summary>
/// Icon writer. Only the prank runner and the restore coordinator may hold this.
/// Restore-purpose moves are the safe direction (back to a journaled spot); Apply moves
/// are gated by the per-kind verified flag in the real adapter (D-14).
/// </summary>
public interface IDesktopIconWriter
{
    ShellWriteResult MoveIcon(string nameHash, int x, int y, MovePurpose purpose);
}
