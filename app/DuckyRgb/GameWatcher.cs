using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace DuckyRgb;

/// <summary>
/// Per-app profiles: when an app that has a profile linked to it comes to the front, that profile is
/// applied; when it is no longer in front, the lighting from before comes back.
/// </summary>
public sealed class GameWatcher
{
    readonly Keyboard _keyboard;
    readonly Settings _settings;
    readonly Action<Profile> _apply;
    readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(2) };
    string? _activeApp;            // linked app whose profile is showing
    Profile? _before;              // lighting to return to
    bool _busy;

    public GameWatcher(Keyboard keyboard, Settings settings, Action<Profile> apply)
    {
        _keyboard = keyboard;
        _settings = settings;
        _apply = apply;
        _timer.Tick += async (_, _) => await CheckAsync();
        _timer.Start();
    }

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
                if (_activeApp is null) _before = await Task.Run(Snapshot);     // remember what to return to
                _activeApp = linked;
                _apply(profile);
            }
            else
            {
                _activeApp = null;
                if (_before is not null) _apply(_before);
                _before = null;
            }
        }
        finally { _busy = false; }
    }

    Profile? Snapshot()
    {
        var state = _keyboard.Read();
        if (state is null) return null;
        var leds = _keyboard.ReadLeds(Keyboard.LedCount) ?? [];
        return Profile.From("(before)", state.Value, leds);
    }

    [DllImport("user32.dll")]
    static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
}
