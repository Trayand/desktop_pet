using DesktopPet.Core.Settings;
using Windows.Win32;
using Windows.Win32.Media.Audio;
using Windows.Win32.Media.Audio.Endpoints;
using Windows.Win32.System.Com;
using Windows.Win32.System.Com.StructuredStorage;
using Windows.Win32.System.Variant;

namespace DesktopPet.Platform.Windows;

/// <summary>
/// Read-only Core Audio probe for the status line in Settings: the default output device's name, its mute and volume,
/// and this app's mute and volume in the Windows mixer. It changes nothing and logs nothing: a device name can contain
/// the user's own name. Read only when Settings asks; there is no timer and no notification callback.
/// </summary>
public static class AudioProbe
{
    /// <summary>The output state, or null when it could not be read.</summary>
    public static AudioOutputState? Read(Func<AudioOutputState?>? reader = null)
    {
        try { return (reader ?? ReadReal)(); }
        catch (Exception) { return null; } // a diagnosis aid must never break Settings; nothing to log without content
    }

    private static unsafe AudioOutputState? ReadReal()
    {
        IMMDeviceEnumerator* enumerator = null;
        IMMDevice* device = null;
        try
        {
            var clsid = typeof(MMDeviceEnumerator).GUID;
            var iid = IMMDeviceEnumerator.IID_Guid;
            void* p;
            if (PInvoke.CoCreateInstance(&clsid, null, CLSCTX.CLSCTX_INPROC_SERVER, &iid, &p).Failed) return null;
            enumerator = (IMMDeviceEnumerator*)p;

            try { enumerator->GetDefaultAudioEndpoint(EDataFlow.eRender, ERole.eConsole, &device); }
            catch (System.Runtime.InteropServices.COMException ex) when (ex.HResult == unchecked((int)0x80070490)) // not found
            {
                return new AudioOutputState(HasDevice: false);
            }
            if (device is null) return new AudioOutputState(HasDevice: false);

            var (deviceMuted, deviceVolume) = ReadEndpoint(device);
            var (appMuted, appVolume) = ReadMixer(device);
            return new AudioOutputState(true, ReadName(device), deviceMuted, deviceVolume, appMuted, appVolume);
        }
        finally
        {
            if (device is not null) device->Release();
            if (enumerator is not null) enumerator->Release();
        }
    }

    private static unsafe string? ReadName(IMMDevice* device)
    {
        global::Windows.Win32.UI.Shell.PropertiesSystem.IPropertyStore* store = null;
        PROPVARIANT value = default;
        try
        {
            device->OpenPropertyStore(STGM.STGM_READ, &store);
            var key = PInvoke.PKEY_Device_FriendlyName;
            store->GetValue(&key, &value);
            return value.Anonymous.Anonymous.vt == VARENUM.VT_LPWSTR
                ? value.Anonymous.Anonymous.Anonymous.pwszVal.ToString()
                : null;
        }
        catch (Exception) { return null; }
        finally
        {
            PInvoke.PropVariantClear(&value);
            if (store is not null) store->Release();
        }
    }

    private static unsafe (bool? Muted, float? Volume) ReadEndpoint(IMMDevice* device)
    {
        IAudioEndpointVolume* volume = null;
        try
        {
            var iid = IAudioEndpointVolume.IID_Guid;
            void* p;
            device->Activate(&iid, CLSCTX.CLSCTX_INPROC_SERVER, null, &p);
            volume = (IAudioEndpointVolume*)p;
            global::Windows.Win32.Foundation.BOOL muted;
            float level;
            volume->GetMute(&muted);
            volume->GetMasterVolumeLevelScalar(&level);
            return (muted, level);
        }
        catch (Exception) { return (null, null); }
        finally { if (volume is not null) volume->Release(); }
    }

    /// <summary>The process's default audio session, which is where PlaySound plays.</summary>
    private static unsafe (bool? Muted, float? Volume) ReadMixer(IMMDevice* device)
    {
        IAudioSessionManager* manager = null;
        ISimpleAudioVolume* volume = null;
        try
        {
            var iid = IAudioSessionManager.IID_Guid;
            void* p;
            device->Activate(&iid, CLSCTX.CLSCTX_INPROC_SERVER, null, &p);
            manager = (IAudioSessionManager*)p;
            manager->GetSimpleAudioVolume((Guid*)null, 0, &volume);
            global::Windows.Win32.Foundation.BOOL muted;
            float level;
            volume->GetMute(&muted);
            volume->GetMasterVolume(&level);
            return (muted, level);
        }
        catch (Exception) { return (null, null); }
        finally
        {
            if (volume is not null) volume->Release();
            if (manager is not null) manager->Release();
        }
    }
}
