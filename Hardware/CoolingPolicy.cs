using System.Runtime.InteropServices;

namespace Hype;

internal readonly record struct CoolingPolicy(Guid Scheme, bool OnAc, bool Active)
{
    internal static CoolingPolicy? Read(bool onAc)
    {
        Guid scheme = WindowsPower.CurrentScheme();
        return scheme == Guid.Empty ? null : WindowsPower.Read(scheme, onAc);
    }

    internal string Toggle() => Apply(WindowsPower.CurrentScheme, WindowsPower.Read,
        WindowsPower.Write, WindowsPower.Activate);

    internal string Apply(Func<Guid> current, Func<Guid, bool, CoolingPolicy?> read,
        Func<CoolingPolicy, bool> write, Func<Guid, bool> activate)
    {
        if (current() != Scheme || read(Scheme, OnAc) != this)
            return "Profil daya berubah. Periksa pengaturan terbaru.";

        var next = this with { Active = !Active };
        if (!write(next)) return "Windows menolak perubahan kebijakan pendinginan.";
        if (current() == Scheme && activate(Scheme) && current() == Scheme && read(Scheme, OnAc) == next)
            return "Kebijakan Windows tersimpan.";

        // Do not reactivate a plan that the user has switched away from.
        if (read(Scheme, OnAc) == next && write(this) && (current() != Scheme || activate(Scheme))
            && read(Scheme, OnAc) == this)
            return "Perubahan gagal. Nilai semula dipulihkan.";
        return "Hasil belum terverifikasi. Periksa kembali profil daya Windows.";
    }
}

internal static class WindowsPower
{
    private static readonly Guid Processor = new("54533251-82be-4824-96c1-47b60b740d00");
    private static readonly Guid Cooling = new("94d3a615-a899-4ac5-ae2b-e4d8f634367f");

    internal static Guid CurrentScheme()
    {
        if (PowerGetActiveScheme(0, out var pointer) != 0 || pointer == 0) return Guid.Empty;
        try { return Marshal.PtrToStructure<Guid>(pointer); }
        finally { LocalFree(pointer); }
    }

    internal static CoolingPolicy? Read(Guid scheme, bool ac)
    {
        uint result = ac ? PowerReadACValueIndex(0, scheme, Processor, Cooling, out var value)
                         : PowerReadDCValueIndex(0, scheme, Processor, Cooling, out value);
        return result == 0 && value <= 1 ? new(scheme, ac, value == 1) : null;
    }

    internal static bool Write(CoolingPolicy policy)
    {
        uint value = policy.Active ? 1u : 0u;
        return policy.OnAc
            ? PowerWriteACValueIndex(0, policy.Scheme, Processor, Cooling, value) == 0
            : PowerWriteDCValueIndex(0, policy.Scheme, Processor, Cooling, value) == 0;
    }

    internal static bool Activate(Guid scheme) => PowerSetActiveScheme(0, scheme) == 0;

    [DllImport("kernel32.dll")]
    private static extern nint LocalFree(nint pointer);

    [DllImport("powrprof.dll")]
    private static extern uint PowerGetActiveScheme(nint root, out nint scheme);

    [DllImport("powrprof.dll")]
    private static extern uint PowerSetActiveScheme(nint root, in Guid scheme);

    [DllImport("powrprof.dll")]
    private static extern uint PowerReadACValueIndex(nint root, in Guid plan, in Guid group, in Guid key, out uint value);

    [DllImport("powrprof.dll")]
    private static extern uint PowerReadDCValueIndex(nint root, in Guid plan, in Guid group, in Guid key, out uint value);

    [DllImport("powrprof.dll")]
    private static extern uint PowerWriteACValueIndex(nint root, in Guid plan, in Guid group, in Guid key, uint value);

    [DllImport("powrprof.dll")]
    private static extern uint PowerWriteDCValueIndex(nint root, in Guid plan, in Guid group, in Guid key, uint value);
}
