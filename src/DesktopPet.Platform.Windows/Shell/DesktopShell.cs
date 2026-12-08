using System.Runtime.InteropServices;
using DesktopPet.Core;
using DesktopPet.Core.Prank;
using DesktopPet.Core.Shell;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.System.Com;
using Windows.Win32.System.Variant;
using Windows.Win32.UI.Shell;
using Windows.Win32.UI.Shell.Common;

namespace DesktopPet.Platform.Windows.Shell;

/// <summary>One raw icon as the shell reports it. DisplayName exists ONLY here and is hashed by the adapter (D-17).</summary>
internal sealed record RawIcon(string DisplayName, int X, int Y, bool IsFileSystem);

internal sealed record RawShellView(
    IReadOnlyList<RawIcon> Icons,
    int SpacingX,
    int SpacingY,
    int DefaultSpacingX,
    int DefaultSpacingY,
    int IconSizePx,
    bool AutoArrange,
    bool? SnapToGrid);

/// <summary>Abstraction over the desktop folder view so the adapter can be tested with fakes. Used on the worker thread only.</summary>
internal interface IShellViewSource : IDisposable
{
    RawShellView Read();
    bool TryMoveByIndex(int index, int x, int y);
    PxPoint? PositionByIndex(int index);
}

/// <summary>The shell is not ready (no desktop view yet, or the view is empty/absent). Maps to ShellFailure.NotReady.</summary>
internal sealed class ShellNotReadyException : Exception
{
    public ShellNotReadyException(string message) : base(message) { }
}

/// <summary>
/// Fail-closed default for the COM source (B-1/W7): when ShellIds.LayoutsConfirmed is false the returned factory throws
/// NotSupportedException WITHOUT invoking the COM factory, so no CoCreateInstance is reachable and the adapter reports
/// Unsupported.
/// </summary>
internal static class DefaultSourceFactory
{
    public static Func<IShellViewSource> Create(Func<bool> layoutsConfirmed, Func<IShellViewSource> comFactory)
        => () =>
        {
            if (!layoutsConfirmed()) throw new NotSupportedException("shell interface layouts are unconfirmed");
            return comFactory();
        };
}

/// <summary>
/// Real desktop-shell adapter (ICON-01/02, PRANK-02). All shell COM runs on one STA worker (<see cref="ShellWorker"/>);
/// callers wait at most 250 ms. Reads are read-only (GetItemPosition-style calls only). MoveIcon is refused for BOTH
/// purposes (Apply and Restore, W-12) unless the per-kind verified flag is true, before any job is queued (D-14).
/// Display names are hashed here and never leave this class; nothing is logged.
/// Construction does no COM work and starts no thread.
/// </summary>
public sealed class DesktopShell : IDesktopShellReader, IDesktopIconWriter, IDisposable
{
    private readonly Func<IShellViewSource> _sourceFactory;
    private readonly ShellWorker _worker;
    private readonly Func<bool> _iconsVerified;
    private readonly Func<bool?> _hiddenReader;

    // Touched only on the worker thread (and on Invalidate via the flag).
    private IShellViewSource? _source;
    private volatile bool _dropSource;

    /// <summary>Default: the real read-only shell. A null verifier means PrankVerification.IconsVerified (false).</summary>
    public DesktopShell(Func<bool>? iconsVerified = null)
        : this(
            DefaultSourceFactory.Create(() => ShellIds.LayoutsConfirmed, () => new ComShellViewSource()),
            new ShellWorker("DesktopPet.Shell"),
            iconsVerified,
            null)
    {
    }

    internal DesktopShell(Func<IShellViewSource>? sourceFactory, ShellWorker? worker, Func<bool>? iconsVerified, Func<bool?>? hiddenReader = null)
    {
        _sourceFactory = sourceFactory
            ?? DefaultSourceFactory.Create(() => ShellIds.LayoutsConfirmed, () => new ComShellViewSource());
        _worker = worker ?? new ShellWorker("DesktopPet.Shell");
        _iconsVerified = iconsVerified ?? (() => PrankVerification.IconsVerified);
        _hiddenReader = hiddenReader ?? DesktopIconsHidden.Read;
    }

