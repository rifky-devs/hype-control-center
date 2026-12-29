using System.Diagnostics;
using System.Windows;
using System.Windows.Threading;

namespace Hype;

internal static class Performance
{
    internal static int Measure(Dashboard dashboard)
    {
        dashboard.WindowStartupLocation = WindowStartupLocation.Manual;
        dashboard.Left = -20000;
        dashboard.ShowInTaskbar = dashboard.ShowActivated = false;
        dashboard.Show();
        var dispatcher = dashboard.Dispatcher;
        var timer = new DispatcherTimer(DispatcherPriority.Background, dispatcher)
        {
            Interval = TimeSpan.FromSeconds(1)
        };
        using var process = Process.GetCurrentProcess();
        var watch = new Stopwatch();
        int samples = 0;
        long maxWorkingSet = 0;
        TimeSpan cpu = default;
        timer.Tick += (_, _) =>
        {
            process.Refresh();
            if (++samples < 4) return;
            if (samples == 4)
            {
                cpu = process.TotalProcessorTime;
                watch.Start();
            }
            maxWorkingSet = Math.Max(maxWorkingSet, process.WorkingSet64);
            if (samples < 34) return;
            var load = (process.TotalProcessorTime - cpu).TotalSeconds / watch.Elapsed.TotalSeconds;
            Console.WriteLine($"Overview: {watch.Elapsed.TotalSeconds:F1}s, CPU {load * 100 / Environment.ProcessorCount:F3}%, max sampled working set {maxWorkingSet / 1048576d:F1} MiB, private {process.PrivateMemorySize64 / 1048576d:F1} MiB, managed {GC.GetTotalMemory(false) / 1048576d:F1} MiB");
            timer.Stop();
            dashboard.Close();
        };
        timer.Start();
        return Application.Current.Run();
    }
}
