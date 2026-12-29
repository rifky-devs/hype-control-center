using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Hype;

internal static class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        _ = new Application();

        var window = new Dashboard();
        if (args.Contains("--profile")) return Performance.Measure(window);
        var pack = Task.Run(() => BatteryPack.Read() ?? WindowsBattery.Read()).GetAwaiter().GetResult();
        window.ShowPack(pack);
        Console.WriteLine($"Battery health: {pack?.Health:F1}%");
        Console.WriteLine($"AC: {CoolingPolicy.Read(true)?.Active}, DC: {CoolingPolicy.Read(false)?.Active}");
        Console.WriteLine(HwInfo.Read());
        HardwareChecks.Run();
        var success = Sensors.Usage(25, 100) == 75 && Sensors.Usage(0, 0) == null
            && Sensors.Usage(101, 100) == null && Sensors.Usage(100, 100) == 0
            && Sensors.Charge(255, 255) == null && Sensors.Charge(90, 128) == null
            && Sensors.Charge(0, 0) == 0 && Sensors.Charge(100, 1) == 100;
        Thread.Sleep(500);
        var sample = window.Refresh();
        success &= sample.Cpu is >= 0 and <= 100 && sample.Ram is >= 0 and <= 100;
        if (args.Contains("--minute"))
        {
            for (int i = 0; i < 30; i++)
            {
                Thread.Sleep(2000);
                window.Refresh();
            }
        }
        void Render(string name, int width, int height)
        {
            if (!args.Contains("--preview")) return;
            var content = (UIElement)window.Content;
            content.Measure(new Size(width, height));
            content.Arrange(new Rect(0, 0, width, height));
            content.UpdateLayout();
            var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(content);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using var file = File.Create(name == "main" ? "preview.png" : $"preview-{name}.png");
            encoder.Save(file);
        }
        Render("main", 1080, 760);
        success &= DashboardChecks.Run(window, Render);
        Console.WriteLine(success ? "Checks passed" : "Checks failed");
        return success ? 0 : 1;
    }
}