    public ShellReadResult ReadSnapshot()
    {
        var call = _worker.Run(() =>
        {
            try
            {
                var raw = Acquire().Read();
                return new ShellReadResult(ShellFailure.None, Map(raw));
            }
            catch (Exception e)
            {
                return new ShellReadResult(HandleFailure(e), null);
            }
        });
        return call.Failure != ShellFailure.None || call.Value is null
            ? new ShellReadResult(call.Failure == ShellFailure.None ? ShellFailure.NotReady : call.Failure, null)
            : call.Value;
    }

    public ShellPositionResult ReadPosition(string nameHash)
    {
        if (!IconNameHash.IsValid(nameHash)) return new ShellPositionResult(ShellFailure.NotReady, null);
        var call = _worker.Run(() =>
        {
            try
            {
                var src = Acquire();
                var raw = src.Read();
                var idx = UniqueIndex(raw, nameHash);
                if (idx < 0) return new ShellPositionResult(ShellFailure.NotReady, null);
                var pos = src.PositionByIndex(idx) ?? new PxPoint(raw.Icons[idx].X, raw.Icons[idx].Y);
                return new ShellPositionResult(ShellFailure.None, pos);
            }
            catch (Exception e)
            {
                return new ShellPositionResult(HandleFailure(e), null);
            }
        });
        return call.Failure != ShellFailure.None || call.Value is null
            ? new ShellPositionResult(call.Failure == ShellFailure.None ? ShellFailure.NotReady : call.Failure, null)
            : call.Value;
    }

    /// <summary>Drops cached COM objects; the next call re-acquires (after TaskbarCreated). No worker call is made here.</summary>
    public void Invalidate() => _dropSource = true;

    public ShellWriteResult MoveIcon(string nameHash, int x, int y, MovePurpose purpose)
    {
        // D-14 / W-12: refused before any job is queued, for Apply and Restore alike.
        if (!_iconsVerified()) return new ShellWriteResult(ShellFailure.Refused, null);
        if (!IconNameHash.IsValid(nameHash)) return new ShellWriteResult(ShellFailure.Refused, null);

        var call = _worker.Run(() =>
        {
            try
            {
                var src = Acquire();
                var raw = src.Read();
                var idx = UniqueIndex(raw, nameHash);
                if (idx < 0) return new ShellWriteResult(ShellFailure.Refused, null);
                if (!src.TryMoveByIndex(idx, x, y)) return new ShellWriteResult(ShellFailure.Refused, null);
                var back = src.PositionByIndex(idx);
                return back is null
                    ? new ShellWriteResult(ShellFailure.NotReady, null)
                    : new ShellWriteResult(ShellFailure.None, back);
            }
            catch (Exception e)
            {
                return new ShellWriteResult(HandleFailure(e), null);
            }
        });
        return call.Failure != ShellFailure.None || call.Value is null
            ? new ShellWriteResult(call.Failure == ShellFailure.None ? ShellFailure.NotReady : call.Failure, null)
            : call.Value;
    }

    public void Dispose() => _worker.Dispose();

    // ---- worker-thread helpers ----------------------------------------------------------------------------------

    private IShellViewSource Acquire()
    {
        if (_dropSource)
        {
            _dropSource = false;
            DropSource();
        }
        return _source ??= _sourceFactory();
    }

    private void DropSource()
    {
        var s = _source;
        _source = null;
        try { s?.Dispose(); } catch (Exception) { /* a dead object may throw on release */ }
    }

    private ShellFailure HandleFailure(Exception e)
    {
        var failure = Classify(e);
        if (failure != ShellFailure.NotReady) DropSource();
        return failure;
    }

    private const int EnoInterface = unchecked((int)0x80004002);
    private const int ClassNotRegistered = unchecked((int)0x80040154);

    internal static ShellFailure Classify(Exception e) => e switch
    {
        ShellNotReadyException => ShellFailure.NotReady,
        NotSupportedException or InvalidCastException or EntryPointNotFoundException or DllNotFoundException => ShellFailure.Unsupported,
        COMException c when c.HResult is EnoInterface or ClassNotRegistered => ShellFailure.Unsupported,
        COMException => ShellFailure.DeadObject,
        _ => ShellFailure.NotReady,
    };

    private static int UniqueIndex(RawShellView raw, string nameHash)
    {
        int found = -1;
        for (int i = 0; i < raw.Icons.Count; i++)
        {
            if (!string.Equals(IconNameHash.Compute(raw.Icons[i].DisplayName), nameHash, StringComparison.Ordinal)) continue;
            if (found >= 0) return -1; // ambiguous
            found = i;
        }
        return found;
    }

