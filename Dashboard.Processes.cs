using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;

namespace Hype;

public partial class Dashboard
{
    internal record Row(string Name, int Count, long Bytes, double Fraction)
    {
        public string Size => Bytes >= 1073741824 ? $"{Bytes / 1073741824d:F2} GiB" : $"{Bytes / 1048576d:F1} MiB";
    }

    private const int PageSize = 12;
    private int page;
    Row[] data = [];

    private void ChangePage(object sender, RoutedEventArgs e)
    {
        page += sender == PreviousPage ? -1 : 1;
        Filter();
        Scroller.ScrollToTop();
    }

    internal static Row[] Snapshot()
    {
        var list = new List<(string Name, long Bytes)>();
        foreach (var process in Process.GetProcesses())
        {
            using (process)
            {
                try
                {
                    if (process.Id != 0) list.Add((process.ProcessName, process.WorkingSet64));
                }
                catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or NotSupportedException)
                {
                    // A process can exit or deny access between enumeration and sampling.
                }
            }
        }
        var groups = list.GroupBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
            .Select(g => new Row(g.Key, g.Count(), g.Sum(p => p.Bytes), 0))
            .OrderByDescending(row => row.Bytes).ToArray();
        double max = Math.Max(1, groups.FirstOrDefault()?.Bytes ?? 0);
        return groups.Select(row => row with { Fraction = row.Bytes / max }).ToArray();
    }

    async void ReadProcesses()
    {
        if (loading) return;
        if (!timer.IsEnabled)
        {
            if (data.Length == 0) ProcessInfo.Text = "Lanjutkan pemantauan untuk memuat proses.";
            return;
        }
        loading = true;
        if (data.Length == 0) ProcessInfo.Text = "Memuat proses…";
        try
        {
            var results = await Task.Run(Snapshot);
            if (!closed && timer.IsEnabled && Processes.Visibility == Visibility.Visible)
            {
                ShowProcesses(results);
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or NotSupportedException)
        {
            data = [];
            Filter();
            ProcessInfo.Text = "Windows tidak menyediakan daftar proses.";
        }
        finally { loading = false; }
    }

    internal void ShowProcesses(Row[] results)
    {
        data = results;
        Filter();
    }

    void FilterChanged(object sender, TextChangedEventArgs e)
    {
        page = 0;
        if (ready) Filter();
    }

    void Filter()
    {
        var query = Search.Text.Trim();
        var matches = query.Length == 0 ? data : data.Where(p => p.Name.Contains(query, StringComparison.OrdinalIgnoreCase)).ToArray();
        int pages = Math.Max(1, (matches.Length + PageSize - 1) / PageSize);
        page = Math.Clamp(page, 0, pages - 1);
        Pages.Visibility = pages > 1 ? Visibility.Visible : Visibility.Collapsed;
        PreviousPage.IsEnabled = page > 0;
        NextPage.IsEnabled = page < pages - 1;
        PageInfo.Text = $"Halaman {page + 1} dari {pages}";
        Rows.ItemsSource = matches.Skip(page * PageSize).Take(PageSize).ToArray();
        Empty.Visibility = matches.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        ProcessInfo.Text = $"{matches.Length} kelompok   /   {matches.Sum(p => p.Count)} proses   ·   Diurutkan dari RAM terbesar";
    }
}
