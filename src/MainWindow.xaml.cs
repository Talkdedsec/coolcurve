using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Interop;
using System.Windows.Threading;
using Microsoft.Win32;

namespace CoolCurve;

sealed partial class MainWindow : Window
{
    readonly Host _host;
    readonly DispatcherTimer _spin = new() { Interval = TimeSpan.FromMilliseconds(40) };
    readonly List<FanRow> _fans = [];

    sealed record FanRow(Rotor Rotor, TextBlock Name, TextBlock Speed, TextBlock Percent);

    public MainWindow(Host host)
    {
        _host = host;
        InitializeComponent();
        SourceInitialized += (_, _) =>
        {
            var handle = new WindowInteropHelper(this).Handle;
            int dark = 1, caption = 0x141414;
            DwmSetWindowAttribute(handle, 20, ref dark, 4); // dark title bar
            DwmSetWindowAttribute(handle, 35, ref caption, 4); // in the window's own colour; ignored before Windows 11
        };
        foreach (var c in Choices.All)
        {
            var button = new RadioButton { Tag = c, GroupName = "choice", Style = (Style)Resources["Choice"] };
            button.Click += (_, _) => Pick(c);
            ChoiceRow.Children.Add(button);
        }
        SettingsPopup.CustomPopupPlacementCallback = (popup, target, _) => [new(new(target.Width - popup.Width, target.Height + 6), PopupPrimaryAxis.None)];
        _spin.Tick += (_, _) => _fans.ForEach(f => f.Rotor.Step());
        IsVisibleChanged += (_, _) => Spin();
        StateChanged += (_, _) => Spin();
        Closed += (_, _) => _spin.Stop();
        Texts();
        Refresh();
        if (host.Last is { } r) Show(r);
        if (host.LastNotice is { } n) Say(n);
    }

    // Nobody sees it while hidden, and Windows has a setting for people who want no motion.
    void Spin() => _spin.IsEnabled = IsVisible && WindowState != WindowState.Minimized && SystemParameters.ClientAreaAnimation;

    public Choice? Selected => ChoiceRow.Children.Cast<RadioButton>().FirstOrDefault(b => b.IsChecked == true)?.Tag as Choice?;

    void Texts()
    {
        CpuLabel.Text = L.T("İşlemci", "CPU");
        GpuLabel.Text = L.T("Ekran kartı", "Graphics");
        HistoryLabel.Text = L.T("Son 5 dakika", "Last 5 minutes");
        HistoryLegend.Inlines.Clear();
        HistoryLegend.Inlines.Add(new Run(CpuLabel.Text) { Foreground = Theme.Accent });
        if (!_host.UsesProfile) HistoryLegend.Inlines.Add(new Run("   " + GpuLabel.Text));
        foreach (RadioButton b in ChoiceRow.Children) b.Content = Choices.Name((Choice)b.Tag);
        SettingsButton.Content = L.T("Ayarlar", "Settings");
        Startup.Content = L.T("Windows ile başlat", "Start with Windows");
        Battery.Content = L.T("Pilde Sessiz'e geç", "Use Quiet on battery");
        Heat.Content = L.T("95° olunca uyar", "Warn at 95°");
        Shortcut.Content = L.T("Ctrl+Alt+F ile mod değiştir", "Change mode with Ctrl+Alt+F");
        LanguageButton.Content = L.Turkish ? "Switch to English" : "Türkçeye geç";
        Import.Content = L.T("Başka laptop profili aç", "Open another laptop profile");
        BannerClose.Content = L.T("Kapat", "Dismiss");
        VersionText.Text = L.T("Sürüm ", "Version ") + typeof(MainWindow).Assembly.GetName().Version!.ToString(3);
        EmptyTitle.Text = L.T("Bu laptop kendiliğinden tanınmadı", "This laptop was not recognised");
        EmptyText.Text = (_host.Problem is { } p ? p + "\n\n" : "") + L.T(
            "Fanlarını yönetmek için laptop modeline ait bir profil dosyası (.json veya NBFC'nin .xml dosyası) ve PawnIO sürücüsü gerekir.",
            "To control its fans you need a profile file for your laptop model (.json or an NBFC .xml file) and the PawnIO driver.");
        EmptyImport.Content = L.T("Laptop profili aç", "Open laptop profile");
        EmptyDriver.Content = L.T("PawnIO sitesi", "PawnIO website");
    }

    public void Refresh()
    {
        var engine = _host.Engine;
        DeviceName.Text = engine?.Name ?? Machine.Model();
        Startup.IsChecked = _host.Startup;
        Battery.IsChecked = _host.Settings.QuietOnBattery;
        Heat.IsChecked = _host.Settings.HeatAlert;
        Shortcut.IsChecked = _host.Settings.Hotkey;
        ControlPanel.Visibility = engine != null ? Visibility.Visible : Visibility.Collapsed;
        EmptyPanel.Visibility = engine == null ? Visibility.Visible : Visibility.Collapsed;
        // Pointless, and risky, on a laptop that was recognised by itself.
        Import.Visibility = _host.UsesProfile ? Visibility.Visible : Visibility.Collapsed;
        GpuPanel.Visibility = _host.UsesProfile ? Visibility.Collapsed : Visibility.Visible;
        if (engine == null) return;
        var choice = _host.Current;
        foreach (RadioButton b in ChoiceRow.Children) b.IsChecked = (Choice)b.Tag == choice;
        Explain.Text = Choices.Explain(choice) + (_host.Settings.BeforeBattery != null ? L.T(" Pilde olduğun için seçildi.", " Picked because you are on battery.") : "") + (engine.Busy && engine.Mode == FanMode.Curve
            ? L.T(" Eğri yazılıyor, ilk seferde yarım dakika sürebilir.", " Writing the curve, the first time can take half a minute.") : "");
        Chart.Show(engine.Points, engine.Mode == FanMode.Curve);
    }

