using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace Hype;

internal sealed class Sensors
{
    [DllImport("kernel32.dll")]
    static extern bool GetSystemTimes(out ulong idle, out ulong kernel, out ulong user);

    [StructLayout(LayoutKind.Sequential)]
    struct Memory
    {
        public uint Size, Load;
        public ulong Total, Available, Page, FreePage, Virtual, FreeVirtual, Extended;
    }

    [DllImport("kernel32.dll")]
    static extern bool GlobalMemoryStatusEx(ref Memory memory);

    [StructLayout(LayoutKind.Sequential)]
    struct Power
    {
        public byte AC, Flags, Percent, Saver;
        public int Seconds, FullSeconds;
    }

    [DllImport("kernel32.dll")]
    static extern bool GetSystemPowerStatus(out Power power);

    (ulong Idle, ulong Total)? previous;

    internal static double? Usage(ulong idle, ulong total) =>
        total == 0 || idle > total ? null : 100d * (total - idle) / total;

    internal static int? Charge(byte percent, byte flags) =>
        percent > 100 || (flags != 255 && (flags & 128) != 0) ? null : percent;

    internal static string Maker =>
        Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\BIOS",
            "SystemManufacturer", null)?.ToString()?.Trim() ?? "Windows";

    internal static string Model =>
        Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\BIOS",
            "SystemProductName", null)?.ToString()?.Trim() ?? "Perangkat Windows";

    internal static string Processor =>
        Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0",
            "ProcessorNameString", null)?.ToString()?.Trim() ?? "CPU";

    internal record Reading(double? Cpu, double? Ram, string MemoryText, int? Battery, string Source, int? Seconds, bool? Saver, bool? OnAc);

    internal Reading Read()
    {
        double? cpu = null;
        if (GetSystemTimes(out var idle, out var kernel, out var user))
        {
            var total = kernel + user; // Kernel time includes idle time.
            if (previous is { } p && total > p.Total && idle >= p.Idle)
                cpu = Usage(idle - p.Idle, total - p.Total);
            previous = (idle, total);
        }
        var m = new Memory { Size = (uint)Marshal.SizeOf<Memory>() };
        var ok = GlobalMemoryStatusEx(ref m) && m.Total > 0 && m.Available <= m.Total;
        const double gb = 1073741824d;
        var memory = ok ? $"{(m.Total - m.Available) / gb:F1} / {m.Total / gb:F1} GiB" : "Tidak tersedia";
        var power = GetSystemPowerStatus(out var b);
        var source = !power ? "Tidak tersedia" : b.AC switch
        {
            0 => "Daya baterai",
            1 when b.Flags != 255 && (b.Flags & 8) != 0 => "Sedang mengisi",
            1 => "Adaptor terhubung",
            _ => "Sumber tak diketahui"
        };
        return new(cpu, ok ? m.Load : null, memory, power ? Charge(b.Percent, b.Flags) : null, source,
            power && b.AC == 0 && b.Seconds > 0 ? b.Seconds : null,
            power && b.Saver <= 1 ? b.Saver == 1 : null,
            power && b.AC <= 1 ? b.AC == 1 : null);
    }

    internal static (double? Used, string Info) Storage()
    {
        try
        {
            var d = new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory)!);
            var size = d.TotalSize;
            var free = d.TotalFreeSpace;
            if (size > 0) return (100d * (size - free) / size, $"{d.Name}   {free / 1073741824d:N1} GiB bebas dari {size / 1073741824d:N1} GiB");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        return (null, "Kapasitas tidak tersedia");
    }
}
