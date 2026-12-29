using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;

namespace Hype;

public partial class Dashboard : Window
{
    readonly Sensors sensors = new();
    readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromSeconds(2) };
    readonly Stopwatch clock = Stopwatch.StartNew();
    readonly List<(double Time, Sensors.Reading Reading)> history = [];
    static readonly SolidColorBrush Blue = new(Color.FromRgb(131, 197, 218));
    static readonly SolidColorBrush Green = new(Color.FromRgb(141, 216, 168));
    bool ready, memory, loading, closed;
    int range = 60;
    double nextDiskRead, nextProcessRead;
    int? lastCharge;

    public Dashboard()
    {
        System.Windows.Media.RenderOptions.ProcessRenderMode = System.Windows.Interop.RenderMode.SoftwareOnly;
        InitializeComponent();
        VersionLabel.Text = $"HYPE Control Center   v{typeof(App).Assembly.GetName().Version?.ToString(3)}";
        Width = Math.Min(Width, SystemParameters.WorkArea.Width);
        Height = Math.Min(Height, SystemParameters.WorkArea.Height);
        Model.Text = Sensors.Model;
        Model.ToolTip = Model.Text;
        Maker.Text = Sensors.Maker.ToUpperInvariant();
        Chip.Text = $"{Sensors.Processor}    /    {Environment.ProcessorCount} prosesor logis";
        ChargeGraph.Accent = Green;
        SizeChanged += (_, _) => Hero.Height = ActualHeight < 700 ? 166 : 212;
        timer.Tick += (_, _) =>
        {
            if (WindowState != WindowState.Minimized) Refresh();
            else if (reminder.Target != 0) CheckTarget(sensors.Read());
        };
        StateChanged += (_, _) =>
        {
            if (WindowState == WindowState.Minimized)
                timer.Interval = TimeSpan.FromSeconds(15);
            else
            {
                timer.Interval = TimeSpan.FromSeconds(IntervalSeconds);
                if (timer.IsEnabled) Refresh();
            }
        };
        Closed += (_, _) => { closed = true; timer.Stop(); };
        ready = true;
        timer.Start();
        Refresh();
    }

    static string Percent(double? value) => value.HasValue ? $"{value:F0}%" : "—";

    static void Meter(UniformGrid grid, double? percent, Brush brush)
    {
        const int count = 32;
        if (grid.Children.Count == 0)
        {
            for (int i = 0; i < count; i++)
                grid.Children.Add(new Border
                {
                    CornerRadius = new CornerRadius(1),
                    Margin = new Thickness(0, 0, 2, 0),
                    Background = new SolidColorBrush(Color.FromRgb(55, 58, 62)),
                    Child = new Border { Background = brush, CornerRadius = new CornerRadius(1), RenderTransform = new ScaleTransform() }
                });
        }
        for (int i = 0; i < count; i++)
        {
            var block = (Border)grid.Children[i];
            ((ScaleTransform)block.Child.RenderTransform).ScaleX = Math.Clamp((percent ?? 0) * count / 100 - i, 0, 1);
        }
        grid.Visibility = percent == null ? Visibility.Hidden : Visibility.Visible;
    }

    internal Sensors.Reading Refresh()
    {
        var r = sensors.Read();
        CpuValue.Text = Percent(r.Cpu);
        MemoryValue.Text = Percent(r.Ram);
        CpuInfo.Text = r.Cpu == null ? "Menunggu data" : "Penggunaan CPU";
        MemoryInfo.Text = r.MemoryText;
        var up = TimeSpan.FromMilliseconds(Environment.TickCount64);
        var days = up.Days > 0 ? $"{up.Days} hari  " : "";
        Uptime.Text = $"Waktu aktif Windows    {days}{up.Hours} jam  {up.Minutes} menit";
        Battery.Text = ChargeValue.Text = Percent(r.Battery);
        Source.Text = ChargeSource.Text = r.Source;
        TimeLeft.Text = r.Seconds is int seconds ? $"{seconds / 3600} j {(seconds % 3600) / 60} m" : "—";
        TimeHint.Text = r.Seconds == null ? "Estimasi tidak tersedia" : "Estimasi Windows";
        SaverState.Text = r.Saver switch { true => "Aktif", false => "Nonaktif", _ => "—" };
        SaverHint.Text = "Status Windows";
        CheckTarget(r);
        if (ChargeMeter.Children.Count == 0 || lastCharge != r.Battery)
        {
            Meter(ChargeMeter, r.Battery, Green);
            lastCharge = r.Battery;
        }
        Stamp.Text = DateTime.Now.ToString("HH:mm:ss");
        double now = clock.Elapsed.TotalSeconds;
        if (now >= nextDiskRead && Home.Visibility == Visibility.Visible)
        {
            nextDiskRead = now + 30;
            var disk = Sensors.Storage();
            Disk.Text = disk.Info;
            DiskValue.Text = disk.Used.HasValue ? $"{Percent(disk.Used)} terpakai" : "—";
            Meter(DriveMeter, disk.Used, Blue);
        }
        UpdateHardware(now);
        history.Add((now, r));
        history.RemoveAll(p => p.Time < now - 300);
        Draw();
        if (Processes.Visibility == Visibility.Visible && now >= nextProcessRead)
        {
            nextProcessRead = now + 3;
            ReadProcesses();
        }
        return r;
    }

    void Draw()
    {
        if (Power.Visibility == Visibility.Visible)
        {
            ChargeGraph.Update(history.Select(p => (p.Time, (double?)p.Reading.Battery)), 300);
            PowerSummary.Text = ChargeGraph.Summary;
        }
        if (Home.Visibility != Visibility.Visible) return;
        var accent = memory ? Blue : (SolidColorBrush)Resources["Orange"];
        CpuUnderline.Background = memory ? Brushes.Transparent : accent;
        MemoryUnderline.Background = memory ? accent : Brushes.Transparent;
        Graph.Accent = ChartLabel.Foreground = accent;
        ChartLabel.Text = memory ? "Memori" : "CPU";
        Graph.Update(history.Select(p => (p.Time, memory ? p.Reading.Ram : p.Reading.Cpu)), range);
        Summary.Text = Graph.Summary;
    }

    void Pause(object sender, RoutedEventArgs e)
    {
        if (timer.IsEnabled)
        {
            timer.Stop();
            Retry.IsEnabled = false;
            Notice.Visibility = Visibility.Collapsed;
            Toggle.Content = "\uE768";
            Toggle.ToolTip = "Lanjutkan pemantauan";
            Stamp.Text = "Dijeda";
            Dot.Fill = Brushes.Gray;
        }
        else
        {
            sensors.Read();
            history.Clear();
            Draw();
            timer.Start();
            Retry.IsEnabled = true;
            Toggle.Content = "\uE769";
            Toggle.ToolTip = "Jeda pemantauan";
            Dot.Fill = Green;
            Stamp.Text = "Mulai…";
            if (Processes.Visibility == Visibility.Visible) ReadProcesses();
        }
    }

    void Navigate(object sender, RoutedEventArgs e)
    {
        if (!ready) return;
        FrameworkElement[] views = [Home, Processes, Power, Preferences, Thermals];
        int index = int.Parse((string)((RadioButton)sender).Tag);
        for (int i = 0; i < views.Length; i++)
            views[i].Visibility = i == index ? Visibility.Visible : Visibility.Collapsed;
        Scroller.ScrollToTop();
        Draw();
        if (index == 1) ReadProcesses();
        if (index == 4) ReadPolicies();
        if (timer.IsEnabled) UpdateHardware(clock.Elapsed.TotalSeconds);
    }

    void GoBattery(object sender, RoutedEventArgs e) => BatteryTab.IsChecked = true;

    void MetricChanged(object sender, RoutedEventArgs e)
    {
        memory = (string)((Button)sender).Tag == "1";
        Draw();
    }

    void RangeChanged(object sender, RoutedEventArgs e)
    {
        if (!ready) return;
        range = ShortRange.IsChecked == true ? 60 : 300;
        Draw();
    }

    private int IntervalSeconds => FastRate.IsChecked == true ? 1 : NormalRate.IsChecked == true ? 2 : 5;

    void RateChanged(object sender, RoutedEventArgs e)
    {
        if (!ready) return;
        int seconds = IntervalSeconds;
        timer.Interval = TimeSpan.FromSeconds(seconds);
        Graph.MaxGap = ChargeGraph.MaxGap = seconds * 2;
        history.Clear();
        Draw();
    }

    void ThemeChanged(object sender, RoutedEventArgs e)
    {
        if (!ready) return;
        bool black = OledTheme.IsChecked == true;
        Resources["Base"] = black ? Brushes.Black : new SolidColorBrush(Color.FromRgb(16, 17, 19));
        Resources["Paper"] = black ? new SolidColorBrush(Color.FromRgb(12, 12, 12)) :
            new SolidColorBrush(Color.FromRgb(25, 27, 30));
    }

    void Settings(object sender, RoutedEventArgs e)
    {
        try
        {
            Warning.Visibility = Visibility.Collapsed;
            Process.Start(new ProcessStartInfo("ms-settings:" + ((Button)sender).Tag) { UseShellExecute = true });
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            Warning.Text = "Buka Pengaturan Windows dengan Win + I.";
            Warning.Visibility = Visibility.Visible;
        }
    }
}