    public void Show(Reading r)
    {
        Cpu.Text = $"{r.Cpu}°";
        Cpu.Foreground = r.Cpu >= 90 ? Theme.Hot : Theme.Text;
        Gpu.Text = r.Gpu is { } g ? $"{g}°" : L.T("uykuda", "asleep");
        Gpu.FontSize = r.Gpu != null ? 34 : 18;
        Gpu.Foreground = r.Gpu >= 90 ? Theme.Hot : r.Gpu == null ? Theme.Muted : Theme.Text;
        Chart.ShowNow(r.Cpu, r.Fans.Count > 0 ? r.Fans[0].Percent : null);
        History.Show(_host.History);
        while (_fans.Count < r.Fans.Count) AddFan();
        for (var i = 0; i < r.Fans.Count; i++)
        {
            var (f, row) = (r.Fans[i], _fans[i]);
            if (row.Rotor.Percent > 0 != f.Percent > 0) row.Rotor.InvalidateVisual();
            row.Rotor.Percent = f.Percent;
            row.Name.Text = f.Name switch { "CPU" => L.T("İşlemci fanı", "CPU fan"), "GPU" => L.T("Ekran kartı fanı", "Graphics fan"), var n => n };
            row.Speed.Text = f.Rpm is { } rpm ? L.T($"{rpm} dev/dk", $"{rpm} rpm") : "";
            row.Percent.Text = L.Percent(f.Percent);
        }
    }

    void AddFan()
    {
        var row = new FanRow(new() { Width = 46, Height = 46, Margin = new(0, 0, 14, 0) },
            new() { Style = (Style)Resources["Small"], TextWrapping = TextWrapping.NoWrap, TextTrimming = TextTrimming.CharacterEllipsis },
            new() { FontSize = 16 }, new() { FontSize = 16, Foreground = Theme.Muted, VerticalAlignment = VerticalAlignment.Bottom, Margin = new(0, 0, 0, 4) });
        var line = new DockPanel { Margin = new(0, 12, 0, 0) };
        DockPanel.SetDock(row.Percent, Dock.Right);
        line.Children.Add(row.Rotor);
        line.Children.Add(row.Percent);
        line.Children.Add(new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { row.Name, row.Speed } });
        Fans.Children.Add(line);
        _fans.Add(row);
    }

    public void Say(string text)
    {
        Message.Text = text;
        Banner.Visibility = Visibility.Visible;
    }

    void BannerCloseClick(object? sender, RoutedEventArgs? e)
    {
        _host.ForgetNotice();
        Banner.Visibility = Visibility.Collapsed;
    }

    void Pick(Choice choice)
    {
        BannerCloseClick(null, null);
        _host.Pick(choice);
    }

    void ChartEdited(int[] points)
    {
        BannerCloseClick(null, null);
        _host.SetCustom(points);
    }

    void SettingsClick(object sender, RoutedEventArgs e) => SettingsPopup.IsOpen = true;

    void StartupClick(object sender, RoutedEventArgs e)
    {
        if (!_host.SetStartup(Startup.IsChecked == true)) Say(L.T("Başlangıç ayarı değiştirilemedi.", "The startup setting could not be changed."));
        Refresh();
    }

    void BatteryClick(object sender, RoutedEventArgs e) => _host.SetQuietOnBattery(Battery.IsChecked == true);
    void HeatClick(object sender, RoutedEventArgs e) => _host.SetHeatAlert(Heat.IsChecked == true);

    void ShortcutClick(object sender, RoutedEventArgs e)
    {
        _host.SetHotkey(Shortcut.IsChecked == true);
        Refresh();
    }

    void LanguageClick(object sender, RoutedEventArgs e)
    {
        _host.SetTurkish(!L.Turkish);
        Texts();
        Refresh();
        if (_host.Last is { } r) Show(r);
    }

    void ImportClick(object sender, RoutedEventArgs e)
    {
        SettingsPopup.IsOpen = false;
        var dialog = new OpenFileDialog { Filter = L.T("Laptop profili", "Laptop profile") + "|*.json;*.xml" };
        if (dialog.ShowDialog(this) != true) return;
        try
        {
            var profile = FanProfile.Parse(File.ReadAllText(dialog.FileName));
            var question = L.T(
                $"Profil: {profile.Model}\nBu laptop: {Machine.Model()}\n\nYanlış modelin profili fanı durdurabilir ve laptopu ısıtabilir. Model adı uyuşmuyorsa devam etme.\n\nBu profil kullanılsın mı?",
                $"Profile: {profile.Model}\nThis laptop: {Machine.Model()}\n\nA profile for the wrong model can stop the fan and overheat the laptop. Do not continue if the model names differ.\n\nUse this profile?");
            if (MessageBox.Show(this, question, "CoolCurve", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes) return;
            _host.UseProfile(profile);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, ex.Message, "CoolCurve", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        Texts();
        Refresh();
    }

    // Through Explorer, so the browser does not inherit this program's admin rights.
    void OpenLink(object sender, RoutedEventArgs e) =>
        Process.Start(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"), $"\"{((Button)sender).Tag}\"").Dispose();

    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(nint hwnd, int attribute, ref int value, int size);
}
