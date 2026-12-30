using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;

namespace QuackLight;

public partial class Flyout : Window
{
    readonly Keyboard[] _all;
    Keyboard _keyboard;            // the one the popup shows
    List<Keyboard> _present = [];  // those that answered when the popup opened
    readonly Settings _settings;
    LightState _state = new(1, 128, 0, 255, 127);
    bool _loading = true;          // true while the controls are being set from code (and while the window is built)
    bool _ledsKnown;               // the painted picture shows the keyboard's real per-key colours
    bool _dirty;                   // something changed since the popup opened
    readonly Dictionary<byte, (Border frame, Border picture, TextBlock label)> _tiles = [];
    DateTime _hiddenAt;
    System.Drawing.Point _anchor;  // where the tray icon was clicked, in screen pixels

    public Flyout(Keyboard[] keyboards, Settings settings)
    {
        InitializeComponent();
        _all = keyboards;
        _settings = settings;
        _keyboard = _all.FirstOrDefault(k => k.Id == _settings.Keyboard) ?? _all[0];
        HeaderIcon.Source = KeyboardIcon.Create();
        Wheel.ColorChanged += (_, _) => OnWheelChanged();
        Keys.KeyPainted += PaintKey;
        Keys.ColorPicked += PickColor;
        Deactivated += (_, _) => Dismiss();
        SizeChanged += (_, _) => { if (IsVisible) Place(); };
        PreviewKeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.Escape) Dismiss(); };
        BuildEffectTiles();
        ShowProfiles();
        SetAdvanced(_settings.AdvancedOpen);
        ShowState(connected: false);
    }

    /// <summary>Opens the popup above the clicked tray icon, or closes it if it is open.</summary>
    public void Toggle(System.Drawing.Point cursor)
    {
        if (IsVisible) { Dismiss(); return; }
        // the click that closed the popup (by taking focus away) must not reopen it
        if ((DateTime.UtcNow - _hiddenAt).TotalMilliseconds < 300) return;
        _anchor = cursor;
        _dirty = false;
        FitWidth();
        Show();
        Place();
        Activate();
        _ = RefreshAsync();
    }

    void Dismiss()
    {
        if (!IsVisible) return;
        _hiddenAt = DateTime.UtcNow;
        Hide();
        if (_dirty)
        {
            _keyboard.SaveToKeyboard();      // keep the lighting after a replug
            _dirty = false;
        }
        _settings.Save();
    }

    async Task RefreshAsync()
    {
        var states = await Task.Run(() => _all.Select(k => (keyboard: k, state: k.Read())).ToList());
        _present = [.. states.Where(s => s.state is not null).Select(s => s.keyboard)];
        // stay with the chosen keyboard if it is there; otherwise show one that is
        var show = _present.Contains(_keyboard) ? _keyboard : _present.FirstOrDefault() ?? _keyboard;
        if (show != _keyboard) Use(show);
        Switch.Content = _keyboard.Name + "  \uE70D";
        Switch.Visibility = _present.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
        var read = states.First(s => s.keyboard == _keyboard).state;
        var keyboard = _keyboard;
        var leds = read is null ? null : await Task.Run(keyboard.ReadLeds);
        if (keyboard != _keyboard) return;         // switched meanwhile
        _ledsKnown = leds is not null;
        if (leds is not null) Keys.SetColors([.. leds.Select(l => Color.FromRgb(l.r, l.g, l.b))]);
        if (read is { } state)
        {
            _state = state;
            if (state.Effect != 0) Last = state.Effect;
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
        Tail.Value = Math.Round(_state.ScannerTail * 100 / 255.0);
        Return.Value = _state.ScannerReturn;
        Stars.Value = _state.StarInterval;
        Wheel.SetColor(_state.Hue * 360 / 256.0, _state.Sat / 255.0);
        _loading = false;
        UpdateLabels(connected);
    }

    void UpdateLabels(bool connected = true)
    {
        bool on = _state.Effect != 0;
        Power.IsChecked = connected && on;
        var effect = CurrentEffect;
        EffectHint.Visibility = effect.UsesColor ? Visibility.Hidden : Visibility.Visible;
        Controls.Opacity = connected && on ? 1 : 0.4;
        Wheel.Opacity = effect.UsesColor ? 1 : 0.45;
        BrightnessText.Text = $"{Brightness.Value:0}%";
        SpeedText.Text = $"{Speed.Value:0}%";
        TailText.Text = $"{Tail.Value:0}%";
        ReturnText.Text = $"{Return.Value:0}%";
        StarsText.Text = $"{Stars.Value:0} s";
        Painter.Visibility = _keyboard.ShowsKeyColors(effect.Id) ? Visibility.Visible : Visibility.Collapsed;
        TailRow.Visibility = effect.Id == _keyboard.ScannerEffect ? Visibility.Visible : Visibility.Collapsed;
        StarsRow.Visibility = effect.Id == _keyboard.StarsEffect ? Visibility.Visible : Visibility.Collapsed;
        UpdateTiles();
    }

    /// <summary>The effect that is showing, or the one to return to while the lights are off.</summary>
    Effect CurrentEffect
    {
        get
        {
            byte id = _state.Effect != 0 ? _state.Effect : Last;
            return _keyboard.Effects.FirstOrDefault(e => e.Id == id) ?? _keyboard.Effects[0];
        }
    }

    /// <summary>The shown keyboard's effect to return to when its lights are switched back on.</summary>
    byte Last
    {
        get => _settings.LastEffects.TryGetValue(_keyboard.Id, out byte id) ? id : _keyboard.Effects[0].Id;
        set => _settings.LastEffects[_keyboard.Id] = value;
    }

    /// <summary>Makes another keyboard the one the popup shows.</summary>
    void Use(Keyboard keyboard)
    {
        if (_dirty) { _keyboard.SaveToKeyboard(); _dirty = false; }
        _keyboard = keyboard;
        _settings.Keyboard = keyboard.Id;
        _ledsKnown = false;
        BuildEffectTiles();
        ShowProfiles();
    }

    void Switch_Click(object sender, RoutedEventArgs e)
    {
        var menu = new ContextMenu { PlacementTarget = Switch, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
        foreach (var keyboard in _present)
        {
            var item = new MenuItem { Header = keyboard.Name, IsCheckable = true, IsChecked = keyboard == _keyboard };
            item.Click += (_, _) => { if (keyboard != _keyboard) { Use(keyboard); _ = RefreshAsync(); } };
            menu.Items.Add(item);
        }
        menu.IsOpen = true;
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
            if (_state.Effect != 0) Last = _state.Effect;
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

    void Tail_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_loading) return;
        _state.ScannerTail = (byte)Math.Round(Tail.Value * 255 / 100);
        Send();
    }

    void Return_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_loading) return;
        _state.ScannerReturn = (byte)Math.Round(Return.Value);
        Send();
    }

    void Stars_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_loading) return;
        _state.StarInterval = (byte)Math.Round(Stars.Value);
        Send();
    }

    // ---- profiles -------------------------------------------------------------------------

    void ShowProfiles()
    {
        var profiles = ProfileStore.All().Where(p => p.Keyboard == _keyboard.Id).ToList();     // a profile fits one keyboard model
        ProfileList.Children.Clear();
        NoProfiles.Visibility = profiles.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        foreach (var profile in profiles)
        {
            var apply = new Button
            {
                Style = (Style)FindResource("Flat"), Content = profile.Name, FontSize = 12, Padding = new Thickness(12, 5, 4, 6),
                Foreground = (Brush)FindResource("Text"), ToolTip = "Apply this profile",
            };
            apply.Click += (_, _) => { ApplyProfile(profile); ProfileName.Text = profile.Name; };

            // delete asks once more: the first click turns the cross into "Delete?"
            var remove = new Button { Style = (Style)FindResource("Flat"), FontSize = 11, Padding = new Thickness(4, 5, 10, 6), ToolTip = "Delete this profile" };
            void Reset() => remove.Content = new TextBlock { Text = "\uE711", FontFamily = (FontFamily)FindResource("Icons"), FontSize = 9 };
            Reset();
            remove.Click += (_, _) =>
            {
                if (remove.Content is string) { DeleteProfile(profile); ShowProfiles(); }
                else remove.Content = "Delete?";
            };
            remove.MouseLeave += (_, _) => Reset();

            bool linkedNow = _settings.AppProfiles.Values.Any(v => v.Equals(profile.Name, StringComparison.OrdinalIgnoreCase));
            var link = new Button
            {
                Style = (Style)FindResource("Flat"), Padding = new Thickness(4, 5, 4, 6), ToolTip = "Use this profile automatically while an app is in front",
                Content = new TextBlock { Text = "\uE71B", FontFamily = (FontFamily)FindResource("Icons"), FontSize = 11 },
            };
            if (linkedNow) link.Foreground = (Brush)FindResource("Accent");
            link.Click += (_, _) => ShowAppLinks(link, profile);

            var row = new StackPanel { Orientation = Orientation.Horizontal };
            row.Children.Add(apply);
            row.Children.Add(link);
            row.Children.Add(remove);
            ProfileList.Children.Add(new Border
            {
                Child = row, Background = (Brush)FindResource("Track"), CornerRadius = new CornerRadius(13), Margin = new Thickness(0, 0, 6, 6),
            });
        }
    }

    /// <summary>Menu of apps to link a profile to: the linked ones, and the apps that have a window open now.</summary>
    void ShowAppLinks(Button anchor, Profile profile)
    {
        var menu = new ContextMenu { PlacementTarget = anchor, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
        menu.Items.Add(new MenuItem { Header = $"Use \"{profile.Name}\" while this app is in front:", IsEnabled = false });
        var apps = _settings.AppProfiles.Keys.Concat(GameWatcher.AppsWithWindows()).Distinct(StringComparer.OrdinalIgnoreCase)
                            .OrderBy(a => a, StringComparer.OrdinalIgnoreCase);
        foreach (string app in apps)
        {
            _settings.AppProfiles.TryGetValue(app, out string? current);
            bool mine = profile.Name.Equals(current, StringComparison.OrdinalIgnoreCase);
            var item = new MenuItem
            {
                Header = current is null || mine ? app : $"{app}   (now: {current})", IsCheckable = true, IsChecked = mine,
            };
            item.Click += (_, _) =>
            {
                if (item.IsChecked) _settings.AppProfiles[app] = profile.Name; else _settings.AppProfiles.Remove(app);
                _settings.Save();
                ShowProfiles();
            };
            menu.Items.Add(item);
        }
        menu.IsOpen = true;
    }

    /// <summary>Sends a profile to the keyboard and shows it in the controls.</summary>
    /// <param name="store">Also store it in the keyboard (not wanted for automatic switches, to spare its memory).</param>
    public void ApplyProfile(Profile profile, bool store = true)
    {
        var keyboard = _all.FirstOrDefault(k => k.Id == profile.Keyboard);
        if (keyboard is null) return;              // for a keyboard model this version does not know
        var state = profile.State;
        if (state.Effect != 0) _settings.LastEffects[keyboard.Id] = state.Effect;
        var leds = profile.LedColors();
        bool withLeds = leds.Length > 0 && leds.Length == keyboard.LedCount;
        if (withLeds)
            foreach (var group in leds.Select((c, i) => (c, i)).GroupBy(x => x.c, x => x.i))
                keyboard.SetLeds(group, group.Key.r, group.Key.g, group.Key.b);
        keyboard.Apply(state, all: true);
        if (keyboard != _keyboard)                 // not the one the popup shows: nothing to update here
        {
            if (store) keyboard.SaveToKeyboard();
            return;
        }
        _state = state;
        if (withLeds && leds.Length == Keys.LedCount)
        {
            _ledsKnown = true;
            Keys.SetColors([.. leds.Select(l => Color.FromRgb(l.r, l.g, l.b))]);
        }
        if (IsVisible)
        {
            _dirty = true;                     // stored in the keyboard when the popup closes
            ShowState(connected: true);
        }
        else if (store)
        {
            _keyboard.SaveToKeyboard();
        }
    }

    void DeleteProfile(Profile profile)
    {
        try { ProfileStore.Delete(profile); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return; }     // still listed, so the user sees it
        // links to a profile that is gone would never apply again
        foreach (var app in _settings.AppProfiles.Where(l => l.Value.Equals(profile.Name, StringComparison.OrdinalIgnoreCase)).Select(l => l.Key).ToList())
            _settings.AppProfiles.Remove(app);
        _settings.Save();
    }

    void SaveProfile_Click(object sender, RoutedEventArgs e)
    {
        string name = ProfileStore.CleanName(ProfileName.Text);
        if (name.Length == 0) { ProfileName.Focus(); return; }
        // without a successful read the picture is not the keyboard's colours: then the profile carries none
        var leds = _ledsKnown && _keyboard.LedCount > 0 ? Keys.GetColors().Select(c => (c.R, c.G, c.B)) : [];
        try { ProfileStore.Save(Profile.From(name, _keyboard, _state, leds)); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, "The profile could not be saved: " + ex.Message, "QuackLight", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        ProfileName.Text = name;
        ShowProfiles();
    }

    void ProfileName_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == System.Windows.Input.Key.Enter) { SaveProfile_Click(sender, e); e.Handled = true; }
    }

    Color BrushColor => Eraser.IsChecked == true ? Colors.Black : ColorWheel.FromHsv(Wheel.Hue, Wheel.Saturation, 1);

    void PaintKey(KeyDef key) => Paint(key, BrushColor);

    void Paint(KeyDef key, Color c)
    {
        foreach (int led in key.Leds) Keys.SetLed(led, c);
        _keyboard.SetLeds(key.Leds, c.R, c.G, c.B);
        _dirty = true;
    }

    /// <summary>Right-click on a key: move the wheel to that key's colour.</summary>
    void PickColor(Color c)
    {
        double max = Math.Max(c.R, Math.Max(c.G, c.B)), min = Math.Min(c.R, Math.Min(c.G, c.B));
        if (max == 0) return;                               // a dark key has no colour to pick up
        double delta = max - min, hue = 0;
        if (delta > 0)
        {
            hue = max == c.R ? 60 * ((c.G - c.B) / delta % 6) : max == c.G ? 60 * ((c.B - c.R) / delta + 2) : 60 * ((c.R - c.G) / delta + 4);
        }
        Wheel.SetColor(hue, delta / max);
        Eraser.IsChecked = false;
        OnWheelChanged();
    }

    void FillAll_Click(object sender, RoutedEventArgs e) => Fill(ColorWheel.FromHsv(Wheel.Hue, Wheel.Saturation, 1));
    void ClearAll_Click(object sender, RoutedEventArgs e) => Fill(Colors.Black);

    readonly Random _random = new();

    void Randomise_Click(object sender, RoutedEventArgs e)
    {
        // any hue, but no pale or dark colours: those all look alike on the keys
        foreach (var key in Keys.AllKeys)
            Paint(key, ColorWheel.FromHsv(_random.NextDouble() * 360, 0.7 + 0.3 * _random.NextDouble(), 1));
        _ledsKnown = true;
    }

    void Fill(Color c)
    {
        Keys.SetColors([.. Enumerable.Repeat(c, Keys.LedCount)]);
        _ledsKnown = true;
        _keyboard.FillLeds(c.R, c.G, c.B);
        _dirty = true;
    }

    void SelectEffect(Effect effect)
    {
        Last = effect.Id;
        _state.Effect = effect.Id;             // choosing an effect also switches the lights on
        Send();
    }

    /// <summary>Builds one tile per effect, grouped by type.</summary>
    void BuildEffectTiles()
    {
        EffectGroups.Children.Clear();
        _tiles.Clear();
        foreach (var group in _keyboard.Effects.GroupBy(e => e.Group))
        {
            var tiles = new WrapPanel();
            foreach (var effect in group)
            {
                var picture = new Border { Width = 120, Height = 52, CornerRadius = new CornerRadius(10) };
                var frame = new Border
                {
                    Child = picture, CornerRadius = new CornerRadius(13), BorderThickness = new Thickness(2),
                    Padding = new Thickness(2), BorderBrush = Brushes.Transparent,
                };
                var label = new TextBlock { Text = effect.Name, FontSize = 12, Margin = new Thickness(0, 4, 0, 0), HorizontalAlignment = HorizontalAlignment.Center };
                var content = new StackPanel();
                content.Children.Add(frame);
                content.Children.Add(label);
                var tile = new Button { Style = (Style)FindResource("Flat"), Content = content, Margin = new Thickness(0, 0, 6, 6), ToolTip = effect.Name };
                tile.Click += (_, _) => SelectEffect(effect);
                tiles.Children.Add(tile);
                _tiles[effect.Id] = (frame, picture, label);
            }
            var block = new StackPanel { Margin = new Thickness(0, 0, 22, 8) };
            // a group never grows wider than the pane, so its tiles wrap instead of being cut off
            block.SetBinding(MaxWidthProperty, new System.Windows.Data.Binding("ActualWidth") { Source = EffectGroups });
            block.Children.Add(new TextBlock { Text = group.Key, FontSize = 12, Foreground = (Brush)FindResource("TextMuted"), Margin = new Thickness(4, 0, 0, 4) });
            block.Children.Add(tiles);
            EffectGroups.Children.Add(block);
        }
    }

    void UpdateTiles()
    {
        // which effects there are depends on the keyboard's firmware, which shows only once it is connected
        if (_keyboard.Effects.Length != _tiles.Count) BuildEffectTiles();
        byte current = CurrentEffect.Id;
        foreach (var effect in _keyboard.Effects)
        {
            var (frame, picture, label) = _tiles[effect.Id];
            picture.Background = EffectPreview.Create(effect, Wheel.Hue, Wheel.Saturation);
            bool selected = effect.Id == current;
            frame.BorderBrush = selected ? (Brush)FindResource("Accent") : Brushes.Transparent;
            label.Foreground = (Brush)FindResource(selected ? "Text" : "TextMuted");
        }
    }

    void AdvancedToggle_Click(object sender, RoutedEventArgs e) => SetAdvanced(AdvancedToggle.IsChecked == true);

    void SetAdvanced(bool open)
    {
        _settings.AdvancedOpen = open;
        AdvancedToggle.IsChecked = open;
        Advanced.Visibility = EffectsPane.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
        FitWidth();
        AdvancedChevron.Text = open ? "" : "";
    }

    void Gear_Click(object sender, RoutedEventArgs e)
    {
        var autostart = new MenuItem { Header = "Start with Windows", IsCheckable = true, IsChecked = Autostart.IsEnabled };
        autostart.Click += (_, _) => Autostart.Set(autostart.IsChecked);
        var follow = new MenuItem { Header = "Lights off when the screen sleeps", IsCheckable = true, IsChecked = _settings.FollowDisplay };
        follow.Click += (_, _) => { _settings.FollowDisplay = follow.IsChecked; _settings.Save(); };
        var exit = new MenuItem { Header = "Exit" };
        exit.Click += (_, _) => { Dismiss(); Application.Current.Shutdown(); };
        var menu = new ContextMenu { PlacementTarget = Gear, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
        menu.Items.Add(autostart);
        menu.Items.Add(follow);
        menu.Items.Add(new Separator());
        menu.Items.Add(exit);
        menu.IsOpen = true;
    }

    /// <summary>Compact popup, or a panel as wide as the screen allows when "Advanced options" is open.</summary>
    void FitWidth()
    {
        const double compact = 412, widest = 1520;
        double scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
        double screen = System.Windows.Forms.Screen.FromPoint(_anchor).WorkingArea.Width / scale;
        Width = _settings.AdvancedOpen ? Math.Min(screen, widest) : compact;
    }

    /// <summary>Puts the popup just above the taskbar, centred on the tray icon, with the pointer aimed at it.</summary>
    void Place()
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero) return;
        var area = System.Windows.Forms.Screen.FromPoint(_anchor).WorkingArea;
        double scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
        int w = (int)Math.Round(ActualWidth * scale), h = (int)Math.Round(ActualHeight * scale);

        int x = Compat.Clamp(_anchor.X - w / 2, area.Left, Math.Max(area.Left, area.Right - w));
        bool taskbarOnTop = _anchor.Y < area.Top;
        int y = taskbarOnTop ? area.Top : area.Bottom - h;
        SetWindowPos(hwnd, IntPtr.Zero, x, y, 0, 0, SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE);

        // pointer: only when the popup sits above the icon
        const double gridMargin = 16, caretHalf = 14, cornerClearance = 26;
        double caretX = (_anchor.X - x) / scale - gridMargin - caretHalf;
        double max = Card.ActualWidth - cornerClearance - caretHalf * 2;
        Caret.Margin = new Thickness(Compat.Clamp(caretX, cornerClearance, Math.Max(cornerClearance, max)), -1, 0, 0);
        Caret.Visibility = taskbarOnTop ? Visibility.Hidden : Visibility.Visible;
    }

    const uint SWP_NOSIZE = 0x0001, SWP_NOZORDER = 0x0004, SWP_NOACTIVATE = 0x0010;

    [DllImport("user32.dll")]
    static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
}
