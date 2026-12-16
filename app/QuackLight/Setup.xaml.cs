using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace QuackLight;

/// <summary>
/// The installer wizard: find the keyboard, put it in update mode, install the firmware, install the app.
/// The keyboard must have been seen as a full-size One 3 RGB (Ducky's firmware or this project's) before
/// anything is written, because the bootloader itself does not say which model it belongs to.
/// </summary>
public partial class Setup : Window
{
    enum Page { Welcome, Find, Mode, Flash, App, Done }

    readonly DispatcherTimer _poll = new() { Interval = TimeSpan.FromMilliseconds(400) };
    readonly byte[]? _firmware = Installer.Firmware();
    Page _page;
    KeyboardSeen _seen = new(KeyboardKind.None);
    bool _modelConfirmed;          // seen as a One 3 RGB in normal mode, or confirmed by the user
    bool _startedOnQmk;            // it already runs this project's firmware: Fn + Esc is a shortcut into update mode
    bool _sawUnplugged, _busy, _flashed, _skipFirmware;
    bool _enteredUpdateModeHere;   // this run saw the keyboard working and then go into update mode: its firmware is whole
    volatile bool _eraseStarted;   // from here on the keyboard's firmware is incomplete until a flash succeeds

    public Setup()
    {
        InitializeComponent();
        HeaderIcon.Source = KeyboardIcon.Create();
        _poll.Tick += (_, _) => Poll();
        _poll.Start();
        Show(Page.Welcome);
    }

    void Show(Page page)
    {
        _page = page;
        var pages = new (Page id, UIElement view)[]
        {
            (Page.Welcome, PageWelcome), (Page.Find, PageFind), (Page.Mode, PageMode), (Page.Flash, PageFlash), (Page.App, PageApp), (Page.Done, PageDone),
        };
        foreach (var (id, view) in pages) view.Visibility = id == page ? Visibility.Visible : Visibility.Collapsed;
        StepText.Text = page == Page.Done ? "" : $"Step {(int)page + 1} of 5";
        Extra.Visibility = Visibility.Collapsed;
        Cancel.Visibility = page == Page.Done ? Visibility.Collapsed : Visibility.Visible;
        Next.Content = page switch { Page.Flash => "Install firmware", Page.App => "Install", Page.Done => "Finish", _ => "Next" };

        switch (page)
        {
            case Page.Welcome:
                Next.IsEnabled = Agree.IsChecked == true;
                break;
            case Page.Mode:
                _sawUnplugged = false;
                Shortcut.Visibility = _startedOnQmk ? Visibility.Visible : Visibility.Collapsed;
                Diagram.Highlight(KeyboardIcon.Accent, "D", "L");
                ModeStatus.Text = _startedOnQmk ? "Waiting for Fn + Esc, or for you to unplug the keyboard…" : "Waiting for you to unplug the keyboard…";
                Next.IsEnabled = false;
                break;
            case Page.Flash:
                _ = PrepareFlashAsync();
                break;
            case Page.App:
                Next.IsEnabled = true;
                if (_skipFirmware) AppIntro.Text = "This puts the tray tool on this PC, for your user account only; no administrator rights are needed.";
                break;
            case Page.Done:
                Next.IsEnabled = true;
                break;
        }
        Poll();
    }

