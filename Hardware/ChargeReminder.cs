namespace Hype;

internal sealed class ChargeReminder
{
    private bool notified;
    internal int Target { get; private set; }

    internal void SetTarget(int value)
    {
        if (value is not (0 or 60 or 80 or 100)) throw new ArgumentOutOfRangeException(nameof(value));
        Target = value;
        notified = false;
    }

    internal bool ShouldNotify(bool? connected, int? charge)
    {
        if (connected == false || charge < Target - 2) notified = false;
        if (notified || Target == 0 || connected != true || charge is null || charge < Target) return false;
        notified = true;
        return true;
    }
}
