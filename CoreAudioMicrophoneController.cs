using System.Runtime.InteropServices;
using System.Text;

namespace MicTrayToggle;

internal sealed class CoreAudioMicrophoneController
{
    private static readonly ERole[] DefaultRoles =
    [
        ERole.eConsole,
        ERole.eMultimedia,
        ERole.eCommunications
    ];

    public MicrophoneStatus GetStatus()
    {
        List<bool> muteStates = [];
        List<string> errors = [];

        ForEachDefaultCaptureEndpoint((device, _) =>
        {
            IAudioEndpointVolume? endpointVolume = null;
            try
            {
                endpointVolume = ActivateEndpointVolume(device);
                endpointVolume.GetMute(out bool isMuted);
                muteStates.Add(isMuted);
            }
            finally
            {
                ReleaseComObject(endpointVolume);
            }
        }, errors);

        if (muteStates.Count == 0)
        {
            return MicrophoneStatus.Unknown;
        }

        return muteStates.Any(isMuted => !isMuted)
            ? MicrophoneStatus.On
            : MicrophoneStatus.Off;
    }

    public SetMuteResult SetMuteForDefaultCaptureEndpoints(bool muted)
    {
        List<string> errors = [];
        int changedCount = ForEachDefaultCaptureEndpoint((device, _) =>
        {
            IAudioEndpointVolume? endpointVolume = null;
            try
            {
                endpointVolume = ActivateEndpointVolume(device);
                Guid eventContext = Guid.Empty;
                endpointVolume.SetMute(muted, ref eventContext);
            }
            finally
            {
                ReleaseComObject(endpointVolume);
            }
        }, errors);

        if (changedCount == 0)
        {
            throw new InvalidOperationException(BuildEndpointUnavailableMessage(errors));
        }

        return new SetMuteResult(changedCount, errors.AsReadOnly());
    }

    private static int ForEachDefaultCaptureEndpoint(Action<IMMDevice, ERole> action, List<string> errors)
    {
        IMMDeviceEnumerator? enumerator = null;

        try
        {
            enumerator = (IMMDeviceEnumerator)(object)new MMDeviceEnumerator();
            HashSet<string> visitedDeviceIds = new(StringComparer.OrdinalIgnoreCase);
            int handledCount = 0;

            foreach (ERole role in DefaultRoles)
            {
                IMMDevice? device = null;

                try
                {
                    enumerator.GetDefaultAudioEndpoint(EDataFlow.eCapture, role, out device);
                    device.GetId(out string deviceId);

                    if (!visitedDeviceIds.Add(deviceId))
                    {
                        continue;
                    }

                    action(device, role);
                    handledCount++;
                }
                catch (Exception ex) when (IsExpectedAudioException(ex))
                {
                    errors.Add($"{GetRoleName(role)}：{DescribeException(ex)}");
                }
                finally
                {
                    ReleaseComObject(device);
                }
            }

            return handledCount;
        }
        catch (Exception ex) when (IsExpectedAudioException(ex))
        {
            errors.Add($"初始化音频设备枚举器失败：{DescribeException(ex)}");
            return 0;
        }
        finally
        {
            ReleaseComObject(enumerator);
        }
    }

    private static IAudioEndpointVolume ActivateEndpointVolume(IMMDevice device)
    {
        Guid endpointVolumeId = typeof(IAudioEndpointVolume).GUID;
        device.Activate(ref endpointVolumeId, ClsCtx.All, IntPtr.Zero, out object endpointVolume);
        return (IAudioEndpointVolume)endpointVolume;
    }

    private static bool IsExpectedAudioException(Exception ex)
    {
        return ex is COMException
            or InvalidCastException
            or InvalidOperationException;
    }

    private static string BuildEndpointUnavailableMessage(IReadOnlyList<string> errors)
    {
        StringBuilder message = new("没有找到可用的默认录音设备，或无法访问麦克风音频端点。");

        if (errors.Count > 0)
        {
            message.AppendLine();
            message.AppendLine();
            message.AppendLine("详细信息：");

            foreach (string error in errors)
            {
                message.AppendLine($"- {error}");
            }
        }

        return message.ToString();
    }

    private static string DescribeException(Exception ex)
    {
        return ex is COMException comException
            ? $"{comException.Message} (HRESULT 0x{comException.ErrorCode:X8})"
            : ex.Message;
    }

    private static string GetRoleName(ERole role)
    {
        return role switch
        {
            ERole.eConsole => "默认设备",
            ERole.eMultimedia => "默认多媒体设备",
            ERole.eCommunications => "默认通信设备",
            _ => role.ToString()
        };
    }

    private static void ReleaseComObject(object? comObject)
    {
        if (comObject is not null && Marshal.IsComObject(comObject))
        {
            Marshal.ReleaseComObject(comObject);
        }
    }

    public sealed record SetMuteResult(int ChangedEndpointCount, IReadOnlyList<string> Errors);

    private enum EDataFlow
    {
        eRender = 0,
        eCapture = 1,
        eAll = 2
    }

    private enum ERole
    {
        eConsole = 0,
        eMultimedia = 1,
        eCommunications = 2
    }