    /// <summary>Looks at what is plugged in and moves the current page along.</summary>
    void Poll()
    {
        if (_busy || _page is Page.Welcome or Page.Flash or Page.App or Page.Done) return;
        _seen = Installer.Detect();

        if (_page == Page.Find)
        {
            ConfirmModel.Visibility = Visibility.Collapsed;
            Extra.Visibility = Visibility.Collapsed;
            switch (_seen.Kind)
            {
                case KeyboardKind.Stock:
                    FindStatus.Text = "Found: Ducky One 3 RGB";
                    FindDetail.Text = _seen.Detail.Length > 0 ? $"Running Ducky's firmware {_seen.Detail}." : "Running Ducky's firmware.";
                    _modelConfirmed = true; _startedOnQmk = false;
                    Next.IsEnabled = _firmware is not null;
                    break;
                case KeyboardKind.Qmk:
                    FindStatus.Text = "Found: Ducky One 3 RGB";
                    FindDetail.Text = "It already runs this project's firmware. “Next” installs the firmware version that comes with this setup; " +
                                      "“Skip firmware” leaves the keyboard as it is and only installs the tray tool.";
                    _modelConfirmed = true; _startedOnQmk = true;
                    Next.IsEnabled = _firmware is not null;
                    Extra.Content = "Skip firmware";
                    Extra.Visibility = Visibility.Visible;
                    break;
                case KeyboardKind.Bootloader:
                    FindStatus.Text = "Found a keyboard that is already in update mode";
                    FindDetail.Text = "In update mode a keyboard does not say which model it is. Continue only if you are sure.";
                    ConfirmModel.Visibility = Visibility.Visible;
                    _startedOnQmk = false;
                    Next.IsEnabled = _firmware is not null && ConfirmModel.IsChecked == true;
                    break;
                case KeyboardKind.OneX:
                    FindStatus.Text = "Found: Ducky One X Wireless";
                    FindDetail.Text = "This keyboard is controlled with the firmware it has, so nothing is installed on it. “Next” installs the tray tool. " +
                                      "Its lighting can be changed while it is connected by cable. If you also have a One 3 RGB to set up, connect it now.";
                    Next.IsEnabled = true;
                    break;
                case KeyboardKind.OtherModel:
                    FindStatus.Text = $"Found: Ducky {_seen.Detail}";
                    FindDetail.Text = "This model is not supported. The firmware in this setup is for the full-size One 3 RGB only, so nothing will be installed on it.";
                    Next.IsEnabled = false;
                    break;
                default:
                    FindStatus.Text = "Looking for the keyboard…";
                    FindDetail.Text = "No Ducky One 3 RGB or One X Wireless is connected yet.";
                    Next.IsEnabled = false;
                    break;
            }
            if (_firmware is null && _seen.Kind != KeyboardKind.OneX) FindDetail.Text = "This build of the setup contains no firmware, so it can only install the tray tool.";
        }
        else if (_page == Page.Mode)
        {
            if (_seen.Kind == KeyboardKind.Bootloader)
            {
                _enteredUpdateModeHere = true;
                Show(Page.Flash);
                return;
            }
            if (_startedOnQmk && _seen.Kind == KeyboardKind.Qmk) return;      // waiting for Fn + Esc
            if (_seen.Kind == KeyboardKind.None)
            {
                _sawUnplugged = true;
                Mark(Step1, true);
                ModeStatus.Text = "Unplugged. Now hold D and L, and plug the cable back in.";
            }
            else if (_sawUnplugged)
            {
                ModeStatus.Text = "The keyboard started normally, so D and L were not held at the moment it got power. Unplug it and try once more.";
                _sawUnplugged = false;
                Mark(Step1, false);
            }
        }
    }

    void Mark(TextBlock step, bool done) => step.Foreground = (Brush)FindResource(done ? "TextMuted" : "Text");

    // ---- firmware -------------------------------------------------------------------------

    ChipInfo? _chip;

    /// <summary>Reads the chip's identity and runs every check. Writes nothing.</summary>
    async Task PrepareFlashAsync()
    {
        Next.IsEnabled = false;
        FlashProgress.Visibility = FlashWarning.Visibility = Visibility.Hidden;
        FlashStatus.Text = "Checking the keyboard…";
        FlashDetail.Text = "";
        _busy = true;
        List<string> problems;
        try
        {
            (_chip, problems) = await Task.Run(() =>
            {
                using var isp = Isp.Open() ?? throw new InvalidOperationException("The keyboard in update mode could not be opened.");
                var chip = isp.Identify();
                return (chip, Isp.Problems(chip, _firmware!));
            });
        }
        catch (Exception ex)
        {
            FlashStatus.Text = "The keyboard did not answer.";
            FlashDetail.Text = ex.Message + " Unplug it, plug it in again and start over; nothing has been changed.";
            return;
        }
        finally { _busy = false; }

        if (!_modelConfirmed) problems.Insert(0, "The keyboard was not identified as a full-size One 3 RGB.");
        if (problems.Count > 0)
        {
            FlashStatus.Text = "This keyboard cannot be updated. Nothing has been changed.";
            FlashDetail.Text = string.Join("\n", problems) + "\n\nUnplug the keyboard and plug it in again to use it as before.";
            return;
        }
        FlashStatus.Text = "Ready to install.";
        FlashDetail.Text = $"The keyboard's chip was recognised and all checks passed. Firmware version {Installer.FirmwareId(_firmware!)}, " +
                           $"{_firmware!.Length / 1024} KB. “Install firmware” replaces the keyboard's current firmware.";
        Next.IsEnabled = true;
    }