    private DesktopSnapshot Map(RawShellView raw)
    {
        var icons = raw.Icons
            .Take(DesktopSnapshot.MaxIcons)
            .Select(i => new IconSnapshot(IconNameHash.Compute(i.DisplayName), i.X, i.Y, i.IsFileSystem));
        return DesktopSnapshot.Create(
            icons,
            raw.SpacingX,
            raw.SpacingY,
            raw.DefaultSpacingX,
            raw.DefaultSpacingY,
            raw.IconSizePx,
            raw.AutoArrange,
            raw.SnapToGrid,
            _hiddenReader() ?? false);
    }
}

/// <summary>
/// Live desktop folder view through the documented chain (CsWin32 metadata projections, 07-03): CoCreateInstance
/// (ShellWindows, local server) -> FindWindowSW(CSIDL_DESKTOP, SWC_DESKTOP, SWFO_NEEDDISPATCH) -> IServiceProvider
/// .QueryService(SID_STopLevelBrowser) -> IShellBrowser.QueryActiveShellView -> IFolderView2. Used only on the shell
/// worker thread, and only when ShellIds.LayoutsConfirmed is true. Positions are kept verbatim in whatever coordinate
/// space the shell reports (origin UNVERIFIED, H1-H3). Never run by the pipeline.
/// </summary>
internal sealed unsafe class ComShellViewSource : IShellViewSource
{
    private const uint SvgioAllView = 2; // SVGIO_ALLVIEW

    // The CsWin32 wrappers throw COMException on a failed HRESULT, so no per-call HRESULT check is needed.
    private IShellWindows* _windows;
    private IFolderView2* _view;

    public RawShellView Read()
    {
        var v = View();
        int count;
        v->ItemCount(SvgioAllView, &count);
        if (count < 0) count = 0;
        if (count > DesktopSnapshot.MaxIcons) count = DesktopSnapshot.MaxIcons;

        IShellFolder* folder = null;
        var icons = new List<RawIcon>(count);
        try
        {
            var iidFolder = ShellIds.IID_IShellFolder;
            void* pf;
            v->GetFolder(&iidFolder, &pf);
            folder = (IShellFolder*)pf;

            for (int i = 0; i < count; i++)
            {
                ITEMIDLIST* pidl = null;
                try
                {
                    v->Item(i, &pidl);
                    if (pidl is null) continue;
                    System.Drawing.Point pt;
                    v->GetItemPosition(pidl, &pt);

                    var name = DisplayName(folder, pidl);
                    uint attrs = ShellIds.SFGAO_FILESYSTEM;
                    var child = pidl;
                    bool fs;
                    try
                    {
                        folder->GetAttributesOf(1, &child, &attrs);
                        fs = (attrs & ShellIds.SFGAO_FILESYSTEM) != 0;
                    }
                    catch (COMException)
                    {
                        fs = false;
                    }
                    icons.Add(new RawIcon(name, pt.X, pt.Y, fs));
                }
                catch (COMException)
                {
                    // one unreadable item must not fail the whole snapshot
                }
                finally
                {
                    if (pidl is not null) PInvoke.ILFree(pidl);
                }
            }
        }
        finally
        {
            if (folder is not null) folder->Release();
        }

        System.Drawing.Point spacing = default, defSpacing = default;
        v->GetSpacing(&spacing);
        v->GetDefaultSpacing(&defSpacing);

        // GetAutoArrange differs only by S_OK/S_FALSE, which the throwing wrapper cannot expose, so the documented
        // FWF_AUTOARRANGE flag is read instead. Unreadable flags fail closed (auto-arrange assumed on).
        bool autoArrange = true;
        bool? snap = null;
        try
        {
            uint flags;
            v->GetCurrentFolderFlags(&flags);
            autoArrange = (flags & ShellIds.FWF_AUTOARRANGE) != 0;
            snap = (flags & ShellIds.FWF_SNAPTOGRID) != 0;
        }
        catch (COMException)
        {
            autoArrange = true;
            snap = null;
        }

        int iconSize = 0;
        try
        {
            FOLDERVIEWMODE mode;
            v->GetViewModeAndIconSize(&mode, &iconSize);
        }
        catch (COMException)
        {
            iconSize = 0;
        }

        return new RawShellView(icons, spacing.X, spacing.Y, defSpacing.X, defSpacing.Y, iconSize, autoArrange, snap);
    }

