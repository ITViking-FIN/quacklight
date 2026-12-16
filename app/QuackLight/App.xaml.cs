using System.Windows;
using WinForms = System.Windows.Forms;

namespace QuackLight;

/// <summary>
/// One program, two faces. Started as "QuackLightSetup.exe" (or with --setup) it is the installer wizard;
/// otherwise it is the tray tool.
/// </summary>
public partial class App : Application
{
    Mutex? _single;
    WinForms.NotifyIcon? _tray;
    Keyboard[] _keyboards = [];
    Flyout? _flyout;
    PowerWatcher? _power;
    GameWatcher? _games;
    Settings _settings = new();
    int _lightsBackTries;
    bool _lightsWanted = true, _retryPending;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        // An error in a click or timer handler must not take the tray icon away without a word: note it and carry on.
        DispatcherUnhandledException += (_, a) => { Settings.LogError(a.Exception); a.Handled = true; };
        // do not keep the folder this was started from in use (it could not be renamed or removed meanwhile)
        try { Environment.CurrentDirectory = Path.GetTempPath(); } catch (Exception) { }

        try { Start(e.Args); }
        catch (Exception ex)
        {
            // without a window or tray icon there is nothing to carry on with: do not stay behind as an invisible process
            Settings.LogError(ex);
            Shutdown();
        }
    }

    void Start(string[] args)
    {
        if (args.Contains("--uninstall")) { Installer.Uninstall(); Shutdown(); return; }

        string exe = Path.GetFileNameWithoutExtension(Compat.ProcessPath);
        if (args.Contains("--setup") || exe.StartsWith("QuackLightSetup", StringComparison.OrdinalIgnoreCase))
        {
            ShutdownMode = ShutdownMode.OnMainWindowClose;
            MainWindow = new Setup();
            MainWindow.Show();
            return;
        }

        StartTray(args.Contains("--show"));
    }

    void StartTray(bool showPopup)
    {
        _single = new Mutex(true, "QuackLight.SingleInstance", out bool first);
        if (!first) { Shutdown(); return; }

        _settings = Settings.Load();
        _keyboards = [new One3Keyboard(), new OneXKeyboard()];
        _flyout = new Flyout(_keyboards, _settings);

        var menu = new WinForms.ContextMenuStrip();
        menu.Items.Add("Open", null, (_, _) => _flyout.Toggle(WinForms.Cursor.Position));
        var profiles = new WinForms.ToolStripMenuItem("Profiles");
        menu.Items.Add(profiles);
        var autostart = new WinForms.ToolStripMenuItem("Start with Windows") { CheckOnClick = true };
        autostart.Click += (_, _) => Autostart.Set(autostart.Checked);
        menu.Items.Add(autostart);
        var follow = new WinForms.ToolStripMenuItem("Lights off when the screen sleeps") { CheckOnClick = true };
        follow.Click += (_, _) => { _settings.FollowDisplay = follow.Checked; _settings.Save(); };
        menu.Items.Add(follow);
        menu.Opening += (_, _) =>
        {
            profiles.DropDownItems.Clear();
            foreach (var profile in ProfileStore.All())
                profiles.DropDownItems.Add(profile.Name, null, (_, _) => _flyout.ApplyProfile(profile));
            profiles.Enabled = profiles.DropDownItems.Count > 0;
            autostart.Checked = Autostart.IsEnabled;
            follow.Checked = _settings.FollowDisplay;
        };
        menu.Items.Add(new WinForms.ToolStripSeparator());
        menu.Items.Add("Exit", null, (_, _) => Shutdown());

        _tray = new WinForms.NotifyIcon
        {
            Icon = KeyboardIcon.CreateIcon(WinForms.SystemInformation.SmallIconSize.Width),
            Text = "QuackLight",
            ContextMenuStrip = menu,
            Visible = true,
        };
        _tray.MouseClick += (_, a) =>
        {
            if (a.Button == WinForms.MouseButtons.Left) _flyout.Toggle(WinForms.Cursor.Position);
        };

        _power = new PowerWatcher();
        _power.LightsWanted += OnLightsWanted;
        // lights we switched off before a shutdown or a crash come back now
        if (_settings.LightsAreOut) Task.Run(() => OnLightsWanted(true));

        _games = new GameWatcher(_keyboards, _settings, p => _flyout.ApplyProfile(p, store: false));

        if (showPopup) _flyout.Toggle(WinForms.Cursor.Position);
    }

    /// <summary>The displays went off or the PC is about to sleep (false), or they are back (true).</summary>
    void OnLightsWanted(bool on) => SetLights(on, retry: false);

    void SetLights(bool on, bool retry)
    {
        lock (_settings)
        {
            if (retry)
            {
                _retryPending = false;
                if (!_lightsWanted) return;             // the displays went off again meanwhile
            }
            else _lightsWanted = on;

            if (!on)
            {
                _lightsBackTries = 0;
                if (!_settings.FollowDisplay) return;
                foreach (var keyboard in _keyboards)
                {
                    byte effect = keyboard.LightsOut();
                    // 0: not there, or off already (by the user, or by us before): keep what we remembered
                    if (effect != 0) _settings.PowerOffEffects[keyboard.Id] = effect;
                }
            }
            else
            {
                if (!_settings.LightsAreOut) return;
                foreach (var keyboard in _keyboards)
                    if (_settings.PowerOffEffects.TryGetValue(keyboard.Id, out byte effect) && keyboard.LightsBack(effect))
                        _settings.PowerOffEffects.Remove(keyboard.Id);
                if (_settings.LightsAreOut)
                {
                    // right after a resume the keyboard may not be back on the bus yet: keep the effect and try
                    // again, quickly at first and then slowly, one chain at a time
                    if (!_retryPending)
                    {
                        _retryPending = true;
                        Task.Delay(++_lightsBackTries <= 10 ? 3000 : 30000).ContinueWith(_ => SetLights(true, retry: true));
                    }
                    _settings.Save();
                    return;
                }
                _lightsBackTries = 0;
            }
            _settings.Save();
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _power?.Dispose();
        if (_tray is not null) { _tray.Visible = false; _tray.Dispose(); }
        foreach (var keyboard in _keyboards) keyboard.Dispose();
        base.OnExit(e);
    }
}
