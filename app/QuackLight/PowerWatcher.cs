using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace QuackLight;

/// <summary>
/// Tells the app when the keyboard lights should go dark and when they should come back:
/// the displays switching off or on, the PC going to sleep or waking, and Windows shutting down.
/// </summary>
public sealed class PowerWatcher : IDisposable
{
    const int WM_POWERBROADCAST = 0x0218, WM_ENDSESSION = 0x0016;
    const int PBT_APMSUSPEND = 0x0004, PBT_APMRESUMESUSPEND = 0x0007, PBT_POWERSETTINGCHANGE = 0x8013;
    static Guid ConsoleDisplayState = new("6FE69556-704A-47A0-8F24-C28D936FDA47");

    readonly HwndSource _window;
    readonly IntPtr _registration;

    /// <summary>false: switch the lights off now; true: bring them back.</summary>
    public event Action<bool>? LightsWanted;

    public PowerWatcher()
    {
        // a hidden top-level window: those receive the power and shutdown messages
        _window = new HwndSource(new HwndSourceParameters("QuackLight.Power") { Width = 0, Height = 0, WindowStyle = unchecked((int)0x80000000) });
        _window.AddHook(WndProc);
        _registration = RegisterPowerSettingNotification(_window.Handle, ref ConsoleDisplayState, 0);
    }

    IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_POWERBROADCAST)
        {
            switch ((int)wParam)
            {
                case PBT_APMSUSPEND: LightsWanted?.Invoke(false); break;
                case PBT_APMRESUMESUSPEND: LightsWanted?.Invoke(true); break;
                case PBT_POWERSETTINGCHANGE:
                    // POWERBROADCAST_SETTING: GUID (16 bytes), data length (4), data
                    if (Marshal.PtrToStructure<Guid>(lParam) == ConsoleDisplayState)
                    {
                        int state = Marshal.ReadInt32(lParam, 20);      // 0 off, 1 on, 2 dimmed
                        if (state == 0) LightsWanted?.Invoke(false);
                        else if (state == 1) LightsWanted?.Invoke(true);
                    }
                    break;
            }
        }
        else if (msg == WM_ENDSESSION && wParam != IntPtr.Zero)
        {
            LightsWanted?.Invoke(false);                                // shutting down or signing out
        }
        return IntPtr.Zero;
    }

    public void Dispose()
    {
        if (_registration != IntPtr.Zero) UnregisterPowerSettingNotification(_registration);
        _window.Dispose();
    }

    [DllImport("user32.dll", SetLastError = true)]
    static extern IntPtr RegisterPowerSettingNotification(IntPtr recipient, ref Guid setting, int flags);

    [DllImport("user32.dll")]
    static extern bool UnregisterPowerSettingNotification(IntPtr handle);
}