    public PxPoint? PositionByIndex(int index)
    {
        var v = View();
        ITEMIDLIST* pidl = null;
        try
        {
            v->Item(index, &pidl);
            if (pidl is null) return null;
            System.Drawing.Point pt;
            v->GetItemPosition(pidl, &pt);
            return new PxPoint(pt.X, pt.Y);
        }
        catch (COMException)
        {
            return null;
        }
        finally
        {
            if (pidl is not null) PInvoke.ILFree(pidl);
        }
    }

    /// <summary>The guarded write: SVSI_POSITIONITEM | SVSI_NOTAKEFOCUS only. Reached only after the verified guard.</summary>
    public bool TryMoveByIndex(int index, int x, int y)
    {
        var v = View();
        ITEMIDLIST* pidl = null;
        try
        {
            v->Item(index, &pidl);
            if (pidl is null) return false;
            var child = pidl;
            var pt = new System.Drawing.Point(x, y);
            v->SelectAndPositionItems(1, &child, &pt, ShellIds.SVSI_POSITIONITEM | ShellIds.SVSI_NOTAKEFOCUS);
            return true;
        }
        catch (COMException)
        {
            return false;
        }
        finally
        {
            if (pidl is not null) PInvoke.ILFree(pidl);
        }
    }

    private IFolderView2* View()
    {
        if (_view is not null) return _view;

        var clsid = ShellIds.CLSID_ShellWindows;
        var iidWindows = ShellIds.IID_IShellWindows;
        void* pw;
        var hr = PInvoke.CoCreateInstance(&clsid, null, CLSCTX.CLSCTX_LOCAL_SERVER, &iidWindows, &pw);
        if (hr.Failed) throw new COMException("shell call failed", hr.Value);
        _windows = (IShellWindows*)pw;

        VARIANT loc = default;      // VT_I4 with CSIDL_DESKTOP (0), as in the documented sample chain
        loc.Anonymous.Anonymous.vt = VARENUM.VT_I4;
        loc.Anonymous.Anonymous.Anonymous.lVal = 0;
        VARIANT root = default;     // VT_EMPTY
        int hwnd;
        var disp = _windows->FindWindowSW(
            &loc, &root, (ShellWindowTypeConstants)ShellIds.SWC_DESKTOP, &hwnd, (ShellWindowFindWindowOptions)ShellIds.SWFO_NEEDDISPATCH);
        if (disp is null) throw new ShellNotReadyException("desktop view not found"); // S_FALSE

        IShellBrowser* browser = null;
        IShellView* shellView = null;
        try
        {
            var iidSp = global::Windows.Win32.System.Com.IServiceProvider.IID_Guid;
            void* psp;
            disp->QueryInterface(&iidSp, &psp).ThrowOnFailure();
            var sp = (global::Windows.Win32.System.Com.IServiceProvider*)psp;
            try
            {
                var sid = ShellIds.SID_STopLevelBrowser;
                var iidBrowser = ShellIds.IID_IShellBrowser;
                void* pb;
                sp->QueryService(&sid, &iidBrowser, &pb);
                browser = (IShellBrowser*)pb;
            }
            finally
            {
                sp->Release();
            }

            browser->QueryActiveShellView(&shellView);
            var iidView = ShellIds.IID_IFolderView2;
            void* pv;
            shellView->QueryInterface(&iidView, &pv).ThrowOnFailure();
            _view = (IFolderView2*)pv;
            return _view;
        }
        finally
        {
            if (shellView is not null) shellView->Release();
            if (browser is not null) browser->Release();
            disp->Release();
        }
    }

    private static string DisplayName(IShellFolder* folder, ITEMIDLIST* pidl)
    {
        STRRET sr;
        folder->GetDisplayNameOf(pidl, (SHGDNF)ShellIds.SHGDN_NORMAL, &sr);
        PWSTR text;
        if (PInvoke.StrRetToStr(&sr, pidl, &text).Failed) return string.Empty;
        try { return text.ToString(); }
        finally { PInvoke.CoTaskMemFree(text); }
    }

    public void Dispose()
    {
        if (_view is not null) { _view->Release(); _view = null; }
        if (_windows is not null) { _windows->Release(); _windows = null; }
    }
}
