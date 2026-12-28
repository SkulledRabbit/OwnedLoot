namespace OwnedLoot;

/// <summary>
/// Decides when a scan is due. Idle until something asks for one; requests that arrive together share a scan.
/// </summary>
public sealed class ScanSchedule
{
    private static readonly TimeSpan Settle = TimeSpan.FromSeconds(1);
    private DateTime? due;
    private int retries;

    /// <summary>Whether the next scan should also recheck LazyLoot's rules when no gear changed.</summary>
    public bool Recheck { get; private set; }

    public bool Pending => due != null;

    public void Request(DateTime now, bool recheck = false, bool immediate = false)
    {
        var at = immediate ? now : now + Settle;
        if (due == null || at < due)
            due = at;
        Recheck |= recheck;
    }

    /// <summary>A storage window opened, but its contents can take a moment to arrive from the server.</summary>
    public void WindowOpened(DateTime now)
    {
        retries = 5;
        Request(now);
    }

    public bool IsDue(DateTime now) => due <= now;

    /// <summary>The game is mid-loading: keep the request and look again shortly.</summary>
    public void Postpone(DateTime now) => due = now + Settle;

    public void Done(DateTime now)
    {
        Recheck = false;
        due = retries > 0 ? now + Settle : null;
        if (retries > 0)
            retries--;
    }

    public void Cancel()
    {
        due = null;
        retries = 0;
        Recheck = false;
    }
}
