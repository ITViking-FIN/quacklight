using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace QuackLight;

/// <summary>
/// Per-app profiles: when an app that has a profile linked to it comes to the front, that profile is
/// applied; when it is no longer in front, the lighting from before comes back.
/// </summary>
public sealed class GameWatcher
{
    readonly Keyboard[] _keyboards;
    readonly Settings _settings;
    readonly Action<Profile> _apply;
    readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(2) };
    string? _activeApp;            // linked app whose profile is showing
    readonly Dictionary<string, Profile> _before = [];   // per keyboard: lighting to return to
    bool _busy;

    public GameWatcher(Keyboard[] keyboards, Settings settings, Action<Profile> apply)
    {
        _keyboards = keyboards;
        _settings = settings;
        _apply = apply;
        _timer.Tick += async (_, _) => await CheckAsync();
        _timer.Start();                // a fallback; the hook below reacts at once
        // Windows calls this on the thread that set the hook (the UI thread) whenever another window comes to the front.
        _onForeground = (_, _, _, _, _, _, _) => _ = CheckAsync();
        _hook = SetWinEventHook(EventSystemForeground, EventSystemForeground, IntPtr.Zero, _onForeground, 0, 0, 0 /* out of context */);
    }

    readonly WinEventProc _onForeground;       // kept in a field so that it is not collected while the hook is set
    readonly IntPtr _hook;

    /// <summary>Name of the process whose window is in front (without ".exe"), or null.</summary>
    public static string? ForegroundApp()
    {
        try
        {
            GetWindowThreadProcessId(GetForegroundWindow(), out uint pid);
            return pid == 0 ? null : Process.GetProcessById((int)pid).ProcessName;
        }
        catch (Exception) { return null; }
    }

    /// <summary>Apps that currently have a window, for the "link to app" menu.</summary>
    public static List<string> AppsWithWindows()
    {
        var names = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in Process.GetProcesses())
        {
            try { if (p.MainWindowHandle != IntPtr.Zero && p.MainWindowTitle.Length > 0) names.Add(p.ProcessName); }
            catch (Exception) { }
            finally { p.Dispose(); }
        }
        names.Remove(Process.GetCurrentProcess().ProcessName);
        return [.. names];
    }

    async Task CheckAsync()
    {
        if (_busy || _settings.AppProfiles.Count == 0 && _activeApp is null) return;
        if (_settings.LightsAreOut) return;           // lights are off for the display: a snapshot now would remember "off"
        string? app = ForegroundApp();
        if (app is null || app.Equals(Process.GetCurrentProcess().ProcessName, StringComparison.OrdinalIgnoreCase)) return;

        string? linked = _settings.AppProfiles.Keys.FirstOrDefault(k => k.Equals(app, StringComparison.OrdinalIgnoreCase));
        if (linked == _activeApp) return;

        _busy = true;
        try
        {
            if (linked is not null)
            {
                var profile = ProfileStore.All().FirstOrDefault(p => p.Name.Equals(_settings.AppProfiles[linked], StringComparison.OrdinalIgnoreCase));
                if (profile is null) return;
                Restore(except: profile.Keyboard);         // a profile for the other keyboard was showing
                if (!_before.ContainsKey(profile.Keyboard) && await Task.Run(() => Snapshot(profile.Keyboard)) is { } now)
                    _before[profile.Keyboard] = now;        // remember what to return to
                _activeApp = linked;
                _apply(profile);
            }
            else
            {
                _activeApp = null;
                Restore();
            }
        }
        finally { _busy = false; }
    }

    void Restore(string? except = null)
    {
        foreach (var id in _before.Keys.Where(k => k != except).ToList())
        {
            _apply(_before[id]);
            _before.Remove(id);
        }
    }

    Profile? Snapshot(string keyboardId)
    {
        var keyboard = _keyboards.FirstOrDefault(k => k.Id == keyboardId);
        var state = keyboard?.Read();
        if (keyboard is null || state is null) return null;
        return Profile.From("(before)", keyboard, state.Value, keyboard.ReadLeds() ?? []);
    }

    const uint EventSystemForeground = 3;

    delegate void WinEventProc(IntPtr hook, uint evt, IntPtr hwnd, int idObject, int idChild, uint thread, uint time);

    [DllImport("user32.dll")]
    static extern IntPtr SetWinEventHook(uint eventMin, uint eventMax, IntPtr module, WinEventProc proc, uint pid, uint thread, uint flags);

    [DllImport("user32.dll")]
    static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
}
