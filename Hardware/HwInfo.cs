using System.IO;
using System.IO.MemoryMappedFiles;
using System.Text;

namespace Hype;

internal readonly record struct Cooling(double? CpuCelsius, double? FanRpm, bool Connected);

internal static class HwInfo
{
    // HWiNFO shared memory v2. Newer revisions may extend the reading stride.
    private const string Section = @"Global\HWiNFO_SENS_SM2";
    private const uint Active = 0x53695748;
    private const int Temperature = 1, Fan = 3;
    private const int LabelOffset = 12, UnitOffset = 268, ValueOffset = 284;

    internal static Cooling Read()
    {
        try
        {
            using var file = MemoryMappedFile.OpenExisting(Section, MemoryMappedFileRights.Read);
            using var view = file.CreateViewAccessor(0, 0, MemoryMappedFileAccess.Read);
            return Parse(view, DateTimeOffset.UtcNow.ToUnixTimeSeconds());
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return default;
        }
    }

    internal static Cooling Parse(MemoryMappedViewAccessor view, long now)
    {
        if (view.Capacity < 44 || view.ReadUInt32(0) != Active || view.ReadUInt32(4) != 2)
            return default;

        long timestamp = view.ReadInt64(12);
        long start = view.ReadUInt32(32);
        long stride = view.ReadUInt32(36);
        long count = view.ReadUInt32(40);
        if (timestamp < now - 30 || timestamp > now + 5 || start < 44 ||
            stride < ValueOffset + sizeof(double) || count > 16384 || start + stride * count > view.Capacity)
            return default;

        var buffer = new byte[128];
        string ReadText(long offset, int length)
        {
            view.ReadArray(offset, buffer, 0, length);
            int end = Array.IndexOf(buffer, (byte)0, 0, length);
            return Encoding.Latin1.GetString(buffer, 0, end < 0 ? length : end).Trim();
        }

        double? cpu = null, rpm = null;
        for (long i = 0; i < count; i++)
        {
            long row = start + i * stride;
            int type = view.ReadInt32(row);
            if (type is not (Temperature or Fan)) continue;
            string label = ReadText(row + LabelOffset, 128);
            double value = view.ReadDouble(row + ValueOffset);
            string unit = ReadText(row + UnitOffset, 16);
            if (type == Temperature && label.Equals("CPU Package", StringComparison.OrdinalIgnoreCase))
            {
                if (unit.EndsWith('F')) value = (value - 32) / 1.8;
                else if (!unit.EndsWith('C')) continue;
                if (value is > 0 and < 150) cpu = Math.Max(cpu ?? 0, value);
            }
            if (type == Fan && unit.Equals("RPM", StringComparison.OrdinalIgnoreCase) &&
                value is >= 0 and < 50000 && !label.Contains("GPU", StringComparison.OrdinalIgnoreCase) &&
                !label.Contains("Pump", StringComparison.OrdinalIgnoreCase))
                rpm = Math.Max(rpm ?? 0, value);
        }
        return view.ReadInt64(12) == timestamp && view.ReadUInt32(0) == Active ? new(cpu, rpm, true) : default;
    }
}
