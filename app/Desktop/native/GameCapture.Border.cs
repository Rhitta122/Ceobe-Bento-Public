using System;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
using Windows.Foundation;
using Windows.Security.Authorization.AppCapabilityAccess;

namespace Tide;

public sealed partial class GameCapture
{
    // SDK 20348. Late binding keeps normal window capture available on Windows 10 1903.
    private static readonly Guid AccessStatics = new("743ed370-06ec-5040-a58a-901f0f757095");
    private static readonly Guid Session3 = new("f2cdd966-22ae-5ea1-9596-3a289344c3be");
    private delegate int RequestAccess(IntPtr factory, int kind, out IntPtr operation);
    private delegate int ReadFlag(IntPtr session, out byte value);
    internal static bool CanAsk => OperatingSystem.IsWindowsVersionAtLeast(10, 0, 20348);

    // Called only in response to an explicit user action on the settings page.
    internal static async Task<AppCapabilityAccessStatus> RequestBorderlessAsync()
    {
        if (!CanAsk) return AppCapabilityAccessStatus.DeniedBySystem;
        var factory = Factory("Windows.Graphics.Capture.GraphicsCaptureAccess", AccessStatics);
        IntPtr raw = IntPtr.Zero;
        IAsyncOperation<AppCapabilityAccessStatus> operation;
        try
        {
            // GraphicsCaptureAccessKind.Borderless = 0. No request for Programmatic access.
            Check(Method<RequestAccess>(factory, 6)(factory, 0, out raw));
            if (raw == IntPtr.Zero) throw new InvalidOperationException();
            operation = WinRT.MarshalInterface<IAsyncOperation<AppCapabilityAccessStatus>>.FromAbi(raw);
        }
        finally { Release(ref raw); Release(ref factory); }
        return await operation;
    }

    private static bool TryWithoutBorder(IntPtr session)
    {
        IntPtr options = IntPtr.Zero;
        try
        {
            options = Query(session, Session3);
            return Method<SetFlag>(options, 7)(options, 0) >= 0 &&
                   Method<ReadFlag>(options, 6)(options, out byte required) >= 0 && required == 0;
        }
        catch (Exception) { return false; }
        finally { Release(ref options); }
    }
}