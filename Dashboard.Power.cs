using System.Media;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;

namespace Hype;

public partial class Dashboard
{
    private readonly ChargeReminder reminder = new();
    private CoolingPolicy? acPolicy, dcPolicy;
    private bool readingPack;
    private double nextPackRead, nextCoolingRead;

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(nint handle, int attribute, in int value, int size);

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        const int immersiveDarkMode = 20;
        int enabled = 1;
        DwmSetWindowAttribute(new WindowInteropHelper(this).Handle, immersiveDarkMode, enabled, sizeof(int));
    }

    private void SelectReminder(object sender, RoutedEventArgs e)
    {
        if (!ready) return;
        reminder.SetTarget(int.Parse((string)((RadioButton)sender).Tag));
        Notice.Visibility = Visibility.Collapsed;
        if (timer.IsEnabled && history.Count > 0) CheckTarget(history[^1].Reading);
    }

    private void CheckTarget(Sensors.Reading sample)
    {
        if (sample.OnAc == false || sample.Battery < reminder.Target - 2) Notice.Visibility = Visibility.Collapsed;
        if (!reminder.ShouldNotify(sample.OnAc, sample.Battery)) return;
        NoticeText.Text = $"Baterai {sample.Battery}%. Target {reminder.Target}% tercapai. Cabut adaptor untuk berhenti mengisi.";
        Notice.Visibility = Visibility.Visible;
        SystemSounds.Exclamation.Play();
    }

    private void Dismiss(object sender, RoutedEventArgs e) => Notice.Visibility = Visibility.Collapsed;

    internal void ShowPack(BatteryPack? pack)
    {
        Health.Text = pack is null ? "—" : $"{pack.Health:F1}%";
        Meter(HealthMeter, pack?.Health, Green);
        HealthStatus.Text = pack is null ? "Kapasitas tidak dilaporkan" : "Kapasitas penuh dibanding desain";
        FullCapacity.Text = pack is null ? "—" : $"{pack.Full / 1000d:F2} Wh";
        DesignCapacity.Text = pack is null ? "—" : $"{pack.Design / 1000d:F2} Wh";
        Cycles.Text = pack?.Cycles?.ToString() ?? "—";
        BatteryTemperature.Text = Temperature(pack?.Temperature);
    }

    private static string Temperature(double? value) => value is null ? "—" : $"{value:F1} °C";

    private async void ReadPack()
    {
        if (readingPack) return;
        readingPack = true;
        try
        {
            var pack = await Task.Run(() => BatteryPack.Read() ?? WindowsBattery.Read());
            if (!closed && timer.IsEnabled) ShowPack(pack);
        }
        catch (Exception ex) when (ex is COMException or UnauthorizedAccessException or InvalidOperationException)
        {
            if (!closed) ShowPack(null);
        }
        finally { readingPack = false; }
    }

    private void UpdateHardware(double now)
    {
        bool thermal = Thermals.Visibility == Visibility.Visible;
        if (!thermal && Power.Visibility != Visibility.Visible) return;
        if (now >= nextPackRead)
        {
            nextPackRead = now + (thermal ? 15 : 60);
            ReadPack();
        }
        if (!thermal || now < nextCoolingRead) return;
        var reading = HwInfo.Read();
        nextCoolingRead = now + (reading.Connected ? 2 : 15);
        CpuTemperature.Text = Temperature(reading.CpuCelsius);
        FanSpeed.Text = reading.FanRpm is double speed ? $"{speed:F0} RPM" : "—";
        SensorStatus.Text = reading.Connected
            ? "HWiNFO terhubung. Tanda pisah berarti sensor tidak melaporkan nilai."
            : "Untuk suhu CPU dan RPM, buka Sensors di HWiNFO64 dan aktifkan Shared Memory Support. Dukungan bergantung pada perangkat.";
        ReadPolicies();
    }

    private void RetrySensors(object sender, RoutedEventArgs e)
    {
        nextCoolingRead = nextPackRead = 0;
        UpdateHardware(clock.Elapsed.TotalSeconds);
    }

    private void ReadPolicies()
    {
        static CoolingPolicy? Display(bool ac, TextBlock label, Button button)
        {
            var policy = CoolingPolicy.Read(ac);
            label.Text = policy?.Active switch { true => "Aktif", false => "Pasif", null => "Tidak tersedia" };
            button.IsEnabled = policy.HasValue;
            button.Content = policy?.Active switch { true => "Pilih pasif", false => "Pilih aktif", null => "Ubah mode" };
            return policy;
        }
        acPolicy = Display(true, AcMode, AcSwitch);
        dcPolicy = Display(false, DcMode, DcSwitch);
    }

    private void ChangePolicy(object sender, RoutedEventArgs e)
    {
        var selected = sender == AcSwitch ? acPolicy : dcPolicy;
        if (selected is not { } policy) return;
        string source = policy.OnAc ? "adaptor" : "baterai";
        string mode = policy.Active ? "pasif" : "aktif";
        string message = $"Gunakan mode {mode} saat memakai {source}?\n\nPengaturan ini tetap berlaku pada profil daya Windows saat ini setelah aplikasi ditutup.";
        if (MessageBox.Show(this, message, "Ubah kebijakan pendinginan", MessageBoxButton.YesNo,
                MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        PolicyStatus.Text = policy.Toggle();
        ReadPolicies();
    }
}
