using System.Windows;
using WinForms = System.Windows.Forms;

namespace DuckyRgb;

public partial class App : Application
{
    Mutex? _single;
    WinForms.NotifyIcon? _tray;
    Keyboard? _keyboard;
    Flyout? _flyout;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _single = new Mutex(true, "DuckyRgb.SingleInstance", out bool first);
        if (!first) { Shutdown(); return; }

        _keyboard = new Keyboard();
        _flyout = new Flyout(_keyboard, Settings.Load());

        var menu = new WinForms.ContextMenuStrip();
        menu.Items.Add("Open", null, (_, _) => _flyout.Toggle(WinForms.Cursor.Position));
        var profiles = new WinForms.ToolStripMenuItem("Profiles");
        menu.Items.Add(profiles);
        menu.Opening += (_, _) =>
        {
            profiles.DropDownItems.Clear();
            foreach (var profile in ProfileStore.All())
                profiles.DropDownItems.Add(profile.Name, null, (_, _) => _flyout.ApplyProfile(profile));
            profiles.Enabled = profiles.DropDownItems.Count > 0;
        };
        var autostart = new WinForms.ToolStripMenuItem("Start with Windows") { CheckOnClick = true };
        autostart.Click += (_, _) => Autostart.Set(autostart.Checked);
        menu.Opening += (_, _) => autostart.Checked = Autostart.IsEnabled;
        menu.Items.Add(autostart);
        menu.Items.Add(new WinForms.ToolStripSeparator());
        menu.Items.Add("Exit", null, (_, _) => Shutdown());

        _tray = new WinForms.NotifyIcon
        {
            Icon = KeyboardIcon.CreateIcon(WinForms.SystemInformation.SmallIconSize.Width),
            Text = "RGB Keyboard",
            ContextMenuStrip = menu,
            Visible = true,
        };
        _tray.MouseClick += (_, a) =>
        {
            if (a.Button == WinForms.MouseButtons.Left) _flyout.Toggle(WinForms.Cursor.Position);
        };

        // "--show" opens the popup straight away (used for testing)
        if (e.Args.Contains("--show")) _flyout.Toggle(WinForms.Cursor.Position);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (_tray is not null) { _tray.Visible = false; _tray.Dispose(); }
        _keyboard?.Dispose();
        base.OnExit(e);
    }
}