    async Task FlashAsync()
    {
        Next.IsEnabled = Cancel.IsEnabled = false;
        _busy = true;
        FlashProgress.Value = 0;
        FlashProgress.Visibility = FlashWarning.Visibility = Visibility.Visible;
        FlashStatus.Text = "Installing the firmware…";
        FlashDetail.Text = "";
        try
        {
            await Task.Run(() =>
            {
                using var isp = Isp.Open() ?? throw new InvalidOperationException("The keyboard in update mode could not be opened.");
                var chip = isp.Identify();
                if (chip != _chip || Isp.Problems(chip, _firmware!).Count > 0) throw new InvalidOperationException("The keyboard changed since it was checked.");
                _eraseStarted = true;
                isp.Flash(_firmware!, (done, total) => Dispatcher.BeginInvoke(() => FlashProgress.Value = (double)done / total));
                isp.RunFirmware();
            });
            _flashed = true;
            FlashWarning.Visibility = Visibility.Hidden;
            FlashStatus.Text = "Starting the keyboard…";
            bool back = await Task.Run(() => Installer.WaitFor(k => k.Kind == KeyboardKind.Qmk, 15));
            if (!back)
            {
                FlashStatus.Text = "The firmware was written, but the keyboard has not come back yet.";
                FlashDetail.Text = "Unplug it and plug it in again. If its lights come on, continue with “Next”.";
                Next.Content = "Next";
                Next.IsEnabled = true;
                return;
            }
            Show(Page.App);
        }
        catch (Exception ex)
        {
            FlashWarning.Visibility = Visibility.Hidden;
            FlashStatus.Text = "The installation did not finish.";
            FlashDetail.Text = ex.Message + "\n\n" + (_eraseStarted
                ? "The keyboard's firmware is now incomplete, so it cannot start normally. Leave it plugged in and choose “Try again”. " +
                  "If it was unplugged, hold D and L while plugging it in again, then choose “Try again”. " +
                  "If that keeps failing, the project page explains how to put Ducky's firmware back."
                : "Nothing has been changed on the keyboard. “Try again” repeats the installation. If the keyboard was unplugged, hold D and L while plugging it in " +
                  "before trying again; plugged in without holding any keys it starts as it was.");
            Next.Content = "Try again";
            Next.IsEnabled = true;
        }
        finally
        {
            _busy = false;
            Cancel.IsEnabled = true;
        }
    }

    // ---- buttons --------------------------------------------------------------------------

    void Agree_Click(object sender, RoutedEventArgs e) => Next.IsEnabled = Agree.IsChecked == true;

    void ConfirmModel_Click(object sender, RoutedEventArgs e)
    {
        _modelConfirmed = ConfirmModel.IsChecked == true;
        Poll();
    }

    void Extra_Click(object sender, RoutedEventArgs e)
    {
        _skipFirmware = true;
        Show(Page.App);
    }

    async void Next_Click(object sender, RoutedEventArgs e)
    {
        switch (_page)
        {
            case Page.Welcome: Show(Page.Find); break;
            case Page.Find:
                if (_seen.Kind == KeyboardKind.OneX) { _skipFirmware = true; Show(Page.App); }
                else Show(_seen.Kind == KeyboardKind.Bootloader ? Page.Flash : Page.Mode);
                break;
            case Page.Flash:
                if (_flashed) Show(Page.App); else await FlashAsync();
                break;
            case Page.App:
                try
                {
                    Next.IsEnabled = false;
                    bool autostart = StartWithWindows.IsChecked == true;
                    await Task.Run(() => Installer.InstallApp(autostart));
                    Show(Page.Done);
                }
                catch (Exception ex)
                {
                    AppError.Text = "The tray tool could not be installed: " + ex.Message;
                    Next.IsEnabled = true;
                }
                break;
            case Page.Done:
                try { Process.Start(new ProcessStartInfo(Installer.InstalledExe, "--show") { UseShellExecute = true }); } catch (Exception) { }
                Close();
                break;
        }
    }

    void Cancel_Click(object sender, RoutedEventArgs e) => Close();

    protected override void OnClosing(CancelEventArgs e)
    {
        if (_busy && FlashWarning.Visibility == Visibility.Visible) e.Cancel = true;      // never close in the middle of writing
        if (!e.Cancel && _enteredUpdateModeHere && !_eraseStarted)
        {
            // Leaving before anything was written: start the keyboard's firmware again if it is waiting in update mode.
            // Never once the erase has begun, and never for a keyboard that was already in update mode when the
            // wizard found it (an earlier attempt may have failed): an incomplete firmware must not be started.
            try { using var isp = Isp.Open(waitSeconds: 0); isp?.RunFirmware(); } catch (Exception) { }
        }
        base.OnClosing(e);
    }
}
