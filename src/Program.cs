using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace CoolCurve;

static class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        if (args is ["--selftest", var report, .. var profiles]) return SelfTest.Run(report, profiles.FirstOrDefault());
        if (args is ["--probe", var probe]) return SelfTest.Probe(probe);

        var demo = args.Contains("--demo");
        // Not disposed: the listener thread waits on it until the process ends.
        var show = new EventWaitHandle(false, EventResetMode.AutoReset, demo ? "coolcurve-demo" : "coolcurve-show", out var first);
        if (!first)
        {
            show.Set();
            return 0;
        }

        // Hardware rendering would load the graphics drivers and wake the dedicated GPU.
        RenderOptions.ProcessRenderMode = System.Windows.Interop.RenderMode.SoftwareOnly;
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        Host? host = null;
        try
        {
            host = new Host(demo);
            new Thread(() => { while (show.WaitOne()) app.Dispatcher.BeginInvoke(host.ShowWindow); }) { IsBackground = true }.Start();
            if (!args.Contains("--tray")) host.ShowWindow();
            var shot = Array.IndexOf(args, "--shot");
            if ((demo || host.Engine == null) && shot >= 0 && shot + 1 < args.Length) Shoot(app, host, args[shot + 1]);
            app.Run();
        }
        catch (Exception e)
        {
            // Caught, not just "finally": an uncaught error ends the process without running finally blocks,
            // and the fans have to be handed back first.
            host?.Dispose();
            MessageBox.Show(L.T("Beklenmeyen bir hata oldu, program kapanıyor.\n\n", "Something went wrong and the program will close.\n\n") + e.Message,
                "CoolCurve", MessageBoxButton.OK, MessageBoxImage.Error);
            return 1;
        }
        host.Dispose();
        return 0;
    }

    // Saves pictures for the README and for checking the layout. Never used with real hardware.
    static void Shoot(Application app, Host host, string folder)
    {
        void Save(FrameworkElement element, Thickness margin, string name)
        {
            var (w, h) = (element.ActualWidth + margin.Left + margin.Right, element.ActualHeight + margin.Top + margin.Bottom);
            var visual = new DrawingVisual();
            using (var dc = visual.RenderOpen())
            {
                dc.DrawRectangle(Theme.Bg, null, new(0, 0, w, h));
                dc.DrawRectangle(new VisualBrush(element) { Stretch = Stretch.None }, null, new(margin.Left, margin.Top, element.ActualWidth, element.ActualHeight));
            }
            var bmp = new RenderTargetBitmap((int)(w * 1.5), (int)(h * 1.5), 144, 144, PixelFormats.Pbgra32);
            bmp.Render(visual);
            var png = new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(bmp));
            using var file = File.Create(Path.Combine(folder, name + ".png"));
            png.Save(file);
        }

        var window = host.Window!;
        var page = (FrameworkElement)window.Content;
        var steps = new Queue<Action>([
            () => { Save(page, page.Margin, host.Engine == null ? "empty" : "auto"); host.Pick(Choice.Balanced); },
            () => { Save(page, page.Margin, "balanced"); window.SettingsPopup.IsOpen = true; },
            () => { Save((FrameworkElement)window.SettingsPopup.Child, new(16), "settings"); window.SettingsPopup.IsOpen = false; window.LanguageButton.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)); window.Say(L.T("Örnek uyarı.", "Example message.")); host.SetCustom([30, 35, 45, 65, 90]); },
            () => { Save(page, page.Margin, "message"); window.BannerClose.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)); host.Pick(Choice.Balanced); },
            () => { Save(page, page.Margin, "other-language"); app.Shutdown(); },
        ]);
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        timer.Tick += (_, _) =>
        {
            steps.Dequeue()();
            if (host.Engine == null) app.Shutdown();
        };
        timer.Start();
    }
}
