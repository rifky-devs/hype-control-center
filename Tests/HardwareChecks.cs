using System.IO.MemoryMappedFiles;
using System.Text;

namespace Hype;

internal static class HardwareChecks
{
    private static void Require(bool condition, string name)
    {
        if (!condition) throw new InvalidOperationException(name);
    }

    internal static void Run()
    {
        Require(BatteryPack.FromReport(0, 100, 0, 0) is null, "Missing capacity");
        Require(BatteryPack.FromReport(60000, 48000, 0, 0) is { Health: 80, Cycles: null, Temperature: null }, "Capacity ratio");
        foreach (int target in new[] { 60, 80, 100 })
        {
            var reminder = new ChargeReminder();
            reminder.SetTarget(target);
            Require(!reminder.ShouldNotify(true, target - 1), "Below target");
            Require(!reminder.ShouldNotify(false, target), "Unplugged");
            Require(reminder.ShouldNotify(true, target), "Target reached");
            Require(!reminder.ShouldNotify(true, target), "Duplicate alert");
            reminder.ShouldNotify(false, target);
            Require(reminder.ShouldNotify(true, target), "Reconnect");
        }
        CheckPolicy();
        CheckReadings();
    }

    private static void CheckPolicy()
    {
        var scheme = Guid.NewGuid();
        var original = new CoolingPolicy(scheme, true, true);
        var saved = original;
        int writes = 0;
        bool Store(CoolingPolicy value)
        {
            writes++;
            saved = value;
            return true;
        }
        original.Apply(Guid.NewGuid, (_, _) => saved, Store, _ => true);
        Require(writes == 0, "Changed plan");
        original.Apply(() => scheme, (_, _) => saved, Store, _ => writes == 2);
        Require(saved == original && writes == 2, "Rollback after failed activation");
        original.Apply(() => scheme, (_, _) => saved, Store, _ => true);
        Require(!saved.Active && writes == 3 && saved.OnAc, "Apply to AC only");
    }

    private static void CheckReadings()
    {
        using var file = MemoryMappedFile.CreateNew(null, 4096);
        using var view = file.CreateViewAccessor();
        const long now = 1000;
        view.Write(0, 0x53695748);
        view.Write(4, 2);
        view.Write(12, now);
        view.Write(32, 48);
        view.Write(36, 460);
        view.Write(40, 2);
        void Row(int start, int kind, string label, string unit, double value)
        {
            view.Write(start, kind);
            view.WriteArray(start + 12, Encoding.ASCII.GetBytes(label), 0, label.Length);
            view.WriteArray(start + 268, Encoding.Latin1.GetBytes(unit), 0, unit.Length);
            view.Write(start + 284, value);
        }
        Row(48, 1, "CPU Package", "°C", 58.5);
        Row(508, 3, "CPU fan", "RPM", 2200);
        Require(HwInfo.Parse(view, now) == new Cooling(58.5, 2200, true), "Sensor decoding");
        Require(!HwInfo.Parse(view, now + 31).Connected, "Stale readings");
        view.Write(40, uint.MaxValue);
        Require(!HwInfo.Parse(view, now).Connected, "Invalid reading count");
    }
}
