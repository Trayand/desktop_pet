namespace DesktopPet.Core;

/// <summary>
/// ADR 0029: one window's vertical sides for a window climb. <see cref="LeftClearBottom"/> / <see cref="RightClearBottom"/> are the
/// lowest y (down from <see cref="Top"/>) up to which that 1 px side strip is not covered by a window above this one in z-order
/// (equal to <see cref="Top"/> when even the corner is covered).
/// </summary>
public readonly record struct WindowEdge(long Id, int Left, int Right, int Top, int Bottom, int LeftClearBottom, int RightClearBottom)
{
    public int X(WallSide side) => side == WallSide.Left ? Left : Right;
    public int ClearBottom(WallSide side) => side == WallSide.Left ? LeftClearBottom : RightClearBottom;
}

/// <summary>Pure: the climbable-side data of the open windows, built from the same window facts as <see cref="SurfaceGeometry.TopSegments"/>.</summary>
public static class WindowEdges
{
    public static IReadOnlyList<WindowEdge> Compute(IReadOnlyList<WindowFacts> zTopDown)
    {
        var result = new List<WindowEdge>();
        var n = Math.Min(zTopDown.Count, SurfaceGeometry.MaxWindows);
        for (var i = 0; i < n; i++)
        {
            var w = zTopDown[i];
            if (!WindowSurfaceFilter.IsFloorCandidate(w)) continue;
            var f = w.Frame;
            var left = f.Bottom;
            var right = f.Bottom;
            for (var j = 0; j < i; j++)
            {
                var h = zTopDown[j];
                if (!WindowSurfaceFilter.IsOccluder(h) || h.Frame.Bottom <= f.Top || h.Frame.Top >= f.Bottom) continue;
                var start = Math.Max(h.Frame.Top, f.Top);
                if (h.Frame.Left <= f.Left && f.Left < h.Frame.Right) left = Math.Min(left, start);
                if (h.Frame.Left <= f.Right - 1 && f.Right - 1 < h.Frame.Right) right = Math.Min(right, start);
            }
            result.Add(new WindowEdge(w.Id, f.Left, f.Right, f.Top, f.Bottom, left, right));
        }
        return result;
    }
}
