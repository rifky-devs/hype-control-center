using System.Runtime.InteropServices;

namespace Hype;

// Windows.Devices.Power is available even when the device handle is restricted.
// Each ABI interface starts with the three IInspectable methods after IUnknown.
internal static class WindowsBattery
{
    private const string ClassName = "Windows.Devices.Power.Battery";

    [DllImport("combase.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
    private static extern int WindowsCreateString(string text, int length, out nint value);

    [DllImport("combase.dll")]
    private static extern int WindowsDeleteString(nint value);

    [DllImport("combase.dll")]
    private static extern int RoGetActivationFactory(nint name, in Guid iid,
        [MarshalAs(UnmanagedType.Interface)] out IBatteryStatics factory);

    [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("79cd72b6-9e5e-4452-bea6-dfcd541e597f")]
    private interface IBatteryStatics
    {
        void GetIids();
        void GetRuntimeClassName();
        void GetTrustLevel();
        IBattery GetAggregateBattery();
    }

    [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("bc894fc6-0072-47c8-8b5d-614aaa7a437e")]
    private interface IBattery
    {
        void GetIids();
        void GetRuntimeClassName();
        void GetTrustLevel();
        void GetDeviceId();
        IBatteryReport GetReport();
    }

    [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("c9858c3a-4e13-420a-a8d0-24f18f395401")]
    private interface IBatteryReport
    {
        void GetIids();
        void GetRuntimeClassName();
        void GetTrustLevel();
        IInt32? ChargeRate();
        IInt32? DesignCapacity();
        IInt32? FullChargeCapacity();
    }

    [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("548cefbd-bc8a-5fa0-8df2-957440fc8bf4")]
    private interface IInt32
    {
        void GetIids();
        void GetRuntimeClassName();
        void GetTrustLevel();
        int GetValue();
    }

    internal static BatteryPack? Read()
    {
        if (WindowsCreateString(ClassName, ClassName.Length, out var name) < 0) return null;
        try
        {
            var id = typeof(IBatteryStatics).GUID;
            if (RoGetActivationFactory(name, in id, out var factory) < 0) return null;
            var report = factory.GetAggregateBattery().GetReport();
            int design = report.DesignCapacity()?.GetValue() ?? 0;
            int full = report.FullChargeCapacity()?.GetValue() ?? 0;
            return design > 0 && full > 0 ? BatteryPack.FromReport((uint)design, (uint)full, 0, 0) : null;
        }
        catch (Exception ex) when (ex is COMException or InvalidCastException or UnauthorizedAccessException)
        {
            return null;
        }
        finally { WindowsDeleteString(name); }
    }
}
