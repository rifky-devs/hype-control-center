using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Hype;

internal sealed record BatteryPack(uint Design, uint Full, uint? Cycles, double? Temperature)
{
    internal double Health => 100d * Full / Design;

    internal static BatteryPack? FromReport(uint design, uint full, uint cycles, uint tenthsKelvin)
    {
        if (design is 0 or uint.MaxValue || full is 0 or uint.MaxValue) return null;
        double? celsius = tenthsKelvin is >= 2331 and <= 3732 ? tenthsKelvin / 10d - 273.15 : null;
        return new(design, full, cycles is 0 or uint.MaxValue ? null : cycles, celsius);
    }

    private const uint QueryTag = 0x294040, QueryInformation = 0x294044;
    private const uint SystemBattery = 0x80000000, RelativeCapacity = 0x40000000;
    private static readonly Guid BatteryClass = new("72631e54-78a4-11d0-bcf7-00aa00b7b32a");

    // Only query a present system battery. UPS devices and relative capacities cannot supply Wh.
    internal static BatteryPack? Read()
    {
        if (CM_Get_Device_Interface_List_SizeW(out uint size, in BatteryClass, null, 0) != 0 ||
            size is < 2 or > 65536) return null;

        var names = new char[size];
        if (CM_Get_Device_Interface_ListW(in BatteryClass, null, names, size, 0) != 0) return null;

        foreach (string path in new string(names).Split('\0', StringSplitOptions.RemoveEmptyEntries))
        {
            using var file = CreateFileW(path, 0x80000000, 3, 0, 3, 0, 0);
            if (file.IsInvalid) continue;
            var output = new uint[9];
            if (!Query(file, QueryTag, [0], output, 4) || output[0] == 0) continue;
            uint tag = output[0];
            if (!Query(file, QueryInformation, [tag, 0, 0], output, 36)) continue;
            if ((output[0] & (SystemBattery | RelativeCapacity)) != SystemBattery) continue;
            uint design = output[3], full = output[4], cycles = output[8];
            uint temperature = Query(file, QueryInformation, [tag, 2, 0], output, 4) ? output[0] : 0;
            return FromReport(design, full, cycles, temperature);
        }
        return null;
    }

    private static bool Query(SafeFileHandle file, uint code, uint[] input, uint[] output, uint length) =>
        DeviceIoControl(file, code, input, input.Length * sizeof(uint), output, length, out var read, 0)
        && read == length;

    [DllImport("cfgmgr32.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
    private static extern int CM_Get_Device_Interface_List_SizeW(out uint size, in Guid type, string? device, uint flags);

    [DllImport("cfgmgr32.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
    private static extern int CM_Get_Device_Interface_ListW(in Guid type, string? device, [Out] char[] names, uint size, uint flags);

    [DllImport("kernel32.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
    private static extern SafeFileHandle CreateFileW(string name, uint access, uint share, nint security,
        uint disposition, uint attributes, nint template);

    [DllImport("kernel32.dll")]
    private static extern bool DeviceIoControl(SafeFileHandle file, uint code, uint[] input,
        int inputSize, [Out] uint[] output, uint outputSize, out uint count, nint overlapped);
}