    [Flags]
    private enum ClsCtx : uint
    {
        InprocServer = 0x1,
        InprocHandler = 0x2,
        LocalServer = 0x4,
        RemoteServer = 0x10,
        All = InprocServer | InprocHandler | LocalServer | RemoteServer
    }

    [Flags]
    private enum DeviceState : uint
    {
        Active = 0x00000001,
        Disabled = 0x00000002,
        NotPresent = 0x00000004,
        Unplugged = 0x00000008,
        All = Active | Disabled | NotPresent | Unplugged
    }

    [ComImport]
    [Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    private sealed class MMDeviceEnumerator
    {
    }

    [ComImport]
    [Guid("A95664D2-9614-4F35-A746-DE8DB63617E6")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceEnumerator
    {
        void EnumAudioEndpoints(EDataFlow dataFlow, DeviceState dwStateMask, out IMMDeviceCollection ppDevices);

        void GetDefaultAudioEndpoint(EDataFlow dataFlow, ERole role, out IMMDevice ppEndpoint);

        void GetDevice(
            [MarshalAs(UnmanagedType.LPWStr)] string pwstrId,
            out IMMDevice ppDevice);

        void RegisterEndpointNotificationCallback(IMMNotificationClient pClient);

        void UnregisterEndpointNotificationCallback(IMMNotificationClient pClient);
    }

    [ComImport]
    [Guid("0BD7A1BE-7A1A-44DB-8397-C0B4782F1D93")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceCollection
    {
        void GetCount(out uint pcDevices);

        void Item(uint nDevice, out IMMDevice ppDevice);
    }

    [ComImport]
    [Guid("D666063F-1587-4E43-81F1-B948E807363F")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDevice
    {
        void Activate(
            ref Guid iid,
            ClsCtx dwClsCtx,
            IntPtr pActivationParams,
            [MarshalAs(UnmanagedType.IUnknown)] out object ppInterface);

        void OpenPropertyStore(uint stgmAccess, out IPropertyStore ppProperties);

        void GetId([MarshalAs(UnmanagedType.LPWStr)] out string ppstrId);

        void GetState(out DeviceState pdwState);
    }

    [ComImport]
    [Guid("5CDF2C82-841E-4546-9722-0CF74078229A")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioEndpointVolume
    {
        void RegisterControlChangeNotify(IntPtr pNotify);

        void UnregisterControlChangeNotify(IntPtr pNotify);

        void GetChannelCount(out uint pnChannelCount);

        void SetMasterVolumeLevel(float fLevelDB, ref Guid pguidEventContext);

        void SetMasterVolumeLevelScalar(float fLevel, ref Guid pguidEventContext);

        void GetMasterVolumeLevel(out float pfLevelDB);

        void GetMasterVolumeLevelScalar(out float pfLevel);

        void SetChannelVolumeLevel(uint nChannel, float fLevelDB, ref Guid pguidEventContext);

        void SetChannelVolumeLevelScalar(uint nChannel, float fLevel, ref Guid pguidEventContext);

        void GetChannelVolumeLevel(uint nChannel, out float pfLevelDB);

        void GetChannelVolumeLevelScalar(uint nChannel, out float pfLevel);

        void SetMute([MarshalAs(UnmanagedType.Bool)] bool bMute, ref Guid pguidEventContext);

        void GetMute([MarshalAs(UnmanagedType.Bool)] out bool pbMute);

        void GetVolumeStepInfo(out uint pnStep, out uint pnStepCount);

        void VolumeStepUp(ref Guid pguidEventContext);

        void VolumeStepDown(ref Guid pguidEventContext);

        void QueryHardwareSupport(out uint pdwHardwareSupportMask);

        void GetVolumeRange(out float pflVolumeMindB, out float pflVolumeMaxdB, out float pflVolumeIncrementdB);
    }

    [ComImport]
    [Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPropertyStore
    {
        void GetCount(out uint cProps);

        void GetAt(uint iProp, out PropertyKey pkey);

        void GetValue(ref PropertyKey key, IntPtr pv);

        void SetValue(ref PropertyKey key, IntPtr propvar);

        void Commit();
    }

    [ComImport]
    [Guid("7991EEC9-7E89-4D85-8390-6C703CEC60C0")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMNotificationClient
    {
        void OnDeviceStateChanged([MarshalAs(UnmanagedType.LPWStr)] string pwstrDeviceId, DeviceState dwNewState);

        void OnDeviceAdded([MarshalAs(UnmanagedType.LPWStr)] string pwstrDeviceId);

        void OnDeviceRemoved([MarshalAs(UnmanagedType.LPWStr)] string pwstrDeviceId);

        void OnDefaultDeviceChanged(EDataFlow flow, ERole role, [MarshalAs(UnmanagedType.LPWStr)] string pwstrDefaultDeviceId);

        void OnPropertyValueChanged([MarshalAs(UnmanagedType.LPWStr)] string pwstrDeviceId, PropertyKey key);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PropertyKey
    {
        public Guid FmtId;
        public uint Pid;
    }
}
