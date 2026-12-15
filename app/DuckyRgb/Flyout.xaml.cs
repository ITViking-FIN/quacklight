using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;

namespace DuckyRgb;

public partial class Flyout : Window
{
    readonly Keyboard _keyboard;
    readonly Settings _settings;
    LightState _state = new(1, 128, 0, 255, 127);
    bool _loading;                 // true while the controls are being set from code
    bool _dirty;                   // something changed since the popup opened
    DateTime _hiddenAt;
    System.Drawing.Point _anchor;  // where the tray icon was clicked, in screen pixels

    public Flyout(Keyboard keyboard, Settings settings)
    {
        InitializeComponent();
        _keyboard = keyboard;
        _settings = settings;
        HeaderIcon.Source = KeyboardIcon.Create();
        Wheel.ColorChanged += (_, _) => OnWheelChanged();
        Deactivated += (_, _) => Close(save: true);
        SizeChanged += (_, _) => { if (IsVisible) Place(); };
        PreviewKeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.Escape) Close(save: true); };
        SetAdvanced(_settings.AdvancedOpen);
        ShowState(connected: false);
    }

    /// <summary>Opens the popup above the clicked tray icon, or closes it if it is open.</summary>
    public void Toggle(System.Drawing.Point cursor)
    {
        if (IsVisible) { Close(save: true); return; }
        // the click that closed the popup (by taking focus away) must not reopen it
        if ((DateTime.UtcNow - _hiddenAt).TotalMilliseconds < 300) return;
        _anchor = cursor;
        _dirty = false;
        Show();
        Place();
        Activate();
        _ = RefreshAsync();
    }

    void Close(bool save)
    {
        if (!IsVisible) return;
        _hiddenAt = DateTime.UtcNow;
        Hide();
        if (save && _dirty)
        {
            _keyboard.SaveToKeyboard();      // keep the lighting after a replug
            _dirty = false;
        }
        _settings.Save();
    }

    async Task RefreshAsync()
    {
        var read = await Task.Run(_keyboard.Read);
        if (read is { } state)
        {
            _state = state;
            if (state.Effect != 0) _settings.LastEffect = state.Effect;
        }
        ShowState(connected: read is not null);
    }

    void ShowState(bool connected)
    {
        _loading = true;
        Status.Visibility = connected ? Visibility.Collapsed : Visibility.Visible;
        Controls.IsEnabled = Power.IsEnabled = connected;
        Brightness.Value = Math.Round(_state.Brightness * 100 / 255.0);
        Speed.Value = Math.Round(_state.Speed * 100 / 255.0);
        Wheel.SetColor(_state.Hue * 360 / 256.0, _state.Sat / 255.0);
        _loading = false;
        UpdateLabels(connected);
    }

    void UpdateLabels(bool connected = true)
    {
        bool on = _state.Effect != 0;
        Power.IsChecked = connected && on;
        var effect = CurrentEffect;
        EffectName.Text = effect.Name;
        EffectHint.Visibility = effect.UsesColor ? Visibility.Hidden : Visibility.Visible;
        Controls.Opacity = connected && on ? 1 : 0.4;
        Wheel.Opacity = effect.UsesColor ? 1 : 0.45;
        BrightnessText.Text = $"{Brightness.Value:0}%";
        SpeedText.Text = $"{Speed.Value:0}%";
    }

    /// <summary>The effect that is showing, or the one to return to while the lights are off.</summary>
    Effect CurrentEffect
    {
        get
        {
            byte id = _state.Effect != 0 ? _state.Effect : _settings.LastEffect;
            return Keyboard.Effects.FirstOrDefault(e => e.Id == id) ?? Keyboard.Effects[0];
        }
    }

    void Send()
    {
        _dirty = true;
        _keyboard.Apply(_state);
        UpdateLabels();
    }

    void Power_Click(object sender, RoutedEventArgs e)
    {
        if (Power.IsChecked == true)
        {
            _state.Effect = CurrentEffect.Id;
        }
        else
        {
            if (_state.Effect != 0) _settings.LastEffect = _state.Effect;
            _state.Effect = 0;                 // effect 0 switches the LEDs off
        }
        Send();
    }

    void OnWheelChanged()
    {
        _state.Hue = (byte)((int)Math.Round(Wheel.Hue * 256 / 360) & 0xFF);
        _state.Sat = (byte)Math.Round(Wheel.Saturation * 255);
        Send();
    }

    void Brightness_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_loading) return;
        _state.Brightness = (byte)Math.Round(Brightness.Value * 255 / 100);
        Send();
    }

    void Speed_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_loading) return;
        _state.Speed = (byte)Math.Round(Speed.Value * 255 / 100);
        Send();
    }

    void PrevEffect_Click(object sender, RoutedEventArgs e) => StepEffect(-1);
    void NextEffect_Click(object sender, RoutedEventArgs e) => StepEffect(+1);

    void StepEffect(int step)
    {
        var all = Keyboard.Effects;
        int i = Array.IndexOf(all, CurrentEffect);
        var next = all[((i + step) % all.Length + all.Length) % all.Length];
        _settings.LastEffect = next.Id;
        _state.Effect = next.Id;               // choosing an effect also switches the lights on
        Send();
    }

    void AdvancedToggle_Click(object sender, RoutedEventArgs e) => SetAdvanced(AdvancedToggle.IsChecked == true);

    void SetAdvanced(bool open)
    {
        _settings.AdvancedOpen = open;
        AdvancedToggle.IsChecked = open;
        Advanced.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
        AdvancedChevron.Text = open ? "" : "";
    }

    void Gear_Click(object sender, RoutedEventArgs e)
    {
        var autostart = new MenuItem { Header = "Start with Windows", IsCheckable = true, IsChecked = Autostart.IsEnabled };
        autostart.Click += (_, _) => Autostart.Set(autostart.IsChecked);
        var exit = new MenuItem { Header = "Exit" };
        exit.Click += (_, _) => { Close(save: true); Application.Current.Shutdown(); };
        var menu = new ContextMenu { PlacementTarget = Gear, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
        menu.Items.Add(autostart);
        menu.Items.Add(new Separator());
        menu.Items.Add(exit);
        menu.IsOpen = true;
    }

    /// <summary>Puts the popup just above the taskbar, centred on the tray icon, with the pointer aimed at it.</summary>
    void Place()
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero) return;
        var area = System.Windows.Forms.Screen.FromPoint(_anchor).WorkingArea;
        double scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
        int w = (int)Math.Round(ActualWidth * scale), h = (int)Math.Round(ActualHeight * scale);

        int x = Math.Clamp(_anchor.X - w / 2, area.Left, Math.Max(area.Left, area.Right - w));
        bool taskbarOnTop = _anchor.Y < area.Top;
        int y = taskbarOnTop ? area.Top : area.Bottom - h;
        SetWindowPos(hwnd, IntPtr.Zero, x, y, 0, 0, SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE);

        // pointer: only when the popup sits above the icon
        const double gridMargin = 16, caretHalf = 14, cornerClearance = 26;
        double caretX = (_anchor.X - x) / scale - gridMargin - caretHalf;
        double max = Card.ActualWidth - cornerClearance - caretHalf * 2;
        Caret.Margin = new Thickness(Math.Clamp(caretX, cornerClearance, Math.Max(cornerClearance, max)), -1, 0, 0);
        Caret.Visibility = taskbarOnTop ? Visibility.Hidden : Visibility.Visible;
    }

    const uint SWP_NOSIZE = 0x0001, SWP_NOZORDER = 0x0004, SWP_NOACTIVATE = 0x0010;

    [DllImport("user32.dll")]
    static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
}
