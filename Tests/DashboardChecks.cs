using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace Hype;

internal static class DashboardChecks
{
    internal static bool Run(Dashboard window, Action<string, int, int> render)
    {
        static void Click(Button b) => b.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        render("compact", 844, 540);
        Click(window.Toggle);
        var ok = window.Stamp.Text == "Dijeda";
        window.LongRange.IsChecked = true;
        Click(window.ChooseMemory);
        ok &= window.ChartLabel.Text == "Memori" && window.Graph.SpanSeconds == 300;
        window.BatteryTab.IsChecked = true;
        render("power", 1040, 780);
        ok &= window.VersionLabel.Text.EndsWith("v0.1.0", StringComparison.Ordinal);
        ok &= window.Power.Visibility == Visibility.Visible && window.ChargeValue.Text == window.Battery.Text;
        window.ThermalTab.IsChecked = true;
        render("thermal", 964, 680);
        ok &= window.Thermals.Visibility == Visibility.Visible;
        window.SettingsTab.IsChecked = true;
        window.SlowRate.IsChecked = true;
        window.OledTheme.IsChecked = true;
        render("options", 880, 660);
        ok &= window.Preferences.Visibility == Visibility.Visible && window.Graph.MaxGap == 10;
        window.ProcessesTab.IsChecked = true;
        var rows = Dashboard.Snapshot();
        ok &= rows.Length > 0 && rows.All(row => row.Fraction is >= 0 and <= 1 && row.Count > 0);
        // Keep local process names out of preview files.
        window.ShowProcesses(rows.Select((row, index) => row with { Name = $"Proses {index + 1}" }).ToArray());
        render("processes", 880, 660);
        window.ShowProcesses(Enumerable.Range(0, 25).Select(i => new Dashboard.Row($"App {i}", 1, 100, 1)).ToArray());
        Click(window.NextPage);
        Click(window.NextPage);
        ok &= window.Rows.Items.Count == 1 && !window.NextPage.IsEnabled;
        Click(window.PreviousPage);
        ok &= window.Rows.Items.Count == 12;
        window.ShowProcesses(rows);
        window.Search.Text = rows.FirstOrDefault()?.Name ?? "";
        ok &= window.Rows.Items.Count > 0;
        window.Search.Text = "nonexistent-process-6383";
        ok &= window.Rows.Items.Count == 0;
        window.Search.Clear();
        window.HomeTab.IsChecked = true;
        Click(window.Toggle);
        ok &= window.Home.Visibility == Visibility.Visible && window.Stamp.Text != "Dijeda";
        return ok;
    }
}
